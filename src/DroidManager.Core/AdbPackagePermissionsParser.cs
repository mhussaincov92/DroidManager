namespace DroidManager.Core;

/// <summary>
/// Parses requested, install-time and per-user runtime permission sections
/// from "adb shell dumpsys package <package>" output.
/// </summary>
public static class AdbPackagePermissionsParser
{
    private enum PermissionSection
    {
        None,
        Requested,
        Install,
        Runtime
    }

    private sealed record PermissionGrant(bool? IsGranted, IReadOnlyList<string> Flags);

    public static IReadOnlyList<InstalledPackagePermission> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var requested = new HashSet<string>(StringComparer.Ordinal);
        var installStates = new Dictionary<string, PermissionGrant>(StringComparer.Ordinal);
        var runtimeStates = new Dictionary<(string PermissionName, int? UserId), PermissionGrant>();

        var section = PermissionSection.None;
        int? currentUserId = null;

        using var reader = new StringReader(output);
        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            var value = line.Trim();
            if (value.Length == 0)
            {
                continue;
            }

            if (value.StartsWith("Package [", StringComparison.Ordinal))
            {
                section = PermissionSection.None;
                currentUserId = null;
                continue;
            }

            if (TryReadUserId(value, out var userId))
            {
                currentUserId = userId;
                section = PermissionSection.None;
                continue;
            }

            if (value.Equals("requested permissions:", StringComparison.OrdinalIgnoreCase))
            {
                section = PermissionSection.Requested;
                continue;
            }

            if (value.Equals("install permissions:", StringComparison.OrdinalIgnoreCase))
            {
                section = PermissionSection.Install;
                continue;
            }

            if (value.Equals("runtime permissions:", StringComparison.OrdinalIgnoreCase))
            {
                section = PermissionSection.Runtime;
                continue;
            }

            var permissionName = GetPermissionName(value);
            if (section == PermissionSection.None || permissionName is null)
            {
                continue;
            }

            if (section == PermissionSection.Requested)
            {
                requested.Add(permissionName);
                continue;
            }

            var grant = new PermissionGrant(ParseGrantedState(value), ParseFlags(value));
            if (section == PermissionSection.Install)
            {
                installStates[permissionName] = grant;
            }
            else
            {
                runtimeStates[(permissionName, currentUserId)] = grant;
            }
        }

        var result = new List<InstalledPackagePermission>();

        foreach (var permissionName in requested.OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            var hasGrantEntry = false;

            if (installStates.TryGetValue(permissionName, out var installGrant))
            {
                result.Add(new InstalledPackagePermission(
                    permissionName, "Install-time", true, installGrant.IsGranted, null, installGrant.Flags));
                hasGrantEntry = true;
            }

            foreach (var runtime in runtimeStates
                         .Where(entry => entry.Key.PermissionName == permissionName)
                         .OrderBy(entry => entry.Key.UserId))
            {
                result.Add(new InstalledPackagePermission(
                    permissionName, "Runtime", true, runtime.Value.IsGranted, runtime.Key.UserId, runtime.Value.Flags));
                hasGrantEntry = true;
            }

            if (!hasGrantEntry)
            {
                result.Add(new InstalledPackagePermission(
                    permissionName, "Requested only", true, null, null, Array.Empty<string>()));
            }
        }

        foreach (var install in installStates.Where(entry => !requested.Contains(entry.Key)))
        {
            result.Add(new InstalledPackagePermission(
                install.Key, "Install-time", false, install.Value.IsGranted, null, install.Value.Flags));
        }

        foreach (var runtime in runtimeStates.Where(entry => !requested.Contains(entry.Key.PermissionName)))
        {
            result.Add(new InstalledPackagePermission(
                runtime.Key.PermissionName, "Runtime", false, runtime.Value.IsGranted,
                runtime.Key.UserId, runtime.Value.Flags));
        }

        return result
            .OrderBy(permission => permission.PermissionName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(permission => permission.GrantCategory, StringComparer.Ordinal)
            .ThenBy(permission => permission.AndroidUserId ?? -1)
            .ToArray();
    }

    private static string? GetPermissionName(string value)
    {
        var separatorIndex = value.IndexOf(':');
        var name = (separatorIndex >= 0 ? value[..separatorIndex] : value).Trim();

        return name.Contains('.', StringComparison.Ordinal) && !name.Any(char.IsWhiteSpace)
            ? name
            : null;
    }

    private static bool TryReadUserId(string value, out int userId)
    {
        userId = 0;
        const string prefix = "User ";

        if (!value.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var separatorIndex = value.IndexOf(':');
        return separatorIndex > prefix.Length
            && int.TryParse(value[prefix.Length..separatorIndex].Trim(), out userId);
    }

    private static bool? ParseGrantedState(string value)
    {
        const string marker = "granted=";
        var markerIndex = value.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return null;
        }

        var startIndex = markerIndex + marker.Length;
        var endIndex = startIndex;
        while (endIndex < value.Length && value[endIndex] != ',' && !char.IsWhiteSpace(value[endIndex]))
        {
            endIndex++;
        }

        return bool.TryParse(value[startIndex..endIndex], out var granted) ? granted : null;
    }

    private static IReadOnlyList<string> ParseFlags(string value)
    {
        const string marker = "flags=[";
        var markerIndex = value.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return Array.Empty<string>();
        }

        var startIndex = markerIndex + marker.Length;
        var endIndex = value.IndexOf(']', startIndex);
        if (endIndex < 0)
        {
            endIndex = value.Length;
        }

        return value[startIndex..endIndex]
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
