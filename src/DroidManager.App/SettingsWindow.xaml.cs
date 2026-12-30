using System.Windows;
using DroidManager.Core;

namespace DroidManager.App;

public partial class SettingsWindow : Window
{
    public bool ShowPackageIdsInInstalledApps =>
        ShowPackageIdsCheckBox.IsChecked == true;

    public bool AdvancedModeEnabled => AdvancedModeCheckBox.IsChecked == true;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        ShowPackageIdsCheckBox.IsChecked = settings.ShowPackageIdsInInstalledApps;
        AdvancedModeCheckBox.IsChecked = settings.AdvancedModeEnabled;
        AdvancedModeCheckBox.Checked += AdvancedModeCheckBox_Checked;
        Loaded += (_, _) => ShowPackageIdsCheckBox.Focus();
    }

    private void AdvancedModeCheckBox_Checked(object sender, RoutedEventArgs e)
    {
        var warning = "WARNING — ADVANCED ANDROID SYSTEM-PACKAGE MANAGEMENT\n\n"
            + "This mode permits changes to system apps for an Android user. Some packages are essential for the launcher, Settings, accessibility, calls, permissions, connectivity, updates and startup.\n\n"
            + "Disabling or uninstalling an essential package can remove important functions, prevent normal startup or leave the phone unusable. Recovery may require a factory reset from Android Recovery, which erases personal data, or reinstalling the manufacturer's firmware. DroidManager cannot guarantee recovery.\n\n"
            + "Advanced commands are scoped to the selected Android user. They do not root the phone or modify the protected system partition. Restore can work only when the original system package is still present and Android supports install-existing.\n\n"
            + "Enable only if you understand and accept these risks. Every system-package operation will still have its own warning and exact-target confirmation.";
        var answer = MessageBox.Show(this, warning, "Acknowledge Advanced Mode risks", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) AdvancedModeCheckBox.IsChecked = false;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
