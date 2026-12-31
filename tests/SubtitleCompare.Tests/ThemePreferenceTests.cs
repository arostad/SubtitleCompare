using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class ThemePreferenceTests
{
    [Fact]
    public void Missing_file_defaults_to_dark()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sc-theme-{Guid.NewGuid():N}", "theme.txt");
        Assert.Equal(ThemeMode.Dark, ThemePreference.LoadMode(path));
        Assert.False(ThemePreference.Resolve(ThemeMode.Dark, osIsLight: true));
        Assert.False(ThemePreference.Resolve(ThemeMode.Dark, osIsLight: false));
    }

    [Theory]
    [InlineData(ThemeMode.Dark)]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Auto)]
    public void Save_and_load_round_trip(ThemeMode mode)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sc-theme-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "theme.txt");
        try
        {
            ThemePreference.SaveMode(mode, path);
            Assert.Equal(mode, ThemePreference.LoadMode(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("light", ThemeMode.Light)]
    [InlineData("dark", ThemeMode.Dark)]
    [InlineData("auto", ThemeMode.Auto)]
    [InlineData("LIGHT\r\n", ThemeMode.Light)]
    [InlineData("garbage", ThemeMode.Dark)]
    public void Existing_theme_txt_is_preserved_on_upgrade(string contents, ThemeMode expected)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sc-theme-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "theme.txt");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, contents);
            Assert.Equal(expected, ThemePreference.LoadMode(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData(ThemeMode.Dark, true, false)]
    [InlineData(ThemeMode.Dark, false, false)]
    [InlineData(ThemeMode.Light, true, true)]
    [InlineData(ThemeMode.Light, false, true)]
    [InlineData(ThemeMode.Auto, true, true)]
    [InlineData(ThemeMode.Auto, false, false)]
    public void Resolve_follows_os_only_in_auto(ThemeMode mode, bool osIsLight, bool expectedLight)
    {
        Assert.Equal(expectedLight, ThemePreference.Resolve(mode, osIsLight));
    }

    [Fact]
    public void Cycle_order_is_dark_light_auto_dark()
    {
        Assert.Equal(ThemeMode.Light, ThemePreference.Cycle(ThemeMode.Dark));
        Assert.Equal(ThemeMode.Auto, ThemePreference.Cycle(ThemeMode.Light));
        Assert.Equal(ThemeMode.Dark, ThemePreference.Cycle(ThemeMode.Auto));
    }
}
