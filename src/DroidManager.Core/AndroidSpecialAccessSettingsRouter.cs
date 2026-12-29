namespace DroidManager.Core;

/// <summary>
/// A known route from a special permission to a user-operated Android Settings screen.
/// This describes navigation only; it never grants or revokes access itself.
/// </summary>
public sealed record AndroidSpecialAccessSettingsRoute(
    string IntentAction,
    string DisplayName,
    bool IncludePackageUri,
    string Guidance);

/// <summary>
/// Explicit allowlist of special permissions with documented Android Settings intents.
/// Unknown permission names do not receive a generic Settings fallback.
/// </summary>
public static class AndroidSpecialAccessSettingsRouter
{
    private static readonly IReadOnlyDictionary<string, AndroidSpecialAccessSettingsRoute> Routes =
        new Dictionary<string, AndroidSpecialAccessSettingsRoute>(StringComparer.Ordinal)
        {
            ["android.permission.SYSTEM_ALERT_WINDOW"] = new(
                "android.settings.action.MANAGE_OVERLAY_PERMISSION",
                "Overlay access",
                false,
                "Android 11 and newer opens the general overlay-access list. Select this app yourself on the phone; Android ignores package-specific data for this intent on those versions."),
            ["android.permission.WRITE_SETTINGS"] = new(
                "android.settings.action.MANAGE_WRITE_SETTINGS",
                "Modify system settings",
                true,
                "Android should show the app-specific modify-system-settings screen where the device supports it. Review the app name on the phone before changing access."),
            ["android.permission.REQUEST_INSTALL_PACKAGES"] = new(
                "android.settings.MANAGE_UNKNOWN_APP_SOURCES",
                "Install unknown apps",
                true,
                "Android should show the app-specific install-unknown-apps screen where the device supports it. Review the app name on the phone before changing access."),
            ["android.permission.PACKAGE_USAGE_STATS"] = new(
                "android.settings.USAGE_ACCESS_SETTINGS",
                "Usage access",
                false,
                "Android opens the usage-access list. Select this app yourself on the phone."),
            ["android.permission.ACCESS_NOTIFICATION_POLICY"] = new(
                "android.settings.NOTIFICATION_POLICY_ACCESS_SETTINGS",
                "Notification policy access",
                false,
                "Android opens the notification-policy access list. Select this app yourself on the phone."),
            ["android.permission.MANAGE_EXTERNAL_STORAGE"] = new(
                "android.settings.MANAGE_ALL_FILES_ACCESS_PERMISSION",
                "All-files access",
                false,
                "Android opens the all-files-access screen. Select this app yourself on the phone; DroidManager does not request or grant this access."),
            ["android.permission.REQUEST_IGNORE_BATTERY_OPTIMIZATIONS"] = new(
                "android.settings.IGNORE_BATTERY_OPTIMIZATION_SETTINGS",
                "Battery optimisation exemptions",
                false,
                "Android opens the battery-optimisation list. Select this app yourself if you intend to change its exemption."),
            ["android.permission.SCHEDULE_EXACT_ALARM"] = new(
                "android.settings.REQUEST_SCHEDULE_EXACT_ALARM",
                "Exact alarm access",
                true,
                "Android opens the exact-alarm access screen for this app where the device supports it. Review the app name and the effect on the phone before changing access.")
        };

    public static AndroidSpecialAccessSettingsRoute? Resolve(string permissionName) =>
        Routes.TryGetValue(permissionName, out var route) ? route : null;

    public static bool IsAllowedAction(string intentAction) =>
        Routes.Values.Any(route => string.Equals(
            route.IntentAction,
            intentAction,
            StringComparison.Ordinal));
}
