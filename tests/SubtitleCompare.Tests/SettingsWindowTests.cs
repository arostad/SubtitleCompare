using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class SettingsWindowTests
{
    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(FindAppDir(), name)).Replace("\r\n", "\n");

    [Fact]
    public void Main_window_replaces_theme_button_with_settings_button()
    {
        var xaml = AppFile("MainWindow.xaml");
        Assert.DoesNotContain("ThemeToggleButton", xaml);
        Assert.DoesNotContain("Theme:", xaml);
        Assert.Contains("x:Name=\"SettingsButton\"", xaml);
        Assert.Contains("Content=\"Settings\"", xaml);

        var settings = xaml.IndexOf("SettingsButton", StringComparison.Ordinal);
        var about = xaml.IndexOf("AboutButton", StringComparison.Ordinal);
        Assert.True(settings >= 0 && about >= 0 && settings < about);
        var line = xaml[settings..xaml.IndexOf('>', settings)];
        Assert.Contains("DockPanel.Dock=\"Right\"", line);
        Assert.DoesNotContain("Accent", line);

        var code = AppFile("MainWindow.xaml.cs");
        Assert.DoesNotContain("ThemeToggleButton", code);
        Assert.DoesNotContain("OnThemeToggleClick", code);
        Assert.Contains("SettingsWindow", code);
    }

    [Fact]
    public void Settings_window_matches_about_chrome_and_holds_theme_and_debug_export()
    {
        var xaml = AppFile("SettingsWindow.xaml");
        Assert.Contains("Title=\"Settings\"", xaml);
        Assert.Contains("FontFamily=\"Segoe UI Variable Text, Segoe UI\"", xaml);
        Assert.Contains("SizeToContent=\"Height\"", xaml);
        Assert.Contains("WindowStartupLocation=\"CenterOwner\"", xaml);
        Assert.Contains("Background=\"{DynamicResource AboutBg}\"", xaml);
        Assert.DoesNotMatch(@"=""#[0-9A-Fa-f]{6,8}""", xaml);
        Assert.DoesNotContain("SystemColors", xaml);
        Assert.DoesNotContain("AccentButton", xaml);

        Assert.Contains("x:Name=\"ThemeComboBox\"", xaml);
        Assert.Contains("Content=\"Dark\"", xaml);
        Assert.Contains("Content=\"Light\"", xaml);
        Assert.Contains("Content=\"Auto\"", xaml);
        Assert.Contains("Save debug data…", xaml);
        Assert.Contains("x:Name=\"DebugPrivacyNote\"", xaml);
        Assert.Contains("x:Name=\"CloseButton\"", xaml);
        Assert.Contains("Style=\"{StaticResource SecondaryButton}\"", xaml);
        Assert.Contains("IsCancel=\"True\"", xaml);

        var theme = xaml.IndexOf("ThemeComboBox", StringComparison.Ordinal);
        var debug = xaml.IndexOf("Save debug data…", StringComparison.Ordinal);
        var footer = xaml.IndexOf("DockPanel.Dock=\"Bottom\"", StringComparison.Ordinal);
        var close = xaml.IndexOf("CloseButton", StringComparison.Ordinal);
        Assert.True(theme >= 0 && debug > theme);
        Assert.True(footer >= 0 && close > footer);
        Assert.Contains("DockPanel.Dock=\"Bottom\"", xaml);

        var code = AppFile("SettingsWindow.xaml.cs");
        Assert.Contains("Theme.AttachCaption(this)", code);
        Assert.Contains("Theme.SetMode", code);
        Assert.Contains("SubtitleCompare-debug-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt", code);
        Assert.Contains("DebugReport.PrivacyNote", code);
    }

    [Fact]
    public void About_keeps_update_controls_and_no_longer_has_debug_export()
    {
        var xaml = AppFile("AboutWindow.xaml");
        Assert.DoesNotContain("Save debug data", xaml);
        Assert.DoesNotContain("SaveDebugLink", xaml);
        Assert.DoesNotContain("DebugPrivacyNote", xaml);
        Assert.Contains("CheckUpdatesAtLaunchCheckBox", xaml);
        Assert.Contains("UpdatePrivacyDisclaimer", xaml);
        Assert.Contains("CheckUpdatesButton", xaml);
        Assert.Contains("Content=\"Close\"", xaml);

        var code = AppFile("AboutWindow.xaml.cs");
        Assert.DoesNotContain("OnSaveDebugClick", code);
    }

    [Fact]
    public void Fresh_install_without_theme_file_is_dark_and_settings_selects_saved_mode()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sc-theme-{Guid.NewGuid():N}", "theme.txt");
        Assert.False(File.Exists(path));
        Assert.Equal(ThemeMode.Dark, ThemePreference.LoadMode(path));

        var code = AppFile("SettingsWindow.xaml.cs");
        Assert.Contains("Theme.Mode", code);
        Assert.Contains("ThemeComboBox.SelectedIndex", code);
        Assert.Contains("Content=\"Dark\"", AppFile("SettingsWindow.xaml"));
        var darkItem = AppFile("SettingsWindow.xaml").IndexOf("Content=\"Dark\"", StringComparison.Ordinal);
        var lightItem = AppFile("SettingsWindow.xaml").IndexOf("Content=\"Light\"", StringComparison.Ordinal);
        Assert.True(darkItem >= 0 && lightItem > darkItem);
        Assert.Contains("_ => 0,", code);
    }

    private static string FindAppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate))
                return candidate;
        }
        throw new DirectoryNotFoundException("src/SubtitleCompare.App not found above the test output.");
    }

    [Fact]
    public void Settings_bottom_button_says_Done_and_still_closes_on_Enter_and_Esc()
    {
        var settings = AppFile("SettingsWindow.xaml");
        Assert.Contains("Content=\"Done\"", settings);
        Assert.DoesNotContain("Content=\"Close\"", settings);
        Assert.Contains("IsDefault=\"True\"", settings);
        Assert.Contains("IsCancel=\"True\"", settings);

        // About and Key keep their Close buttons.
        Assert.Contains("Content=\"Close\"", AppFile("AboutWindow.xaml"));
        Assert.Contains("Content=\"Close\"", AppFile("KeyWindow.xaml"));
    }
}
