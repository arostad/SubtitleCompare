using System.Text.RegularExpressions;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class TitleBarAndAboutTests
{
    [Theory]
    [InlineData((byte)0x2B, (byte)0x2B, (byte)0x2B, 0x002B2B2Bu)]
    [InlineData((byte)0x60, (byte)0xCD, (byte)0xFF, 0x00FFCD60u)]
    [InlineData((byte)0x00, (byte)0x5F, (byte)0xB8, 0x00B85F00u)]
    [InlineData((byte)0xFF, (byte)0x00, (byte)0x00, 0x000000FFu)]
    public void ColorRef_is_0x00BBGGRR(byte r, byte g, byte b, uint expected)
    {
        Assert.Equal(expected, DwmCaption.ColorRef(r, g, b));
    }

    [Theory]
    [InlineData("#2B2B2B", 0x002B2B2Bu)]
    [InlineData("#E6E6E6", 0x00E6E6E6u)]
    [InlineData("#F4F5F7", 0x00F7F5F4u)]
    [InlineData("#FF1B1D21", 0x00211D1Bu)]
    public void ColorRef_parses_hex(string hex, uint expected)
    {
        Assert.Equal(expected, DwmCaption.ColorRef(hex));
    }

    [Fact]
    public void ColorRef_rejects_bad_hex()
    {
        Assert.Throws<FormatException>(() => DwmCaption.ColorRef("#12345"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Caption_colors_are_never_the_dwm_default(bool light)
    {
        // DWMWA_COLOR_DEFAULT lets "Show accent color on title bars" recolor the caption.
        const uint colorDefault = 0xFFFFFFFF;
        var palette = ThemePalette.For(light);
        foreach (var key in new[] { "AppBg", "AboutBg", DwmCaption.TextKey })
            Assert.NotEqual(colorDefault, DwmCaption.ColorRef(palette[key]));
        Assert.NotEqual(colorDefault, DwmCaption.Border(false, DwmCaption.ColorRef(palette["AppBg"])));
    }

    [Fact]
    public void Caption_text_matches_ipbind_dark_and_app_foreground_in_light()
    {
        Assert.Equal("#E6E6E6", DwmCaption.TextHex(light: false));
        Assert.Equal(ThemePalette.Light["EqualFg"], DwmCaption.TextHex(light: true));
    }

    [Fact]
    public void Border_uses_window_background_unless_maximized()
    {
        var back = DwmCaption.ColorRef("#2B2B2B");
        Assert.Equal(back, DwmCaption.Border(false, back));
        Assert.Equal(MaximizedFrame.BorderColorNone, DwmCaption.Border(true, back));
    }

    [Fact]
    public void Dwm_attribute_ids()
    {
        Assert.Equal(20, DwmCaption.UseImmersiveDarkMode);
        Assert.Equal(19, DwmCaption.UseImmersiveDarkModeLegacy);
        Assert.Equal(34, DwmCaption.BorderColor);
        Assert.Equal(35, DwmCaption.CaptionColor);
        Assert.Equal(36, DwmCaption.TextColor);
    }

    [Theory]
    [InlineData(false, "#2B2B2B", "#202020", "#1A1A1A", "#FFFFFF", "#C8C8C8", "#9A9A9A", "#60CDFF", "#60CDFF", "#101010", "#333333", "#FFFFFF", "#4A4A4A")]
    [InlineData(true, "#FFFFFF", "#F3F3F3", "#E5E5E5", "#1A1A1A", "#3B3B3B", "#6B6B6B", "#005FB8", "#005FB8", "#FFFFFF", "#FFFFFF", "#1A1A1A", "#D0D0D0")]
    public void About_palette_matches_ipbind(bool light, string bg, string footer, string rule, string fg, string tagline,
        string muted, string link, string accent, string accentFg, string secondary, string secondaryFg, string secondaryBorder)
    {
        var p = ThemePalette.For(light);
        Assert.Equal(bg, p["AboutBg"]);
        Assert.Equal(footer, p["AboutFooterBg"]);
        Assert.Equal(rule, p["AboutFooterRule"]);
        Assert.Equal(fg, p["AboutFg"]);
        Assert.Equal(tagline, p["AboutTaglineFg"]);
        Assert.Equal(muted, p["AboutMutedFg"]);
        Assert.Equal(link, p["LinkFg"]);
        Assert.Equal(accent, p["AccentBg"]);
        Assert.Equal(accentFg, p["AccentFg"]);
        Assert.Equal(secondary, p["SecondaryBg"]);
        Assert.Equal(secondaryFg, p["SecondaryFg"]);
        Assert.Equal(secondaryBorder, p["SecondaryBorder"]);
    }

    [Fact]
    public void About_credit_and_links()
    {
        Assert.Equal("App created by Andy Rostad", AboutInfo.CreditPrefix + AboutInfo.CreditName);
        Assert.Equal("https://github.com/arostad", AboutInfo.CreditUrl);
        Assert.Equal("Released under the MIT License", AboutInfo.LicensePrefix + AboutInfo.LicenseLinkText);
        Assert.Equal("https://github.com/arostad/SubtitleCompare/blob/main/LICENSE", AboutInfo.LicenseUrl);
        Assert.Equal("https://github.com/arostad/SubtitleCompare", AboutInfo.ProjectUrl);
        Assert.Equal("Version 1.2.3", AboutInfo.VersionLine("1.2.3"));
        Assert.Equal("Check for updates at launch (recommended)", AboutInfo.CheckUpdatesAtLaunchLabel);
        Assert.Contains("country and region", AboutInfo.UpdatePrivacyDisclaimer);
        Assert.DoesNotContain("country only", AboutInfo.UpdatePrivacyDisclaimer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("state or province", AboutInfo.UpdatePrivacyDisclaimer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Environment.NewLine, AboutInfo.Tagline);
    }

    [Fact]
    public void About_window_uses_normal_close_button_and_has_update_opt_out_and_disclaimer()
    {
        var xaml = File.ReadAllText(Path.Combine(FindAppDir(), "AboutWindow.xaml"));
        Assert.DoesNotContain("AccentButton", xaml);
        Assert.Contains("CheckUpdatesAtLaunchCheckBox", xaml);
        Assert.Contains("UpdatePrivacyDisclaimer", xaml);
    }

    [Fact]
    public void Every_window_resource_key_is_in_both_palettes()
    {
        var appDir = FindAppDir();
        var keys = Directory.GetFiles(appDir, "*.xaml")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\{DynamicResource\s+(\w+)\}").Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();
        Assert.Contains("AboutBg", keys);
        foreach (var key in keys)
        {
            Assert.True(ThemePalette.Light.ContainsKey(key), $"Light palette is missing {key}");
            Assert.True(ThemePalette.Dark.ContainsKey(key), $"Dark palette is missing {key}");
        }
    }

    [Fact]
    public void About_window_has_no_hardcoded_colors_or_system_accent()
    {
        var xaml = File.ReadAllText(Path.Combine(FindAppDir(), "AboutWindow.xaml"));
        Assert.DoesNotMatch(@"=""#[0-9A-Fa-f]{6,8}""", xaml);
        Assert.DoesNotContain("SystemColors", xaml);
        Assert.DoesNotContain("SystemParameters", xaml);
    }

    [Fact]
    public void Every_window_colors_its_title_bar()
    {
        foreach (var file in Directory.GetFiles(FindAppDir(), "*.xaml.cs"))
        {
            var text = File.ReadAllText(file);
            if (!text.Contains(": Window"))
                continue;
            Assert.Contains("Theme.AttachCaption(this)", text);
        }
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
}
