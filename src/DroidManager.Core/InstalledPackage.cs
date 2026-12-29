namespace DroidManager.Core;

/// <summary>
/// Read-only package information returned by Android Package Manager.
/// </summary>
public sealed record InstalledPackage(
    string PackageName,
    string? ApkPath,
    int? Uid,
    bool IsSystem)
{
    public string PackageType => IsSystem ? "System app" : "User app";
}
