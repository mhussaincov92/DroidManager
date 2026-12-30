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

    public bool IsInstalledForUser { get; init; } = true;
    public bool IsDisabledForUser { get; init; }
    public bool IsChecked { get; set; }
    public string PackageStateDisplay => !IsInstalledForUser
        ? "Not installed for this Android user; a system copy may be restorable"
        : IsDisabledForUser ? "Disabled for this Android user" : "Enabled for this Android user";
    public string AccessibleCheckboxName => $"Select {DisplayLabel}. {PackageType}. {PackageStateDisplay}. Package ID {PackageName}.";
    public string AccessibleCheckboxNameWithoutPackageId => $"Select {DisplayLabel}. {PackageType}. {PackageStateDisplay}.";

    /// <summary>
    /// Prefer Android's plain-text application label. If Android only supplies
    /// a resource ID, use a bundled exact-match offline catalogue name or a clearly marked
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
                ? "Offline package-name database"
                : "Package ID-derived";

    /// <summary>
    /// Short, useful name for UI Automation and screen-reader list-item announcements
    /// when package identifiers are enabled in Settings.
    /// </summary>
    public string AccessibleSummary => $"{DisplayLabel}. {PackageType}. {PackageStateDisplay}. Package ID {PackageName}.";

    /// <summary>
    /// Short row name for the preference that hides package identifiers.
    /// </summary>
    public string AccessibleSummaryWithoutPackageId => $"{DisplayLabel}. {PackageType}. {PackageStateDisplay}.";

    public string AccessibleHelpText =>
        !string.IsNullOrWhiteSpace(AppLabel)
            ? $"Android app label: {AppLabel}. Exact package ID: {PackageName}."
            : NameSourceDisplay == "Offline package-name database"
                ? $"Android did not provide a plain-text label. '{DisplayLabel}' is a best-effort match from DroidManager's bundled offline package-name database. It may not be the official app label. Exact package ID: {PackageName}."
                : $"Android did not provide a plain-text label. '{DisplayLabel}' is a readable name derived from the package ID. Exact package ID: {PackageName}.";

    public string AccessibleHelpTextWithoutPackageId =>
        !string.IsNullOrWhiteSpace(AppLabel)
            ? $"Android app label: {AppLabel}."
            : NameSourceDisplay == "Offline package-name database"
                ? "Best-effort friendly name from DroidManager's bundled offline package-name database; Android did not provide a plain-text label."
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
