namespace DroidManager.Core;

/// <summary>
/// Read-only package information returned by Android Package Manager.
/// </summary>
public sealed record InstalledPackage(
    string PackageName,
    string? ApkPath,
    int? Uid,
    bool IsSystem,
    long? VersionCode = null,
    string? InstallerPackageName = null,
    string? AppLabel = null,
    string? VersionName = null)
{
    public string PackageType => IsSystem ? "System app" : "User app";

    /// <summary>
    /// Uses a plain-text Android app label when available; otherwise shows the
    /// package identifier instead of guessing a friendly name.
    /// </summary>
    public string DisplayLabel =>
        string.IsNullOrWhiteSpace(AppLabel)
            ? PackageNameLabelFormatter.ToReadableName(PackageName)
            : AppLabel.Trim();

    public string NameSourceDisplay =>
        string.IsNullOrWhiteSpace(AppLabel) ? "Package ID-derived" : "Android app label";

    public string AccessibleSummary
    {
        get
        {
            var version = VersionCode?.ToString(System.Globalization.CultureInfo.InvariantCulture)
                ?? "not reported";
            return $"{DisplayLabel}. {PackageType}. {NameSourceDisplay}. Package ID {PackageName}. Version code {version}.";
        }
    }

    public string AccessibleHelpText =>
        string.IsNullOrWhiteSpace(AppLabel)
            ? $"Android did not return a plain-text app label. '{DisplayLabel}' is a readable name derived from the final part of the package ID. Exact package ID: {PackageName}."
            : $"Android app label: {AppLabel}. Exact package ID: {PackageName}.";
}

/// <summary>
/// Extra read-only data obtained for one selected package.
/// </summary>
public sealed record InstalledPackageDetails(
    string? AppLabel,
    string? VersionName,
    long? VersionCode,
    int? TargetSdkVersion = null);
