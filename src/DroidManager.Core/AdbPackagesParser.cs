namespace DroidManager.Core;

/// <summary>
/// Parses output from "adb shell pm list packages -f -U".
/// The caller supplies whether the command requested system or user packages.
/// </summary>
public static class AdbPackagesParser
{
    public static IReadOnlyList<InstalledPackage> Parse(string output, bool isSystem)
    {
        ArgumentNullException.ThrowIfNull(output);

        var packages = new List<InstalledPackage>();
        using var reader = new StringReader(output);
        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            var value = line.Trim();
            if (!value.StartsWith("package:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            value = value["package:".Length..].Trim();
            if (value.Length == 0)
            {
                continue;
            }

            int? uid = null;
            var uidIndex = value.LastIndexOf(" uid:", StringComparison.OrdinalIgnoreCase);
            if (uidIndex >= 0)
            {
                var uidText = value[(uidIndex + " uid:".Length)..].Trim();
                if (int.TryParse(uidText, out var parsedUid))
                {
                    uid = parsedUid;
                }

                value = value[..uidIndex].TrimEnd();
            }

            string? apkPath = null;
            var separatorIndex = value.IndexOf('=');
            string packageName;

            if (separatorIndex >= 0)
            {
                apkPath = value[..separatorIndex].Trim();
                packageName = value[(separatorIndex + 1)..].Trim();
                if (apkPath.Length == 0)
                {
                    apkPath = null;
                }
            }
            else
            {
                packageName = value;
            }

            if (packageName.Length == 0 || packageName.Any(char.IsWhiteSpace))
            {
                continue;
            }

            packages.Add(new InstalledPackage(packageName, apkPath, uid, isSystem));
        }

        return packages;
    }
}
