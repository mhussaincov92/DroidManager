namespace DroidManager.Core;

/// <summary>
/// One permission entry reported by Android Package Manager, enriched with
/// the protection level returned by the same device's permission catalogue.
/// </summary>
public sealed record InstalledPackagePermission(
    string PermissionName,
    string GrantCategory,
    bool IsRequested,
    bool? IsGranted,
    int? AndroidUserId,
    IReadOnlyList<string> Flags,
    string? ProtectionLevel = null,
    string? PermissionGroup = null,
    string? DefiningPackage = null,
    string? PermissionLabel = null,
    string? PermissionDescription = null,
    bool IsRestricted = false,
    int? TargetSdkVersion = null)
{
    private static readonly string[] BlockingFlags =
    [
        "SYSTEM_FIXED",
        "POLICY_FIXED",
        "USER_FIXED"
    ];

    // Only routine user-state flags are accepted. A new or device-specific flag
    // is treated as an unknown policy signal until reviewed.
    private static readonly HashSet<string> AllowedChangeFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "USER_SET",
        "USER_SENSITIVE_WHEN_GRANTED",
        "USER_SENSITIVE_WHEN_DENIED"
    };

    public string DisplayName =>
        !string.IsNullOrWhiteSpace(PermissionLabel)
            ? PermissionLabel.Trim()
            : PackageNameLabelFormatter.ToReadableName(PermissionName);

    public string AccessibleSummary =>
        $"{DisplayName}. {GrantCategory} permission. {RequestedDisplay} requested. {GrantStateDisplay}. {ProtectionTypeDisplay}.";

    public string AccessibleDetails =>
        $"Requested: {RequestedDisplay}. Grant category: {GrantCategory}. Protection type: {ProtectionTypeDisplay}. " +
        $"Protection level: {ProtectionLevelDisplay}. Permission group: {PermissionGroupDisplay}. " +
        $"Special access route: {SpecialAccessSettingsDisplay}. Current grant state: {GrantStateDisplay}. " +
        $"Android user: {AndroidUserDisplay}. Grant flags: {FlagsDisplay}. Change readiness: {ChangeReadinessDisplay}.";

    public string AccessibleHelpText =>
        $"{AccessibleDetails} Permission identifier: {PermissionName}." +
        (string.IsNullOrWhiteSpace(PermissionDescription) ? string.Empty : $" Android description: {PermissionDescription}");

    public override string ToString() => AccessibleSummary;

    public string RequestedDisplay => IsRequested ? "Yes" : "No";

    public string GrantStateDisplay => IsGranted switch
    {
        true => "Granted",
        false => "Not granted",
        null => "No grant entry reported"
    };

    public string AndroidUserDisplay => AndroidUserId is int userId
        ? $"User {userId}"
        : "Not reported";

    public string FlagsDisplay => Flags.Count == 0
        ? "No flags reported"
        : string.Join(", ", Flags);

    public string ProtectionLevelDisplay =>
        string.IsNullOrWhiteSpace(ProtectionLevel) ? "Not reported" : ProtectionLevel;

    public string ProtectionTypeDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ProtectionLevel))
            {
                return "Not reported";
            }

            var parts = ProtectionLevel.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return "Not reported";
            }

            var baseType = parts[0].ToLowerInvariant() switch
            {
                "normal" => "Normal — automatically granted at install",
                "dangerous" => "Dangerous — runtime user approval",
                "signature" => "Signature — trusted signing certificate",
                "signatureorsystem" => "Signature or system — legacy platform restriction",
                "internal" => "Internal — platform-only permission",
                _ => "Unknown protection type"
            };

            var modifiers = parts.Skip(1).Select(ExplainProtectionModifier);
            var modifierText = string.Join(", ", modifiers);
            return modifierText.Length == 0 ? baseType : $"{baseType}. Additional restrictions: {modifierText}.";
        }
    }

    public string PermissionGroupDisplay =>
        string.IsNullOrWhiteSpace(PermissionGroup) ? "Ungrouped / not reported" : PermissionGroup;

    public AndroidSpecialAccessSettingsRoute? SpecialAccessSettingsRoute =>
        AndroidSpecialAccessSettingsRouter.Resolve(PermissionName);

    public string SpecialAccessSettingsDisplay =>
        SpecialAccessSettingsRoute?.DisplayName ?? "No mapped Settings route";

    public bool CanChangeRuntimePermission =>
        GetChangeBlockReason() is null;

    public string ChangeReadinessDisplay =>
        GetChangeBlockReason() ?? "Eligible for one-at-a-time grant or revoke";

    private static string ExplainProtectionModifier(string modifier) =>
        modifier.ToLowerInvariant() switch
        {
            "privileged" => "privileged system app",
            "development" => "development-only",
            "appop" => "AppOps-controlled",
            "installer" => "installer-only",
            "verifier" => "verifier-only",
            "preinstalled" => "preinstalled-only",
            "setup" => "setup-only",
            "instant" => "instant-app-related",
            "runtimeonly" => "runtime-only",
            "oem" => "OEM-defined",
            "vendorprivileged" => "vendor-privileged",
            "knownsigner" => "known-signer-restricted",
            "role" => "role-controlled",
            _ => modifier
        };

    private string? GetChangeBlockReason()
    {
        if (!IsRequested)
        {
            return "Not requested by this app";
        }

        if (!GrantCategory.Equals("Runtime", StringComparison.Ordinal))
        {
            return "Not a runtime permission entry";
        }

        if (!AndroidUserId.HasValue)
        {
            return "Android user was not reported";
        }

        if (!IsGranted.HasValue)
        {
            return "Current grant state was not reported";
        }

        if (string.IsNullOrWhiteSpace(ProtectionLevel))
        {
            return "Protection level was not reported";
        }

        // Deliberately require the exact "dangerous" level. Unknown or combined
        // protection flags remain review-only until their behaviour is audited.
        if (!ProtectionLevel.Equals("dangerous", StringComparison.OrdinalIgnoreCase))
        {
            return "Not an ordinary dangerous runtime permission";
        }

        if (IsRestricted)
        {
            return "Android marks this permission as restricted";
        }

        if (TargetSdkVersion is null)
        {
            return "App target SDK was not reported";
        }

        if (TargetSdkVersion < 23)
        {
            return "App target SDK is below Android's runtime-permission threshold";
        }

        if (Flags.Any(flag => BlockingFlags.Contains(flag, StringComparer.OrdinalIgnoreCase)))
        {
            return "Android or device policy has fixed this permission";
        }

        if (Flags.Any(flag => !AllowedChangeFlags.Contains(flag)))
        {
            return "Android reported additional permission flags that need manual review";
        }

        return null;
    }
}
