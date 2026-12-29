using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AdbDevicesParserTests
{
    [Fact]
    public void Parse_ReturnsAuthorisedDeviceAndMetadata()
    {
        const string output = "List of devices attached\nABC123\tdevice product:taipei model:XT2435_2 device:taipei transport_id:4\n";

        var devices = AdbDevicesParser.Parse(output);

        var device = Assert.Single(devices);
        Assert.Equal("ABC123", device.Serial);
        Assert.Equal("device", device.State);
        Assert.Equal("taipei", device.Product);
        Assert.Equal("XT2435_2", device.Model);
        Assert.Equal("XT2435 2", device.DisplayModel);
        Assert.Equal("4", device.TransportId);
        Assert.True(device.IsAuthorised);
    }

    [Fact]
    public void Parse_PreservesUnauthorisedAndOfflineStates()
    {
        const string output = "List of devices attached\nPHONE1\tunauthorized usb:1-1\nPHONE2 offline\n";

        var devices = AdbDevicesParser.Parse(output);

        Assert.Equal(2, devices.Count);
        Assert.Equal("unauthorized", devices[0].State);
        Assert.False(devices[0].IsAuthorised);
        Assert.Equal("offline", devices[1].State);
        Assert.False(devices[1].IsAuthorised);
    }

    [Fact]
    public void Parse_IgnoresHeadersDaemonMessagesAndBlankLines()
    {
        const string output = "* daemon started successfully\n\nList of devices attached\n\n";

        var devices = AdbDevicesParser.Parse(output);

        Assert.Empty(devices);
    }

    [Fact]
    public void Parse_HandlesMissingOptionalMetadata()
    {
        const string output = "List of devices attached\nSERIAL device\n";

        var device = Assert.Single(AdbDevicesParser.Parse(output));

        Assert.Null(device.Model);
        Assert.Null(device.Product);
        Assert.Equal("Not reported", device.DisplayModel);
    }

    [Fact]
    public void Parse_RejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => AdbDevicesParser.Parse(null!));
    }
}
