using System.Windows;
using DroidManager.Core;

namespace DroidManager.App;

public partial class SettingsWindow : Window
{
    public bool ShowPackageIdsInInstalledApps =>
        ShowPackageIdsCheckBox.IsChecked == true;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        ShowPackageIdsCheckBox.IsChecked = settings.ShowPackageIdsInInstalledApps;
        Loaded += (_, _) => ShowPackageIdsCheckBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
