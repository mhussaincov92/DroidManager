using System.Globalization;

namespace DroidManager.Core;

/// <summary>
/// Matches read-only installed-package fields for the inventory search box.
/// </summary>
public static class InstalledPackageSearch
{
    public static bool Matches(InstalledPackage package, string? searchText)
    {
        ArgumentNullException.ThrowIfNull(package);

        var query = searchText?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return true;
        }

        return package.PackageName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (package.ApkPath?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (package.Uid?.ToString(CultureInfo.InvariantCulture)
                .Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
