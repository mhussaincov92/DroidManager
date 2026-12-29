using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Xunit;

namespace DroidManager.Accessibility.Tests;

public sealed class MainWindowAccessibilityTests
{
    [Fact]
    public void MainWindow_ExposesAccessibleNamesKeyboardFocusAndLiveStatus()
    {
        using var app = LaunchDroidManager();
        var window = WaitForMainWindow(app);

        Assert.Equal("DroidManager main window", window.Current.Name);
        Assert.Equal(ControlType.Window, window.Current.ControlType);

        var refresh = FindByName(window, "Refresh connected Android devices");
        Assert.Equal(ControlType.Button, refresh.Current.ControlType);
        Assert.True(refresh.Current.IsEnabled, "Refresh must remain enabled during an asynchronous scan so keyboard focus is not lost.");
        Assert.True(refresh.Current.IsKeyboardFocusable, $"The refresh button must be keyboard focusable. IsEnabled={refresh.Current.IsEnabled}; IsOffscreen={refresh.Current.IsOffscreen}; HasKeyboardFocus={refresh.Current.HasKeyboardFocus}.");
        Assert.Equal("RefreshDevicesButton", refresh.Current.AutomationId);
        Assert.False(string.IsNullOrWhiteSpace(refresh.Current.HelpText));

        var updateButton = FindByName(window, "Check for updates from GitHub Releases");
        Assert.Equal(ControlType.Button, updateButton.Current.ControlType);
        Assert.True(updateButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(updateButton.Current.HelpText));

        var aboutButton = FindByName(window, "Open About DroidManager");
        Assert.Equal(ControlType.Button, aboutButton.Current.ControlType);
        Assert.True(aboutButton.Current.IsKeyboardFocusable);

        var sections = FindByName(window, "DroidManager sections");
        Assert.Equal(ControlType.Tab, sections.Current.ControlType);
        Assert.True(sections.Current.IsKeyboardFocusable);
        Assert.Contains("Ctrl+Tab", sections.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Shift+Tab", sections.Current.HelpText, StringComparison.Ordinal);

        var expectedTabs = new[]
        {
            "Devices",
            "Installed apps",
            "Permissions Explorer",
            "APK backup",
            "Restore, planned",
            "Debloat, planned",
            "History, planned"
        };

        foreach (var tabName in expectedTabs)
        {
            var tab = FindByName(sections, tabName);
            Assert.Equal(ControlType.TabItem, tab.Current.ControlType);
            Assert.True(tab.Current.IsKeyboardFocusable);
        }

        var deviceGrid = FindByName(window, "Connected Android devices");
        Assert.Equal(ControlType.DataGrid, deviceGrid.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(deviceGrid.Current.HelpText));

        var headerItems = deviceGrid.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.HeaderItem));

        var actualHeaders = headerItems
            .Cast<AutomationElement>()
            .Select(element => element.Current.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("Device serial", actualHeaders);
        Assert.Contains("Connection state", actualHeaders);
        Assert.Contains("Model", actualHeaders);
        Assert.Contains("Product", actualHeaders);

        var installedAppsTab = FindByName(sections, "Installed apps");
        ((SelectionItemPattern)installedAppsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var loadAppsButton = FindByName(window, "Load installed apps for the selected Android device");
        Assert.Equal(ControlType.Button, loadAppsButton.Current.ControlType);
        Assert.True(loadAppsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(loadAppsButton.Current.HelpText));

        var loadDetailsButton = FindByName(window, "Read details for the selected Android app");
        Assert.Equal(ControlType.Button, loadDetailsButton.Current.ControlType);
        Assert.True(loadDetailsButton.Current.IsKeyboardFocusable);
        Assert.True(loadDetailsButton.Current.IsEnabled, "Keep the details action keyboard reachable; it explains when no app is selected.");
        ((InvokePattern)loadDetailsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackageDetailsStatus", "No app selected"),
            "The details action must explain that an app row needs to be selected.");
        Assert.False(string.IsNullOrWhiteSpace(loadDetailsButton.Current.HelpText));

        var packageDetailsStatus = FindByAutomationId(window, "PackageDetailsStatus");
        Assert.False(string.IsNullOrWhiteSpace(packageDetailsStatus.Current.Name));

        var searchBox = FindByName(window, "Search installed Android apps");
        Assert.Equal(ControlType.Edit, searchBox.Current.ControlType);
        Assert.True(searchBox.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(searchBox.Current.HelpText));
        Assert.Equal("PackageSearchBox", searchBox.Current.AutomationId);

        var packageTabs = FindByName(window, "Installed app types");
        Assert.Equal(ControlType.Tab, packageTabs.Current.ControlType);
        Assert.Contains("Ctrl+PageDown", packageTabs.Current.HelpText, StringComparison.Ordinal);
        var installedAppsKeyboardHelp = FindByAutomationId(window, "InstalledAppsKeyboardHelp");
        Assert.Contains("Ctrl+Tab", installedAppsKeyboardHelp.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("Ctrl+PageDown", installedAppsKeyboardHelp.Current.HelpText, StringComparison.Ordinal);
        var userAppsTab = FindByName(packageTabs, "User apps");
        Assert.Equal(ControlType.TabItem, userAppsTab.Current.ControlType);
        Assert.True(userAppsTab.Current.IsKeyboardFocusable);
        var systemAppsTab = FindByName(packageTabs, "System apps");
        Assert.Equal(ControlType.TabItem, systemAppsTab.Current.ControlType);
        Assert.True(systemAppsTab.Current.IsKeyboardFocusable);

        var userPackagesGrid = FindByName(window, "User-installed Android applications");
        Assert.Equal(ControlType.DataGrid, userPackagesGrid.Current.ControlType);
        AssertPackageGridHeaders(userPackagesGrid);

        userPackagesGrid.SetFocus();
        SendControlPageKey(pageDown: true);
        Assert.True(WaitForSelection(systemAppsTab, selected: true),
            "Ctrl+PageDown must switch from User apps to System apps while focus is inside the package table.");
        SendControlPageKey(pageDown: false);
        Assert.True(WaitForSelection(userAppsTab, selected: true),
            "Ctrl+PageUp must switch from System apps to User apps while focus is inside the package table.");

        userPackagesGrid.SetFocus();
        SendControlTab();
        var permissionsSectionForShortcut = FindByName(sections, "Permissions Explorer");
        Assert.True(WaitForSelection(permissionsSectionForShortcut, selected: true),
            "Ctrl+Tab must leave the nested app table and move to the next main section.");
        SendControlTab(reverse: true);
        Assert.True(WaitForSelection(installedAppsTab, selected: true),
            "Ctrl+Shift+Tab must return to Installed apps from inside a nested package table.");

        ((SelectionItemPattern)systemAppsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        Assert.True(loadDetailsButton.Current.IsEnabled, "The selected-app details action must remain enabled when a category has no selected row so keyboard and screen-reader users can still reach it.");
        Assert.True(loadDetailsButton.Current.IsKeyboardFocusable, "The selected-app details action must remain keyboard focusable after switching categories.");
        ((InvokePattern)loadDetailsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackageDetailsStatus", "No app selected"),
            "Invoking details without a selected row must explain how to continue.");
        var systemPackagesGrid = FindByName(window, "System-installed Android applications");
        Assert.Equal(ControlType.DataGrid, systemPackagesGrid.Current.ControlType);
        AssertPackageGridHeaders(systemPackagesGrid);

        var permissionsTab = FindByName(sections, "Permissions Explorer");
        Assert.Equal(ControlType.TabItem, permissionsTab.Current.ControlType);
        Assert.True(permissionsTab.Current.IsKeyboardFocusable);
        ((SelectionItemPattern)permissionsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var loadPermissionsButton = FindByName(window, "Read permissions for the selected Android app");
        Assert.Equal(ControlType.Button, loadPermissionsButton.Current.ControlType);
        Assert.True(loadPermissionsButton.Current.IsEnabled, "The permissions action must remain reachable when no app is selected.");
        Assert.True(loadPermissionsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(loadPermissionsButton.Current.HelpText));
        ((InvokePattern)loadPermissionsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "The permissions action must explain how to select an app when none is selected.");

        var permissionsGrid = FindByName(window, "Permissions for the selected Android app");
        Assert.Equal(ControlType.DataGrid, permissionsGrid.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(permissionsGrid.Current.HelpText));
        var permissionHeaders = permissionsGrid.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.HeaderItem))
            .Cast<AutomationElement>()
            .Select(element => element.Current.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Permission name", permissionHeaders);
        Assert.Contains("Requested", permissionHeaders);
        Assert.Contains("Grant category", permissionHeaders);
        Assert.Contains("Protection type", permissionHeaders);
        Assert.Contains("Protection level", permissionHeaders);
        Assert.Contains("Permission group", permissionHeaders);
        Assert.Contains("Special access route", permissionHeaders);
        Assert.Contains("Current grant state", permissionHeaders);
        Assert.Contains("Android user", permissionHeaders);
        Assert.Contains("Grant flags", permissionHeaders);
        Assert.Contains("Change readiness", permissionHeaders);

        var openSettingsButton = FindByName(window, "Open Android special-access Settings for the selected permission");
        Assert.Equal(ControlType.Button, openSettingsButton.Current.ControlType);
        Assert.True(openSettingsButton.Current.IsEnabled, "The Settings route action must remain keyboard reachable when no app is selected.");
        Assert.True(openSettingsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(openSettingsButton.Current.HelpText));
        ((InvokePattern)openSettingsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "The Settings route action must explain that an app must be selected first.");


        var apkBackupTab = FindByName(sections, "APK backup");
        Assert.Equal(ControlType.TabItem, apkBackupTab.Current.ControlType);
        Assert.True(apkBackupTab.Current.IsKeyboardFocusable);
        ((SelectionItemPattern)apkBackupTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var inspectApkSetButton = FindByName(window, "Inspect APK set for the selected Android app");
        Assert.Equal(ControlType.Button, inspectApkSetButton.Current.ControlType);
        Assert.True(inspectApkSetButton.Current.IsEnabled, "The APK inspection action must remain keyboard reachable without an app selection.");
        Assert.True(inspectApkSetButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(inspectApkSetButton.Current.HelpText));
        ((InvokePattern)inspectApkSetButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No app selected"),
            "The APK inspection action must explain that an app must be selected first.");

        var createApkBackupButton = FindByName(window, "Create an APK-only backup for the selected Android app");
        Assert.Equal(ControlType.Button, createApkBackupButton.Current.ControlType);
        Assert.True(createApkBackupButton.Current.IsEnabled, "The APK backup action must remain keyboard reachable without an app selection.");
        Assert.True(createApkBackupButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(createApkBackupButton.Current.HelpText));
        ((InvokePattern)createApkBackupButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No app selected"),
            "The APK backup action must explain that an app must be selected first.");

        var cancelApkBackupButton = FindByName(window, "Cancel the running APK backup");
        Assert.Equal(ControlType.Button, cancelApkBackupButton.Current.ControlType);
        Assert.True(cancelApkBackupButton.Current.IsEnabled);
        Assert.True(cancelApkBackupButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(cancelApkBackupButton.Current.HelpText));
        ((InvokePattern)cancelApkBackupButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No APK backup is running"),
            "The cancel action must explain that no backup is running.");

        var apkBackupGrid = FindByName(window, "Installed APK files for the selected Android app");
        Assert.Equal(ControlType.DataGrid, apkBackupGrid.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(apkBackupGrid.Current.HelpText));
        var apkHeaders = apkBackupGrid.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.HeaderItem))
            .Cast<AutomationElement>()
            .Select(element => element.Current.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("APK component", apkHeaders);
        Assert.Contains("APK filename", apkHeaders);
        Assert.Contains("Android source path", apkHeaders);

        ((SelectionItemPattern)permissionsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var changePermissionButton = FindByName(window, "Change the selected Android runtime permission");
        Assert.Equal(ControlType.Button, changePermissionButton.Current.ControlType);
        Assert.True(changePermissionButton.Current.IsEnabled, "The permission-change action must remain keyboard reachable when no permission row is selected.");
        Assert.True(changePermissionButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(changePermissionButton.Current.HelpText));
        ((InvokePattern)changePermissionButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "Without a selected app in this test environment, the permission-change action must explain that an app must be selected first.");

        ((SelectionItemPattern)installedAppsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        ((InvokePattern)loadAppsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "InstalledAppsStatus", "No device selected"),
            "The app inventory must explain that a device must be selected before querying packages.");

        var connectionStatus = FindByAutomationId(window, "DeviceConnectionStatus");
        var applicationStatus = FindByAutomationId(window, "ApplicationStatus");
        Assert.Contains(
            "Installed apps were not loaded because no device is selected.",
            applicationStatus.Current.Name,
            StringComparison.OrdinalIgnoreCase);

        AssertLiveRegionAnnouncesRefresh(refresh, connectionStatus);
        AssertAboutWindowIsAccessible(aboutButton);
    }


    private const byte VkControl = 0x11;
    private const byte VkShift = 0x10;
    private const byte VkTab = 0x09;
    private const byte VkPageUp = 0x21;
    private const byte VkPageDown = 0x22;
    private const uint KeyUp = 0x0002;

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

    private static void SendControlTab(bool reverse = false)
    {
        keybd_event(VkControl, 0, 0, UIntPtr.Zero);
        if (reverse)
        {
            keybd_event(VkShift, 0, 0, UIntPtr.Zero);
        }

        keybd_event(VkTab, 0, 0, UIntPtr.Zero);
        keybd_event(VkTab, 0, KeyUp, UIntPtr.Zero);

        if (reverse)
        {
            keybd_event(VkShift, 0, KeyUp, UIntPtr.Zero);
        }

        keybd_event(VkControl, 0, KeyUp, UIntPtr.Zero);
    }

    private static void SendControlPageKey(bool pageDown)
    {
        keybd_event(VkControl, 0, 0, UIntPtr.Zero);
        var key = pageDown ? VkPageDown : VkPageUp;
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, KeyUp, UIntPtr.Zero);
        keybd_event(VkControl, 0, KeyUp, UIntPtr.Zero);
    }

    private static bool WaitForSelection(AutomationElement element, bool selected)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            try
            {
                if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern)
                    && ((SelectionItemPattern)pattern).Current.IsSelected == selected)
                {
                    return true;
                }
            }
            catch (ElementNotAvailableException)
            {
                // WPF can recreate tab automation peers during focus navigation.
            }

            Thread.Sleep(100);
        }

        return false;
    }

    private static void AssertPackageGridHeaders(AutomationElement packagesGrid)
    {
        Assert.False(string.IsNullOrWhiteSpace(packagesGrid.Current.HelpText));

        var packageHeaders = packagesGrid.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.HeaderItem))
            .Cast<AutomationElement>()
            .Select(element => element.Current.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("App name", packageHeaders);
        Assert.Contains("Name source", packageHeaders);
        Assert.Contains("Package ID", packageHeaders);
        Assert.Contains("Version code", packageHeaders);
        Assert.Contains("Android UID", packageHeaders);
    }

    private static bool WaitForText(AutomationElement root, string automationId, string text)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            var element = root.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));

            if (element is not null)
            {
                var accessibleText = element.Current.Name;
                if (accessibleText.Contains(text, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            Thread.Sleep(100);
        }

        return false;
    }

    private static void AssertAboutWindowIsAccessible(AutomationElement aboutButton)
    {
        var invoke = (InvokePattern)aboutButton.GetCurrentPattern(InvokePattern.Pattern);
        invoke.Invoke();

        var aboutWindow = WaitForElementByName("About DroidManager");
        Assert.Equal(ControlType.Window, aboutWindow.Current.ControlType);
        Assert.Equal("DroidManager product name", FindByName(aboutWindow, "DroidManager product name").Current.Name);
        Assert.Equal("Developer: Majid Hussain", FindByName(aboutWindow, "Developer: Majid Hussain").Current.Name);
        Assert.Equal("Copyright © 2026 Majid Hussain", FindByName(aboutWindow, "Copyright © 2026 Majid Hussain").Current.Name);
        Assert.False(string.IsNullOrWhiteSpace(FindByName(aboutWindow, "DroidManager version").Current.Name));

        var closeButton = FindByName(aboutWindow, "Close About DroidManager window");
        Assert.True(closeButton.Current.IsKeyboardFocusable);
        ((InvokePattern)closeButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static void AssertLiveRegionAnnouncesRefresh(
        AutomationElement refreshButton,
        AutomationElement liveStatus)
    {
        using var announced = new ManualResetEventSlim(false);
        AutomationEventHandler handler = (_, _) => announced.Set();

        Automation.AddAutomationEventHandler(
            AutomationElementIdentifiers.LiveRegionChangedEvent,
            liveStatus,
            TreeScope.Element,
            handler);

        try
        {
            var invoke = (InvokePattern)refreshButton.GetCurrentPattern(InvokePattern.Pattern);
            invoke.Invoke();

            Assert.True(
                announced.Wait(TimeSpan.FromSeconds(5)),
                "Refreshing devices should raise a UI Automation LiveRegionChanged event for the connection status.");
        }
        finally
        {
            Automation.RemoveAutomationEventHandler(
                AutomationElementIdentifiers.LiveRegionChangedEvent,
                liveStatus,
                handler);
        }
    }

    private static AutomationElement FindByAutomationId(AutomationElement root, string automationId)
    {
        var element = root.FindFirst(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));

        return element ?? throw new Xunit.Sdk.XunitException(
            $"The UI Automation tree did not contain an element with AutomationId '{automationId}'.");
    }

    private static AutomationElement FindByName(AutomationElement root, string name)
    {
        var element = root.FindFirst(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));

        return element ?? throw new Xunit.Sdk.XunitException(
            $"The UI Automation tree did not contain an element named '{name}'.");
    }

    private static AutomationElement WaitForElementByName(string name)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            var element = AutomationElement.RootElement.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.NameProperty, name));

            if (element is not null)
            {
                return element;
            }

            Thread.Sleep(100);
        }

        throw new Xunit.Sdk.XunitException($"A UI Automation window named '{name}' did not appear.");
    }

    private static Process LaunchDroidManager()
    {
        var repositoryRoot = FindRepositoryRoot();
        var appPath = Path.Combine(
            repositoryRoot,
            "src",
            "DroidManager.App",
            "bin",
            "Release",
            "net10.0-windows",
            "DroidManager.exe");

        Assert.True(File.Exists(appPath), $"Build the WPF app before running accessibility tests. Expected: {appPath}");

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = appPath,
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false
        });

        return process ?? throw new Xunit.Sdk.XunitException("Windows did not start DroidManager.");
    }

    private static AutomationElement WaitForMainWindow(Process process)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(20))
        {
            process.Refresh();

            if (process.HasExited)
            {
                throw new Xunit.Sdk.XunitException(
                    $"DroidManager exited before its main window appeared. Exit code: {process.ExitCode}.");
            }

            if (process.MainWindowHandle != IntPtr.Zero)
            {
                return AutomationElement.FromHandle(process.MainWindowHandle);
            }

            Thread.Sleep(100);
        }

        throw new Xunit.Sdk.XunitException("DroidManager's main window did not appear within 20 seconds.");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DroidManager.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate DroidManager.sln from the test output directory.");
    }
}
