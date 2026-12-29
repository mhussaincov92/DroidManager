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
        string.IsNullOrWhiteSpace(AppLabel) ? PackageName : AppLabel;
}

/// <summary>
/// Extra read-only data obtained for one selected package.
/// </summary>
public sealed record InstalledPackageDetails(
    string? AppLabel,
    string? VersionName,
    long? VersionCode,
    int? TargetSdkVersion = null);
