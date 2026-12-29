namespace DroidManager.Core;

/// <summary>
/// Supplies a readable label when Android does not return a plain-text
/// application label. Exact package mappings are curated known names;
/// all other labels are explicitly package-ID-derived rather than guessed
/// to be an application's official name.
/// </summary>
public static class PackageNameLabelFormatter
{
    private static readonly Dictionary<string, string> KnownPackageLabels =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["com.google.android.safetycore"] = "Safety Core",
            ["com.google.android.accessibility.switchaccess"] = "Switch Access",
            ["com.google.android.apps.carrier.carrierwifi"] = "Carrier Wi-Fi",
            ["com.google.android.gms"] = "Google Play services",
            ["com.android.vending"] = "Google Play Store",
            ["com.android.settings"] = "Settings",
            ["com.android.systemui"] = "System UI",
            ["com.android.permissioncontroller"] = "Permission Controller",
            ["com.google.android.permissioncontroller"] = "Permission Controller",
            ["com.google.android.apps.wellbeing"] = "Digital Wellbeing",
            ["com.google.android.tts"] = "Speech Services by Google",
            ["com.google.android.inputmethod.latin"] = "Gboard",
            ["com.google.android.apps.photos"] = "Google Photos",
            ["com.google.android.apps.nbu.files"] = "Files by Google",
            ["com.google.android.apps.messaging"] = "Google Messages",
            ["com.google.android.dialer"] = "Phone",
            ["com.google.android.contacts"] = "Contacts",
            ["com.google.android.calendar"] = "Google Calendar",
            ["com.google.android.googlequicksearchbox"] = "Google",
            ["com.google.android.webview"] = "Android System WebView",
            ["com.google.android.setupwizard"] = "Android Setup",
            ["com.google.android.apps.restore"] = "Data Restore Tool",
            ["com.google.android.apps.maps"] = "Google Maps",
            ["com.google.android.youtube"] = "YouTube",
            ["com.google.android.apps.docs"] = "Google Drive",
            ["com.google.android.gm"] = "Gmail",
            ["com.google.android.apps.tachyon"] = "Google Meet",
            ["com.google.android.apps.youtube.music"] = "YouTube Music",
            ["com.google.android.apps.walletnfcrel"] = "Google Wallet",
            ["com.google.android.apps.chromecast.app"] = "Google Home",
            ["com.android.documentsui"] = "Files",
            ["com.google.android.documentsui"] = "Files",
            ["com.android.chrome"] = "Chrome",
            ["com.google.android.apps.nexuslauncher"] = "Pixel Launcher",
            ["com.android.phone"] = "Phone services",
            ["com.android.providers.media"] = "Media storage",
            ["com.android.providers.downloads"] = "Download manager"
        };

    private static readonly (string Token, string Display)[] KnownTokens =
    [
        ("accessibility", "Accessibility"),
        ("authenticator", "Authenticator"),
        ("bluetooth", "Bluetooth"),
        ("messaging", "Messaging"),
        ("recognition", "Recognition"),
        ("controller", "Controller"),
        ("downloads", "Downloads"),
        ("download", "Download"),
        ("settings", "Settings"),
        ("services", "Services"),
        ("service", "Service"),
        ("carrier", "Carrier"),
        ("storage", "Storage"),
        ("network", "Network"),
        ("provider", "Provider"),
        ("permission", "Permission"),
        ("installer", "Installer"),
        ("launcher", "Launcher"),
        ("assistant", "Assistant"),
        ("keyboard", "Keyboard"),
        ("calendar", "Calendar"),
        ("contacts", "Contacts"),
        ("location", "Location"),
        ("messenger", "Messenger"),
        ("safety", "Safety"),
        ("camera", "Camera"),
        ("speech", "Speech"),
        ("search", "Search"),
        ("backup", "Backup"),
        ("restore", "Restore"),
        ("display", "Display"),
        ("systemui", "System UI"),
        ("system", "System"),
        ("switch", "Switch"),
        ("google", "Google"),
        ("android", "Android"),
        ("quick", "Quick"),
        ("share", "Share"),
        ("files", "Files"),
        ("file", "File"),
        ("media", "Media"),
        ("phone", "Phone"),
        ("photos", "Photos"),
        ("photo", "Photo"),
        ("maps", "Maps"),
        ("map", "Map"),
        ("clock", "Clock"),
        ("print", "Print"),
        ("policy", "Policy"),
        ("setup", "Setup"),
        ("wizard", "Wizard"),
        ("input", "Input"),
        ("method", "Method"),
        ("webview", "WebView"),
        ("wifi", "Wi-Fi"),
        ("core", "Core"),
        ("stack", "Stack"),
        ("config", "Config"),
        ("store", "Store"),
        ("play", "Play"),
        ("voice", "Voice"),
        ("health", "Health"),
        ("connect", "Connect"),
        ("device", "Device"),
        ("manager", "Manager"),
        ("ui", "UI"),
        ("gms", "Google Play Services"),
        ("gsf", "Google Services Framework")
    ];

    public static bool IsKnownPackage(string packageName) =>
        KnownPackageLabels.ContainsKey(packageName);

    public static string ToReadableName(string packageName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);

        if (KnownPackageLabels.TryGetValue(packageName, out var knownLabel))
        {
            return knownLabel;
        }

        var finalSegment = packageName.Split('.').LastOrDefault(segment => segment.Length > 0);
        if (string.IsNullOrWhiteSpace(finalSegment))
        {
            return packageName;
        }

        var readable = SplitKnownTokens(finalSegment);
        return string.IsNullOrWhiteSpace(readable) ? packageName : readable;
    }

    private static string SplitKnownTokens(string value)
    {
        var tokens = new List<string>();
        var remaining = value;

        while (remaining.Length > 0)
        {
            var match = KnownTokens
                .Where(item => remaining.StartsWith(item.Token, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => item.Token.Length)
                .FirstOrDefault();

            if (match.Token is not null)
            {
                tokens.Add(match.Display);
                remaining = remaining[match.Token.Length..];
                continue;
            }

            var nextKnownToken = KnownTokens
                .Select(item => remaining.IndexOf(item.Token, StringComparison.OrdinalIgnoreCase))
                .Where(index => index > 0)
                .DefaultIfEmpty(-1)
                .Min();

            var plainLength = nextKnownToken < 0 ? remaining.Length : nextKnownToken;
            var plain = remaining[..plainLength];
            tokens.Add(char.ToUpperInvariant(plain[0]) + plain[1..].ToLowerInvariant());
            remaining = remaining[plainLength..];
        }

        return string.Join(' ', tokens);
    }
}
