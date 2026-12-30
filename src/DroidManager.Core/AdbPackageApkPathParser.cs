namespace DroidManager.Core;

/// <summary>
/// Describes one installer APK reported by Android Package Manager.
/// SourcePath is an absolute path on the Android device, not a local Windows path.
/// </summary>
public sealed record InstalledApkPath(
    string SourcePath,
    string FileName,
    InstalledApkComponent Component)
{
    public string ComponentDisplay => Component == InstalledApkComponent.Base ? "Base APK" : "Split APK";
    public string AccessibleSummary => $"{ComponentDisplay}. {FileName}.";
    public string AccessibleHelpText => $"APK component: {ComponentDisplay}. Filename: {FileName}. Android source path: {SourcePath}.";
    public override string ToString() => AccessibleSummary;
}

public enum InstalledApkComponent
{
    Base,
    Split
}

/// <summary>
/// Parses the output of the read-only command "adb shell pm path &lt;package&gt;".
/// A complete install set must contain exactly one base.apk and may contain
/// any number of split APKs.
/// </summary>
public static class AdbPackageApkPathParser
{
    public static IReadOnlyList<InstalledApkPath> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var apks = new List<InstalledApkPath>();
        var sourcePaths = new HashSet<string>(StringComparer.Ordinal);
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var reader = new StringReader(output);
        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            var value = line.Trim();
            if (!value.StartsWith("package:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var sourcePath = value["package:".Length..].Trim();
            if (!IsSafeApkPath(sourcePath))
            {
                throw new FormatException("Android returned an empty, unsafe or non-APK path. The APK set cannot be backed up safely.");
            }

            if (!sourcePaths.Add(sourcePath))
            {
                throw new FormatException("Android returned the same APK path more than once. The APK set is ambiguous.");
            }

            var fileName = sourcePath[(sourcePath.LastIndexOf('/') + 1)..];
            if (!IsSafeWindowsFileName(fileName))
            {
                throw new FormatException("Android reported a filename that cannot be stored safely on Windows.");
            }

            if (!fileNames.Add(fileName))
            {
                throw new FormatException("Two installed APKs have the same filename on Windows. The APK set cannot be exported without a collision.");
            }

            var component = fileName.Equals("base.apk", StringComparison.OrdinalIgnoreCase)
                ? InstalledApkComponent.Base
                : InstalledApkComponent.Split;

            apks.Add(new InstalledApkPath(sourcePath, fileName, component));
        }

        if (apks.Count == 0)
        {
            return Array.Empty<InstalledApkPath>();
        }

        if (apks.Count(apk => apk.Component == InstalledApkComponent.Base) != 1)
        {
            throw new FormatException("Android did not report exactly one base.apk. The APK set is incomplete or unsupported.");
        }

        return apks
            .OrderBy(apk => apk.Component == InstalledApkComponent.Base ? 0 : 1)
            .ToArray();
    }

    private static bool IsSafeWindowsFileName(string fileName)
    {
        if (fileName.EndsWith(" ", StringComparison.Ordinal)
            || fileName.EndsWith(".", StringComparison.Ordinal)
            || fileName.Any(character =>
                char.IsControl(character)
                || character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*'))
        {
            return false;
        }

        var stem = fileName.Split('.')[0];
        return !new[]
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        }.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsSafeApkPath(string path)
    {
        if (path.Length < 6
            || path[0] != '/'
            || !path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
            || path.Any(character => char.IsControl(character)
                || char.IsWhiteSpace(character)
                || character == '\\'))
        {
            return false;
        }

        var segments = path.Split('/');
        return segments[0].Length == 0
            && segments.Skip(1).All(segment =>
                segment.Length > 0
                && segment != "."
                && segment != "..");
    }
}
