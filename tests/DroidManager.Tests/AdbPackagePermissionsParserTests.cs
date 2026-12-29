using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AdbPackagePermissionsParserTests
{
    [Fact]
    public void Parse_SeparatesRequestedInstallAndPerUserRuntimePermissions()
    {
        const string output = """
            Packages:
              Package [com.example.vault] (abc123):
                requested permissions:
                  android.permission.INTERNET
                  android.permission.CAMERA
                  android.permission.ACCESS_FINE_LOCATION: restricted=true
                  com.example.vault.permission.SYNC
                install permissions:
                  android.permission.INTERNET: granted=true
                User 0: ceDataInode=123 installed=true hidden=false
                  runtime permissions:
                    android.permission.CAMERA: granted=false, flags=[ USER_SET ]
                    android.permission.ACCESS_FINE_LOCATION: granted=true, flags=[ USER_SET|USER_FIXED ]
                User 10: ceDataInode=456 installed=true hidden=false
                  runtime permissions:
                    android.permission.CAMERA: granted=true, flags=[ POLICY_FIXED ]
            """;

        var permissions = AdbPackagePermissionsParser.Parse(output);

        var internet = Assert.Single(permissions.Where(item => item.PermissionName == "android.permission.INTERNET"));
        Assert.Equal("Install-time", internet.GrantCategory);
        Assert.True(internet.IsRequested);
        Assert.True(internet.IsGranted);
        Assert.Equal("Granted", internet.GrantStateDisplay);
        Assert.Null(internet.AndroidUserId);

        var cameraEntries = permissions
            .Where(item => item.PermissionName == "android.permission.CAMERA")
            .OrderBy(item => item.AndroidUserId)
            .ToArray();
        Assert.Equal(2, cameraEntries.Length);
        Assert.False(cameraEntries[0].IsGranted);
        Assert.Equal(0, cameraEntries[0].AndroidUserId);
        Assert.Equal(new[] { "USER_SET" }, cameraEntries[0].Flags);
        Assert.True(cameraEntries[1].IsGranted);
        Assert.Equal(10, cameraEntries[1].AndroidUserId);
        Assert.Equal(new[] { "POLICY_FIXED" }, cameraEntries[1].Flags);

        var location = Assert.Single(permissions.Where(item => item.PermissionName == "android.permission.ACCESS_FINE_LOCATION"));
        Assert.True(location.IsGranted);
        Assert.Equal(0, location.AndroidUserId);
        Assert.Equal(new[] { "USER_SET", "USER_FIXED" }, location.Flags);

        var sync = Assert.Single(permissions.Where(item => item.PermissionName == "com.example.vault.permission.SYNC"));
        Assert.Equal("Requested only", sync.GrantCategory);
        Assert.True(sync.IsRequested);
        Assert.Null(sync.IsGranted);
        Assert.Equal("No grant entry reported", sync.GrantStateDisplay);
    }

    [Fact]
    public void Parse_DoesNotTreatMissingGrantRecordAsDenied()
    {
        var permission = Assert.Single(AdbPackagePermissionsParser.Parse(
            "requested permissions:\n  com.example.app.permission.CUSTOM\n"));

        Assert.Null(permission.IsGranted);
        Assert.Equal("No grant entry reported", permission.GrantStateDisplay);
    }

    [Fact]
    public void Parse_HandlesRuntimeSectionWithoutAnAndroidUserHeader()
    {
        const string output = """
            requested permissions:
              android.permission.RECORD_AUDIO
            runtime permissions:
              android.permission.RECORD_AUDIO: granted=true, flags=[]
            """;

        var permission = Assert.Single(AdbPackagePermissionsParser.Parse(output));

        Assert.True(permission.IsGranted);
        Assert.Null(permission.AndroidUserId);
        Assert.Equal("Not reported", permission.AndroidUserDisplay);
        Assert.Equal("No flags reported", permission.FlagsDisplay);
    }

    [Fact]
    public void Parse_IgnoresMalformedLinesAndRejectsNullInput()
    {
        const string output = """
            requested permissions:
              permission:
              not a permission
              android.permission.CAMERA
            runtime permissions:
              random output
              android.permission.CAMERA: granted=false, flags=[ USER_SET ]
            """;

        var permission = Assert.Single(AdbPackagePermissionsParser.Parse(output));
        Assert.Equal("android.permission.CAMERA", permission.PermissionName);
        Assert.False(permission.IsGranted);
        Assert.Throws<ArgumentNullException>(() => AdbPackagePermissionsParser.Parse(null!));
    }
}
