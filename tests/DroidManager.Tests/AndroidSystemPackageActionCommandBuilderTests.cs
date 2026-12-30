using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AndroidSystemPackageActionCommandBuilderTests
{
    private static InstalledPackage SystemPackage(bool installed = true, bool disabled = false) =>
        new InstalledPackage("com.example.system", "/system/app/Example/Example.apk", 1000, true, 12) with
        { IsInstalledForUser = installed, IsDisabledForUser = disabled };

    [Fact]
    public void Build_Disable_IsDeviceAndUserScoped()
    {
        var args = AndroidSystemPackageActionCommandBuilder.Build("device-serial", SystemPackage(), 10, AndroidSystemPackageAction.Disable, true);
        Assert.Equal(new[] { "-s", "device-serial", "shell", "pm", "disable-user", "--user", "10", "com.example.system" }, args);
    }

    [Fact]
    public void Build_Enable_RequiresDisabledState()
    {
        var args = AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(disabled: true), 0, AndroidSystemPackageAction.Enable, true);
        Assert.Equal(new[] { "-s", "serial", "shell", "pm", "enable", "--user", "0", "com.example.system" }, args);
    }

    [Fact]
    public void Build_Uninstall_UsesUserScopeAndVersionGuard()
    {
        var args = AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(), 12, AndroidSystemPackageAction.UninstallForUser, true);
        Assert.Equal(new[] { "-s", "serial", "shell", "pm", "uninstall", "--user", "12", "--versionCode", "12", "com.example.system" }, args);
    }

    [Fact]
    public void Build_Restore_UsesInstallExisting()
    {
        var args = AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(installed: false), 10, AndroidSystemPackageAction.RestoreFromSystemImage, true);
        Assert.Equal(new[] { "-s", "serial", "shell", "pm", "install-existing", "--user", "10", "com.example.system" }, args);
    }

    [Fact]
    public void Build_RejectsAdvancedActionWhenModeIsOff()
    {
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(), 0, AndroidSystemPackageAction.Disable, false));
    }

    [Fact]
    public void Build_RejectsUserApp()
    {
        var package = SystemPackage() with { IsSystem = false };
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", package, 0, AndroidSystemPackageAction.Disable, true));
    }

    [Fact]
    public void Build_RejectsInvalidPackageName()
    {
        var package = SystemPackage() with { PackageName = "com.example;reboot" };
        Assert.Throws<ArgumentException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", package, 0, AndroidSystemPackageAction.Disable, true));
    }

    [Fact]
    public void Build_RejectsInvalidStateTransitions()
    {
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(disabled: true), 0, AndroidSystemPackageAction.Disable, true));
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(), 0, AndroidSystemPackageAction.Enable, true));
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(installed: false), 0, AndroidSystemPackageAction.UninstallForUser, true));
        Assert.Throws<InvalidOperationException>(() => AndroidSystemPackageActionCommandBuilder.Build("serial", SystemPackage(), 0, AndroidSystemPackageAction.RestoreFromSystemImage, true));
    }
}
