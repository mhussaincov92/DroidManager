namespace DroidManager.Core;

/// <summary>
/// Produces a readable fallback from the final segment of an Android package
/// identifier when Android has not provided a plain-text application label.
/// This is deliberately identified as package-derived, not presented as the
/// app's official label.
/// </summary>
public static class PackageNameLabelFormatter
{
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

    public static string ToReadableName(string packageName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);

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
