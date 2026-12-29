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
        Assert.True(location.IsRestricted);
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

    [Fact]
    public void Parse_EnrichesEntriesWithDeviceProtectionLevelGroupAndTargetSdk()
    {
        const string dump = """
            Package [com.example.camera] (abc123):
              versionCode=420 minSdk=26 targetSdk=35
              requested permissions:
                android.permission.CAMERA
              User 0: ceDataInode=123 installed=true hidden=false
                runtime permissions:
                  android.permission.CAMERA: granted=false, flags=[ USER_SET ]
            """;

        const string catalogue = """
            All Permissions:

            + group:android.permission-group.CAMERA
             package:android
             label:Camera
             description:Take photos and record video.
            + permission:android.permission.CAMERA
             package:android
             label:Take pictures
             description:Allows the app to use the camera.
             protectionLevel:dangerous
            """;

        var definitions = AndroidPermissionCatalogParser.Parse(catalogue);
        var details = AdbPackageDetailsParser.Parse(dump);
        var permission = Assert.Single(AdbPackagePermissionsParser.Parse(dump, definitions, details.TargetSdkVersion));

        Assert.Equal(35, details.TargetSdkVersion);
        Assert.Equal("Dangerous — runtime user approval", permission.ProtectionTypeDisplay);
        Assert.Equal("dangerous", permission.ProtectionLevel);
        Assert.Equal("android.permission-group.CAMERA", permission.PermissionGroup);
        Assert.Equal("android", permission.DefiningPackage);
        Assert.Equal("Take pictures", permission.PermissionLabel);
        Assert.Equal("Allows the app to use the camera.", permission.PermissionDescription);
        Assert.Equal(35, permission.TargetSdkVersion);
        Assert.True(permission.CanChangeRuntimePermission);
        Assert.Contains("Eligible", permission.ChangeReadinessDisplay);
    }

    [Fact]
    public void Parse_DoesNotOfferChangesForRestrictedOrFixedPermissions()
    {
        const string restrictedDump = """
            Package [com.example.files] (abc123):
              versionCode=1 minSdk=26 targetSdk=35
              requested permissions:
                android.permission.READ_EXTERNAL_STORAGE: restricted=true
              User 0: ceDataInode=123 installed=true hidden=false
                runtime permissions:
                  android.permission.READ_EXTERNAL_STORAGE: granted=false, flags=[ USER_SET ]
            """;
        const string fixedDump = """
            Package [com.example.camera] (abc123):
              versionCode=1 minSdk=26 targetSdk=35
              requested permissions:
                android.permission.CAMERA
              User 0: ceDataInode=123 installed=true hidden=false
                runtime permissions:
                  android.permission.CAMERA: granted=false, flags=[ USER_FIXED ]
            """;
        var definition = new AndroidPermissionDefinition(
            "android.permission.READ_EXTERNAL_STORAGE", "android", "Storage", null, null, "dangerous");
        var cameraDefinition = new AndroidPermissionDefinition(
            "android.permission.CAMERA", "android", "Camera", null, null, "dangerous");

        var restricted = Assert.Single(AdbPackagePermissionsParser.Parse(
            restrictedDump,
            new Dictionary<string, AndroidPermissionDefinition> { [definition.PermissionName] = definition },
            35));
        var fixedPermission = Assert.Single(AdbPackagePermissionsParser.Parse(
            fixedDump,
            new Dictionary<string, AndroidPermissionDefinition> { [cameraDefinition.PermissionName] = cameraDefinition },
            35));

        Assert.False(restricted.CanChangeRuntimePermission);
        Assert.Contains("restricted", restricted.ChangeReadinessDisplay, StringComparison.OrdinalIgnoreCase);
        Assert.False(fixedPermission.CanChangeRuntimePermission);
        Assert.Contains("fixed", fixedPermission.ChangeReadinessDisplay, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_RequiresDangerousLevelAndTargetSdkAtLeast23()
    {
        const string dump = """
            Package [com.example.app] (abc123):
              versionCode=1 minSdk=21 targetSdk=35
              requested permissions:
                android.permission.CAMERA
              User 0: ceDataInode=123 installed=true hidden=false
                runtime permissions:
                  android.permission.CAMERA: granted=false, flags=[ USER_SET ]
            """;
        var definition = new AndroidPermissionDefinition(
            "android.permission.CAMERA", "android", "Camera", null, null, "dangerous");

        var lowTarget = Assert.Single(AdbPackagePermissionsParser.Parse(
            dump,
            new Dictionary<string, AndroidPermissionDefinition> { [definition.PermissionName] = definition },
            22));
        var notDangerous = Assert.Single(AdbPackagePermissionsParser.Parse(
            dump,
            new Dictionary<string, AndroidPermissionDefinition>
            {
                [definition.PermissionName] = definition with { ProtectionLevel = "signature|privileged" }
            },
            35));

        Assert.False(lowTarget.CanChangeRuntimePermission);
        Assert.Contains("target SDK", lowTarget.ChangeReadinessDisplay, StringComparison.OrdinalIgnoreCase);
        Assert.False(notDangerous.CanChangeRuntimePermission);
        Assert.Contains("dangerous", notDangerous.ChangeReadinessDisplay, StringComparison.OrdinalIgnoreCase);
    }
 
    [Fact]
    public void Parse_RefusesUnknownPermissionFlagsUntilReviewed()
    {
        const string dump = """
            Package [com.example.camera] (abc123):
              versionCode=1 minSdk=26 targetSdk=35
              requested permissions:
                android.permission.CAMERA
              User 0: ceDataInode=123 installed=true hidden=false
                runtime permissions:
                  android.permission.CAMERA: granted=false, flags=[ USER_SET|OEM_POLICY_SPECIAL ]
            """;
        var definition = new AndroidPermissionDefinition(
            "android.permission.CAMERA", "android", "Camera", null, null, "dangerous");

        var permission = Assert.Single(AdbPackagePermissionsParser.Parse(
            dump,
            new Dictionary<string, AndroidPermissionDefinition> { [definition.PermissionName] = definition },
            35));

        Assert.False(permission.CanChangeRuntimePermission);
        Assert.Contains("manual review", permission.ChangeReadinessDisplay, StringComparison.OrdinalIgnoreCase);
    }

}

public sealed class AndroidPermissionCatalogParserTests
{
    [Fact]
    public void Parse_ReadsGroupedAndUngroupedDefinitionsAndProtectionFlags()
    {
        const string output = """
            All Permissions:
            + group:android.permission-group.CAMERA
             package:android
             label:Camera
             description:Camera permissions
            + permission:android.permission.CAMERA
             package:android
             label:Take pictures
             description:Allows an app to use the camera.
             protectionLevel:dangerous
            + permission:android.permission.SYSTEM_ALERT_WINDOW
             package:android
             label:Display over other apps
             description:Draw over other apps.
             protectionLevel:signature|appop|installer
            + ungrouped:
            + permission:com.example.owner.permission.SYNC
             package:com.example.owner
             label:null
             description:null
             protectionLevel:normal
            """;

        var definitions = AndroidPermissionCatalogParser.Parse(output);

        Assert.Equal(3, definitions.Count);
        var camera = definitions["android.permission.CAMERA"];
        Assert.Equal("android.permission-group.CAMERA", camera.PermissionGroup);
        Assert.Equal("android", camera.DefiningPackage);
        Assert.Equal("Take pictures", camera.Label);
        Assert.Equal("dangerous", camera.ProtectionLevel);
        Assert.Equal("Dangerous (runtime)", camera.ProtectionTypeDisplay);

        var overlay = definitions["android.permission.SYSTEM_ALERT_WINDOW"];
        Assert.Equal("signature|appop|installer", overlay.ProtectionLevel);
        Assert.Equal("Signature (platform-controlled)", overlay.ProtectionTypeDisplay);

        var custom = definitions["com.example.owner.permission.SYNC"];
        Assert.Null(custom.PermissionGroup);
        Assert.Null(custom.Label);
        Assert.Null(custom.Description);
        Assert.Equal("Normal (install-time)", custom.ProtectionTypeDisplay);
    }

    [Fact]
    public void Parse_RejectsNullAndIgnoresMalformedEntries()
    {
        Assert.Empty(AndroidPermissionCatalogParser.Parse("All Permissions:\nnot a permission\n"));
        Assert.Throws<ArgumentNullException>(() => AndroidPermissionCatalogParser.Parse(null!));
    }
}
