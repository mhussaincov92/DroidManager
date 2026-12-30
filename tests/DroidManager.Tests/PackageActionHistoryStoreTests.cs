using System.Text.Json;
using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class PackageActionHistoryStoreTests
{
    [Fact]
    public void Append_WritesLocalJsonLineWithSerialSuffixAndBeforeAfterState()
    {
        var folder = Path.Combine(Path.GetTempPath(), "DroidManager.Tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "history.jsonl");
        try
        {
            PackageActionHistoryStore.Append(new PackageActionHistoryEntry(
                DateTimeOffset.Parse("2026-12-30T10:00:00Z"), "Disable", "Test phone", "CDEF", 10,
                "Example", "com.example.system", "Enabled for user", "Disabled for user", true, "Verified"), path);
            var line = Assert.Single(File.ReadAllLines(path));
            using var json = JsonDocument.Parse(line);
            Assert.Equal("com.example.system", json.RootElement.GetProperty("PackageName").GetString());
            Assert.Equal("CDEF", json.RootElement.GetProperty("DeviceSerialSuffix").GetString());
            Assert.Equal("Enabled for user", json.RootElement.GetProperty("PreviousState").GetString());
            Assert.Equal("Disabled for user", json.RootElement.GetProperty("ResultingState").GetString());
            Assert.False(line.Contains("full-device-serial", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
