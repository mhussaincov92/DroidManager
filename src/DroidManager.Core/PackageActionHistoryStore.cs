using System.Text.Json;

namespace DroidManager.Core;

public sealed record PackageActionHistoryEntry(
    DateTimeOffset TimestampUtc,
    string Action,
    string DeviceModel,
    string DeviceSerialSuffix,
    int AndroidUserId,
    string AppLabel,
    string PackageName,
    string PreviousState,
    string ResultingState,
    bool Success,
    string Detail);

/// <summary>Append-only local JSON-lines history for Android package changes.</summary>
public static class PackageActionHistoryStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static string DefaultFilePath
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local)) local = AppContext.BaseDirectory;
            return Path.Combine(local, "DroidManager", "package-history.jsonl");
        }
    }

    public static void Append(PackageActionHistoryEntry entry, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.AndroidUserId < 0) throw new ArgumentOutOfRangeException(nameof(entry));
        var path = Path.GetFullPath(string.IsNullOrWhiteSpace(filePath) ? DefaultFilePath : filePath);
        var folder = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The history file needs a parent directory.");
        Directory.CreateDirectory(folder);
        File.AppendAllText(path, JsonSerializer.Serialize(entry, Options) + Environment.NewLine);
    }
}
