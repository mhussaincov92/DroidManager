namespace DroidManager.Core;

/// <summary>
/// Parses output from "adb shell pm list packages -f -U --show-versioncode -i".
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

            var versionCodeText = RemoveField(ref value, "versionCode:");
            var installer = RemoveField(ref value, "installer=");
            var uidText = RemoveField(ref value, "uid:");

            long? versionCode = long.TryParse(versionCodeText, out var parsedVersion)
                ? parsedVersion
                : null;
            int? uid = int.TryParse(uidText, out var parsedUid)
                ? parsedUid
                : null;

            string? apkPath = null;
            var separatorIndex = value.LastIndexOf('=');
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

            packages.Add(new InstalledPackage(
                packageName,
                apkPath,
                uid,
                isSystem,
                versionCode,
                string.IsNullOrWhiteSpace(installer) || installer.Equals("null", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : installer));
        }

        return packages;
    }

    private static string? RemoveField(ref string value, string marker)
    {
        var markerIndex = value.IndexOf(" " + marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return null;
        }

        var valueStart = markerIndex + marker.Length + 1;
        var valueEnd = value.IndexOf(' ', valueStart);
        var fieldValue = valueEnd < 0
            ? value[valueStart..].Trim()
            : value[valueStart..valueEnd].Trim();

        value = valueEnd < 0
            ? value[..markerIndex].TrimEnd()
            : (value[..markerIndex] + value[valueEnd..]).Trim();

        return fieldValue;
    }
}

/// <summary>
/// Parses the selected package's read-only "dumpsys package" output.
/// </summary>
public static class AdbPackageDetailsParser
{
    public static InstalledPackageDetails Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        string? versionName = null;
        long? versionCode = null;
        int? targetSdkVersion = null;
        string? appLabel = null;

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var value = line.Trim();

            if (value.StartsWith("versionCode=", StringComparison.Ordinal))
            {
                var token = value["versionCode=".Length..].Split(' ', 2)[0];
                if (long.TryParse(token, out var parsed))
                {
                    versionCode = parsed;
                }
            }

            var targetSdkIndex = value.IndexOf("targetSdk=", StringComparison.Ordinal);
            if (targetSdkIndex >= 0)
            {
                var targetSdkToken = value[(targetSdkIndex + "targetSdk=".Length)..]
                    .Split(' ', 2)[0];
                if (int.TryParse(targetSdkToken, out var parsedTargetSdk))
                {
                    targetSdkVersion = parsedTargetSdk;
                }
            }

            if (value.StartsWith("versionName=", StringComparison.Ordinal))
            {
                versionName = value["versionName=".Length..].Trim();
                if (versionName.Length == 0 || versionName.Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    versionName = null;
                }
            }

            var labelIndex = value.IndexOf("nonLocalizedLabel=", StringComparison.Ordinal);
            if (labelIndex >= 0)
            {
                var labelStart = labelIndex + "nonLocalizedLabel=".Length;
                var labelEnd = value.IndexOf(" icon=", labelStart, StringComparison.Ordinal);
                if (labelEnd >= 0)
                {
                    var label = value[labelStart..labelEnd].Trim();
                    if (label.Length > 0 && !label.Equals("null", StringComparison.OrdinalIgnoreCase))
                    {
                        appLabel = label;
                    }
                }
            }
        }

        return new InstalledPackageDetails(appLabel, versionName, versionCode, targetSdkVersion);
    }
}
