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
    /// Prefer Android's plain-text application label. If Android only supplies
    /// a resource ID, use a curated known package name or a clearly marked
    /// readable fallback from the package ID.
    /// </summary>
    public string DisplayLabel =>
        string.IsNullOrWhiteSpace(AppLabel)
            ? PackageNameLabelFormatter.ToReadableName(PackageName)
            : AppLabel.Trim();

    public string NameSourceDisplay =>
        !string.IsNullOrWhiteSpace(AppLabel)
            ? "Android app label"
            : PackageNameLabelFormatter.IsKnownPackage(PackageName)
                ? "Known package name"
                : "Package ID-derived";

    /// <summary>
    /// Short, useful name for UI Automation and screen-reader row announcements
    /// when package identifiers are enabled in Settings.
    /// </summary>
    public string AccessibleSummary => $"{DisplayLabel}. {PackageType}. Package ID {PackageName}.";

    /// <summary>
    /// Short row name for the preference that hides package identifiers.
    /// </summary>
    public string AccessibleSummaryWithoutPackageId => $"{DisplayLabel}. {PackageType}.";

    public string AccessibleHelpText =>
        !string.IsNullOrWhiteSpace(AppLabel)
            ? $"Android app label: {AppLabel}. Exact package ID: {PackageName}."
            : NameSourceDisplay == "Known package name"
                ? $"Friendly name mapped from the known Android package identifier. Exact package ID: {PackageName}."
                : $"Android did not provide a plain-text label. '{DisplayLabel}' is a readable name derived from the package ID. Exact package ID: {PackageName}.";

    public string AccessibleHelpTextWithoutPackageId =>
        !string.IsNullOrWhiteSpace(AppLabel)
            ? $"Android app label: {AppLabel}."
            : NameSourceDisplay == "Known package name"
                ? "Friendly name mapped from a known Android package identifier."
                : $"Android did not provide a plain-text label. '{DisplayLabel}' is a readable name derived from the package ID.";

    public override string ToString() => AccessibleSummary;
}

/// <summary>
/// Extra read-only data obtained for one selected package.
/// </summary>
public sealed record InstalledPackageDetails(
    string? AppLabel,
    string? VersionName,
    long? VersionCode,
    int? TargetSdkVersion = null);
