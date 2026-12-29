namespace DroidManager.Core;

/// <summary>
/// Protection-level metadata reported by Android's permission catalogue.
/// This is device-specific data, not a hard-coded permission-name lookup.
/// </summary>
public sealed record AndroidPermissionDefinition(
    string PermissionName,
    string? DefiningPackage,
    string? Label,
    string? Description,
    string? PermissionGroup,
    string? ProtectionLevel)
{
    public string ProtectionLevelDisplay =>
        string.IsNullOrWhiteSpace(ProtectionLevel) ? "Not reported" : ProtectionLevel;

    public string ProtectionTypeDisplay
    {
        get
        {
            var baseLevel = ProtectionLevel?.Split('|', 2)[0].Trim().ToLowerInvariant();
            return baseLevel switch
            {
                "normal" => "Normal (install-time)",
                "dangerous" => "Dangerous (runtime)",
                "signature" => "Signature (platform-controlled)",
                "signatureorsystem" => "Signature-or-system (legacy)",
                "internal" => "Internal (platform-only)",
                _ => "Unknown protection type"
            };
        }
    }

    public string PermissionGroupDisplay =>
        string.IsNullOrWhiteSpace(PermissionGroup) ? "Ungrouped / not reported" : PermissionGroup;
}

/// <summary>
/// Parses the device's "pm list permissions -g -f" catalogue output.
/// The catalogue provides the defining package, group, label, description
/// and Android protection level for each permission.
/// </summary>
public static class AndroidPermissionCatalogParser
{
    private sealed class PermissionBuilder
    {
        public required string Name { get; init; }
        public string? Group { get; init; }
        public string? DefiningPackage { get; set; }
        public string? Label { get; set; }
        public string? Description { get; set; }
        public string? ProtectionLevel { get; set; }

        public AndroidPermissionDefinition Build() => new(
            Name,
            DefiningPackage,
            Label,
            Description,
            Group,
            ProtectionLevel);
    }

    public static IReadOnlyDictionary<string, AndroidPermissionDefinition> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var definitions = new Dictionary<string, AndroidPermissionDefinition>(StringComparer.Ordinal);
        string? currentGroup = null;
        PermissionBuilder? currentPermission = null;

        void SaveCurrentPermission()
        {
            if (currentPermission is not null)
            {
                definitions[currentPermission.Name] = currentPermission.Build();
                currentPermission = null;
            }
        }

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var value = StripListMarker(line.Trim());
            if (value.Length == 0)
            {
                continue;
            }

            if (value.StartsWith("group:", StringComparison.Ordinal))
            {
                SaveCurrentPermission();
                currentGroup = NullIfEmpty(value["group:".Length..].Trim());
                continue;
            }

            if (value.Equals("ungrouped:", StringComparison.OrdinalIgnoreCase))
            {
                SaveCurrentPermission();
                currentGroup = null;
                continue;
            }

            if (value.StartsWith("permission:", StringComparison.Ordinal))
            {
                SaveCurrentPermission();
                var name = value["permission:".Length..].Trim();
                if (LooksLikePermissionName(name))
                {
                    currentPermission = new PermissionBuilder
                    {
                        Name = name,
                        Group = currentGroup
                    };
                }

                continue;
            }

            if (currentPermission is null)
            {
                continue;
            }

            if (value.StartsWith("package:", StringComparison.Ordinal))
            {
                currentPermission.DefiningPackage = NullIfEmpty(value["package:".Length..].Trim());
            }
            else if (value.StartsWith("label:", StringComparison.Ordinal))
            {
                currentPermission.Label = NullIfEmpty(value["label:".Length..].Trim());
            }
            else if (value.StartsWith("description:", StringComparison.Ordinal))
            {
                currentPermission.Description = NullIfEmpty(value["description:".Length..].Trim());
            }
            else if (value.StartsWith("protectionLevel:", StringComparison.Ordinal))
            {
                currentPermission.ProtectionLevel = NullIfEmpty(value["protectionLevel:".Length..].Trim());
            }
        }

        SaveCurrentPermission();
        return definitions;
    }

    private static string StripListMarker(string value) =>
        value.StartsWith("+ ", StringComparison.Ordinal) ? value[2..].TrimStart() : value;

    private static string? NullIfEmpty(string value) =>
        value.Length == 0 || value.Equals("null", StringComparison.OrdinalIgnoreCase) ? null : value;

    private static bool LooksLikePermissionName(string value) =>
        value.Contains('.', StringComparison.Ordinal) && !value.Any(char.IsWhiteSpace);
}
