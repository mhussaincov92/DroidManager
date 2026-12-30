namespace DroidManager.Core;

/// <summary>Per-Android-user Package Manager operations available in opt-in Advanced Mode.</summary>
public enum AndroidSystemPackageAction
{
    Disable,
    Enable,
    UninstallForUser,
    RestoreFromSystemImage
}

/// <summary>
/// Builds arguments for one explicitly chosen device and Android user. It never builds
/// a shell command string and never modifies the protected system partition.
/// </summary>
public static class AndroidSystemPackageActionCommandBuilder
{
    public static IReadOnlyList<string> Build(
        string serial,
        InstalledPackage package,
        int androidUserId,
        AndroidSystemPackageAction action,
        bool advancedModeEnabled)
    {
        if (string.IsNullOrWhiteSpace(serial))
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        ArgumentNullException.ThrowIfNull(package);
        if (!advancedModeEnabled)
            throw new InvalidOperationException("Enable Advanced Mode and acknowledge its warning before changing system packages.");
        if (!package.IsSystem)
            throw new InvalidOperationException("Advanced system-package actions are limited to Android system packages.");
        if (androidUserId < 0)
            throw new ArgumentOutOfRangeException(nameof(androidUserId), "Android user ID cannot be negative.");
        if (!IsSafePackageName(package.PackageName))
            throw new ArgumentException("A valid Android package name is required.", nameof(package));

        var command = action switch
        {
            AndroidSystemPackageAction.Disable when package.IsInstalledForUser && !package.IsDisabledForUser => "disable-user",
            AndroidSystemPackageAction.Enable when package.IsInstalledForUser && package.IsDisabledForUser => "enable",
            AndroidSystemPackageAction.UninstallForUser when package.IsInstalledForUser => "uninstall",
            AndroidSystemPackageAction.RestoreFromSystemImage when !package.IsInstalledForUser => "install-existing",
            AndroidSystemPackageAction.Disable => throw new InvalidOperationException("The package is already disabled or is not installed for this Android user."),
            AndroidSystemPackageAction.Enable => throw new InvalidOperationException("The package is not reported as disabled for this Android user."),
            AndroidSystemPackageAction.UninstallForUser => throw new InvalidOperationException("The package is not installed for this Android user."),
            AndroidSystemPackageAction.RestoreFromSystemImage => throw new InvalidOperationException("The package is already installed for this Android user."),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        var arguments = new List<string>
        {
            "-s", serial, "shell", "pm", command, "--user",
            androidUserId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        if (action == AndroidSystemPackageAction.UninstallForUser && package.VersionCode is long versionCode)
        {
            arguments.Add("--versionCode");
            arguments.Add(versionCode.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        arguments.Add(package.PackageName);
        return arguments;
    }

    private static bool IsSafePackageName(string? packageName) =>
        !string.IsNullOrWhiteSpace(packageName)
        && packageName.Split('.').All(segment => segment.Length > 0
            && segment.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'));
}
