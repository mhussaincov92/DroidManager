using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AndroidSpecialAccessSettingsRouterTests
{
    [Theory]
    [InlineData("android.permission.SYSTEM_ALERT_WINDOW", "Overlay access", false)]
    [InlineData("android.permission.WRITE_SETTINGS", "Modify system settings", true)]
    [InlineData("android.permission.REQUEST_INSTALL_PACKAGES", "Install unknown apps", true)]
    [InlineData("android.permission.PACKAGE_USAGE_STATS", "Usage access", false)]
    [InlineData("android.permission.ACCESS_NOTIFICATION_POLICY", "Notification policy access", false)]
    [InlineData("android.permission.MANAGE_EXTERNAL_STORAGE", "All-files access", false)]
    [InlineData("android.permission.REQUEST_IGNORE_BATTERY_OPTIMIZATIONS", "Battery optimisation exemptions", false)]
    [InlineData("android.permission.SCHEDULE_EXACT_ALARM", "Exact alarm access", true)]
    public void Resolve_ReturnsOnlyKnownAndroidSettingsRoutes(
        string permissionName,
        string expectedDisplayName,
        bool includePackageUri)
    {
        var route = AndroidSpecialAccessSettingsRouter.Resolve(permissionName);

        Assert.NotNull(route);
        Assert.Equal(expectedDisplayName, route.DisplayName);
        Assert.Equal(includePackageUri, route.IncludePackageUri);
        Assert.False(string.IsNullOrWhiteSpace(route.IntentAction));
        Assert.False(string.IsNullOrWhiteSpace(route.Guidance));
        Assert.True(AndroidSpecialAccessSettingsRouter.IsAllowedAction(route.IntentAction));
    }

    [Theory]
    [InlineData("android.permission.CAMERA")]
    [InlineData("android.permission.INTERNET")]
    [InlineData("com.example.app.permission.CUSTOM")]
    [InlineData("")]
    public void Resolve_ReturnsNullForPermissionsWithoutAnExplicitSettingsRoute(string permissionName)
    {
        Assert.Null(AndroidSpecialAccessSettingsRouter.Resolve(permissionName));
    }
}
