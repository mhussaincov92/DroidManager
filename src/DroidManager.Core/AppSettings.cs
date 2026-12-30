using System.Text.Json;

namespace DroidManager.Core;

/// <summary>
/// User preferences that do not change the connected Android device.
/// </summary>
public sealed record AppSettings
{
    /// <summary>
    /// Defaults to the existing display behaviour for users upgrading from
    /// earlier builds that do not yet have a settings file.
    /// </summary>
    public bool ShowPackageIdsInInstalledApps { get; init; } = true;

    /// <summary>Advanced system-package management is opt-in and disabled by default.</summary>
    public bool AdvancedModeEnabled { get; init; }
}

/// <summary>
/// Stores preferences locally for the current Windows user.
/// </summary>
public static class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string DefaultFilePath
    {
        get
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = AppContext.BaseDirectory;
            }

            return Path.Combine(localAppData, "DroidManager", "settings.json");
        }
    }

    public static AppSettings Load(string? filePath = null)
    {
        var path = Path.GetFullPath(string.IsNullOrWhiteSpace(filePath) ? DefaultFilePath : filePath);

        try
        {
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions)
                ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            // A missing, damaged or unreadable preference file must never stop
            // DroidManager from opening. The built-in defaults remain safe.
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var path = Path.GetFullPath(string.IsNullOrWhiteSpace(filePath) ? DefaultFilePath : filePath);
        var directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The settings file must have a parent directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
