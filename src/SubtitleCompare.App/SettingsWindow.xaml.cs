using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SubtitleCompare.App.Diagnostics;
using SubtitleCompare.Core.Diagnostics;
using SubtitleCompare.Core.Ui;
using AppThemeMode = SubtitleCompare.Core.Ui.ThemeMode;

namespace SubtitleCompare.App;

public partial class SettingsWindow : Window
{
    private bool _initializing = true;

    public SettingsWindow()
    {
        InitializeComponent();
        ThemeComboBox.SelectedIndex = Theme.Mode switch
        {
            AppThemeMode.Light => 1,
            AppThemeMode.Auto => 2,
            _ => 0,
        };
        DebugPrivacyNote.Text = DebugReport.PrivacyNote;
        _initializing = false;
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => Theme.AttachCaption(this);

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing)
            return;
        var mode = ThemeComboBox.SelectedIndex switch
        {
            1 => AppThemeMode.Light,
            2 => AppThemeMode.Auto,
            _ => AppThemeMode.Dark,
        };
        Theme.SetMode(mode);
    }

    private void OnSaveDebugClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"SubtitleCompare-debug-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt",
            DefaultExt = ".txt",
            Filter = "Text files (*.txt)|*.txt",
        };
        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            File.WriteAllText(dlg.FileName, DebugReport.Build());
            SetStatus("Saved.");
        }
        catch (Exception ex)
        {
            SetStatus(Anon.Text(ex.Message));
        }
    }

    private void SetStatus(string? text)
    {
        DebugStatus.Text = text ?? string.Empty;
        DebugStatus.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
