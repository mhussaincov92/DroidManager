using System.Text.Json;

namespace DroidManager.Core;

/// <summary>
/// Supplies a readable label when Android does not return a plain-text
/// application label. Exact package mappings come from a bundled offline catalogue;
/// all other labels are explicitly package-ID-derived rather than guessed
/// to be an application's official name.
/// </summary>
public static class PackageNameLabelFormatter
{
    private static readonly IReadOnlyDictionary<string, string> KnownPackageLabels = LoadKnownPackageLabels();

    public static int KnownPackageCount => KnownPackageLabels.Count;

    private static IReadOnlyDictionary<string, string> LoadKnownPackageLabels()
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var assembly = typeof(PackageNameLabelFormatter).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(".PackageLabels.json", StringComparison.Ordinal));
        if (resourceName is null)
        {
            return labels;
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return labels;
        }

        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("entries", out var entries)
            || entries.ValueKind != JsonValueKind.Object)
        {
            return labels;
        }

        foreach (var entry in entries.EnumerateObject())
        {
            var label = entry.Value.GetString();
            if (IsValidPackageName(entry.Name) && !string.IsNullOrWhiteSpace(label))
            {
                labels.TryAdd(entry.Name, label.Trim());
            }
        }

        return labels;
    }

    private static bool IsValidPackageName(string packageName) =>
        !string.IsNullOrWhiteSpace(packageName)
        && packageName.Split('.').All(segment =>
            segment.Length > 0
            && segment.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'));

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

        var readable = string.Join(' ', finalSegment.Replace('_', ' ').Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(SplitKnownTokens));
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
