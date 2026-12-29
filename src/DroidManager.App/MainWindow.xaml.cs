using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Automation.Peers;
using DroidManager.App.Services;
using DroidManager.Core;

namespace DroidManager.App;

public partial class MainWindow : Window
{
    private readonly AdbCli _adb = new();
    private bool _isRefreshing;

    public ObservableCollection<AndroidDevice> Devices { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        Loaded += async (_, _) => await RefreshDevicesAsync();
    }

    private async void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private static void SetLiveText(System.Windows.Controls.TextBlock target, string value)
    {
        target.Text = value;
        var peer = UIElementAutomationPeer.FromElement(target)
            ?? UIElementAutomationPeer.CreatePeerForElement(target);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async Task RefreshDevicesAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        RefreshDevicesButton.IsEnabled = false;
        SetLiveText(ConnectionStatusText, "Checking ADB and connected devices…");
        SetLiveText(FooterStatusText, "Running read-only command: adb devices -l");

        try
        {
            var result = await _adb.RunDevicesAsync();
            if (!result.Success)
            {
                SetLiveText(ConnectionStatusText, result.StandardError);
                SetLiveText(FooterStatusText, "Device scan did not complete. No changes were made to the phone.");
                Devices.Clear();
                return;
            }

            var found = AdbDevicesParser.Parse(result.StandardOutput);
            Devices.Clear();
            foreach (var device in found)
            {
                Devices.Add(device);
            }

            var authorised = found.Count(device => device.IsAuthorised);
            var other = found.Count - authorised;
            SetLiveText(ConnectionStatusText, found.Count == 0
                ? "ADB is available, but no Android devices were found. Check USB debugging and the USB connection."
                : $"Found {found.Count} device(s): {authorised} authorised, {other} needing attention.");
            SetLiveText(FooterStatusText, "Scan complete. DroidManager has not installed, removed, disabled or changed anything.");
        }
        catch (Exception ex)
        {
            SetLiveText(ConnectionStatusText, $"Device scan failed: {ex.Message}");
            SetLiveText(FooterStatusText, "No device changes were performed.");
        }
        finally
        {
            RefreshDevicesButton.IsEnabled = true;
            _isRefreshing = false;
        }
    }
}
