using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AppSettingsStoreTests
{
    [Fact]
    public void Load_WhenNoSettingsFileExists_UsesExistingDisplayBehaviour()
    {
        var path = CreateTemporarySettingsPath();

        var settings = AppSettingsStore.Load(path);

        Assert.True(settings.ShowPackageIdsInInstalledApps);
        Assert.False(settings.AdvancedModeEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAndLoad_PreservesPackageIdDisplayPreference(bool showPackageIds)
    {
        var path = CreateTemporarySettingsPath();

        try
        {
            var settings = new AppSettings
            {
                ShowPackageIdsInInstalledApps = showPackageIds,
                AdvancedModeEnabled = true
            };

            AppSettingsStore.Save(settings, path);
            var loaded = AppSettingsStore.Load(path);

            Assert.Equal(showPackageIds, loaded.ShowPackageIdsInInstalledApps);
            Assert.True(loaded.AdvancedModeEnabled);
        }
        finally
        {
            DeleteTemporarySettingsFolder(path);
        }
    }

    [Fact]
    public void Load_WhenSettingsFileIsMalformed_FallsBackToDefaults()
    {
        var path = CreateTemporarySettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not valid JSON");

        try
        {
            var settings = AppSettingsStore.Load(path);
            Assert.True(settings.ShowPackageIdsInInstalledApps);
        }
        finally
        {
            DeleteTemporarySettingsFolder(path);
        }
    }

    private static string CreateTemporarySettingsPath() =>
        Path.Combine(
            Path.GetTempPath(),
            "DroidManager.Tests",
            Guid.NewGuid().ToString("N"),
            "settings.json");

    private static void DeleteTemporarySettingsFolder(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
