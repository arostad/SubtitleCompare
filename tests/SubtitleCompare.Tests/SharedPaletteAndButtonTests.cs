using System.Text.RegularExpressions;
using System.Xml.Linq;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class SharedPaletteAndButtonTests
{
    private static string AppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate))
                return candidate;
        }
        throw new DirectoryNotFoundException("src/SubtitleCompare.App not found above the test output.");
    }

    private static string App(string name) => File.ReadAllText(Path.Combine(AppDir(), name));

    private static string Resource(XAttribute? attribute)
    {
        Assert.NotNull(attribute);
        var m = Regex.Match(attribute!.Value, @"^\{DynamicResource (\w+)\}$");
        Assert.True(m.Success, "Not a palette resource: " + attribute.Value);
        return m.Groups[1].Value;
    }

    [Theory]
    [InlineData(false, "#2B2B2B")]
    [InlineData(true, "#FFFFFF")]
    public void Main_window_surfaces_equal_dialog_palette(bool light, string expected)
    {
        var p = ThemePalette.For(light);
        var main = XDocument.Parse(App("MainWindow.xaml"));
        var dialog = XDocument.Parse(App("SettingsWindow.xaml"));
        var about = XDocument.Parse(App("AboutWindow.xaml"));

        Assert.Equal(expected, p[Resource(dialog.Root!.Attribute("Background"))]);
        Assert.Equal(expected, p[Resource(about.Root!.Attribute("Background"))]);
        Assert.Equal(p["AboutBg"], p[Resource(main.Root!.Attribute("Background"))]);

        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var toolbar = main.Descendants().Single(e => e.Name.LocalName == "Border" &&
            e.Descendants().Any(d => (string?)d.Attribute(x + "Name") == "SettingsButton"));
        var empty = main.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "EmptyState");
        var pane = main.Descendants().Single(e => e.Name.LocalName == "Border" &&
            e.Elements().Any(g => g.Elements().Any(s => (string?)s.Attribute(x + "Name") == "CompareScroll")));
        var status = XDocument.Parse(App("App.xaml")).Descendants()
            .Single(e => e.Name.LocalName == "Style" && (string?)e.Attribute("TargetType") == "StatusBar")
            .Elements().Single(e => (string?)e.Attribute("Property") == "Background");

        foreach (var key in new[] {
            Resource(toolbar.Attribute("Background")),
            Resource(empty.Attribute("Background")),
            Resource(pane.Attribute("Background")),
            Resource(status.Attribute("Value")),
            "RowBg", "AltRowBg", "OverlayBg" })
            Assert.Equal(p["AboutBg"], p[key]);

        foreach (var key in new[] {
            Resource(toolbar.Attribute("BorderBrush")),
            Resource(empty.Attribute("BorderBrush")),
            Resource(pane.Attribute("BorderBrush")),
            "EmptyDash" })
            Assert.Equal(p["SecondaryBorder"], p[key]);

        foreach (var key in new[] {
            "AppBg", "PanelBg", "ChromeBg", "StatusBg", "BorderBrush", "MutedFg", "EqualFg",
            "TimestampFg", "RowBg", "AltRowBg", "GutterBg", "EmptyBg", "EmptyFg", "EmptyDash",
            "OverlayBg", "ButtonBg", "ButtonBorder", "ButtonFg", "ButtonHover",
            "ComboBg", "ComboFg", "ComboHover", "ScrollTrack", "ScrollThumb", "ScrollThumbHover" })
        {
            var hex = p[key];
            Assert.True(hex[1..3] == hex[3..5] && hex[3..5] == hex[5..7], key + " is not neutral: " + hex);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Caption_and_restored_border_equal_main_window_background(bool light)
    {
        var p = ThemePalette.For(light);
        var back = DwmCaption.ColorRef(p["AppBg"]);
        Assert.Equal(back, DwmCaption.ColorRef(p["AboutBg"]));
        Assert.Equal(back, DwmCaption.Border(false, DwmCaption.ColorRef(p["AboutBg"])));
        Assert.Equal(MaximizedFrame.BorderColorNone, DwmCaption.Border(true, back));

        var theme = App("Theme.cs");
        Assert.Contains("Set(hwnd, DwmCaption.CaptionColor, back);", theme);
        Assert.Contains("Set(hwnd, DwmCaption.BorderColor, DwmCaption.Border(isMaximized, back));", theme);
        Assert.Contains("DwmCaption.ColorRef(brush.Color.R, brush.Color.G, brush.Color.B)", theme);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Main_window_text_remains_readable(bool light)
    {
        var p = ThemePalette.For(light);
        foreach (var fg in new[] { "EqualFg", "EmptyFg", "MutedFg", "TimestampFg", "ErrorFg", "CaptionFg" })
        foreach (var bg in new[] { "AppBg", "ChromeBg", "StatusBg", "PanelBg", "EmptyBg", "RowBg", "AltRowBg" })
            Assert.True(Contrast(p[fg], p[bg]) >= 4.5, fg + " on " + bg + ": " + Contrast(p[fg], p[bg]));
        foreach (var bg in new[] { "ButtonBg", "ButtonHover", "SecondaryPressedBg" })
            Assert.True(Contrast(p["ButtonFg"], p[bg]) >= 4.5);
    }

    [Fact]
    public void App_resources_and_system_overrides_use_the_single_palette()
    {
        Assert.DoesNotMatch("#[0-9A-Fa-f]{6}", App("App.xaml"));
        Assert.DoesNotMatch("#[0-9A-Fa-f]{6}", App("Theme.cs"));
        Assert.DoesNotMatch("#[0-9A-Fa-f]{6}", App("MainWindow.xaml"));
    }

    [Fact]
    public void Every_window_uses_the_shared_square_button_style()
    {
        var app = XDocument.Parse(App("App.xaml"));
        var styles = app.Descendants().Where(e => e.Name.LocalName == "Style" &&
            (string?)e.Attribute("TargetType") == "Button").ToList();
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var shared = Assert.Single(styles, e => e.Attribute(x + "Key") is null);
        var secondary = Assert.Single(styles, e => (string?)e.Attribute(x + "Key") == "SecondaryButton");
        Assert.Equal(2, styles.Count);
        Assert.Equal("{StaticResource {x:Type Button}}", (string?)secondary.Attribute("BasedOn"));

        var borders = app.Descendants()
            .Where(e => e.Name.LocalName == "ControlTemplate" && (string?)e.Attribute("TargetType") == "Button")
            .SelectMany(e => e.Descendants())
            .Where(e => e.Name.LocalName == "Border").ToList();
        Assert.NotEmpty(borders);
        Assert.All(borders, b => Assert.Equal("0", (string?)b.Attribute("CornerRadius")));

        foreach (var file in Directory.GetFiles(AppDir(), "*.xaml").Where(f => Path.GetFileName(f) != "App.xaml"))
        {
            var doc = XDocument.Load(file);
            Assert.DoesNotContain(doc.Descendants(), e =>
                (e.Name.LocalName == "Style" || e.Name.LocalName == "ControlTemplate") &&
                (string?)e.Attribute("TargetType") == "Button");
            foreach (var button in doc.Descendants().Where(e => e.Name.LocalName == "Button"))
            {
                var style = (string?)button.Attribute("Style");
                Assert.True(style is null || style == "{StaticResource SecondaryButton}" ||
                    style == "{StaticResource {x:Type Button}}", Path.GetFileName(file) + ": " + style);
                Assert.DoesNotContain(button.Elements(), e =>
                    e.Name.LocalName is "Button.Style" or "Button.Template");
            }
        }

        foreach (var name in new[] { "AboutWindow.xaml", "SettingsWindow.xaml" })
        {
            var doc = XDocument.Parse(App(name));
            foreach (var button in doc.Descendants().Where(e => e.Name.LocalName == "Button"))
                Assert.Equal("{StaticResource SecondaryButton}", (string?)button.Attribute("Style"));
            Assert.Contains(doc.Descendants(), e => e.Name.LocalName == "Button");
        }
    }

    [Fact]
    public void Theme_dropdown_has_an_accessible_name()
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var combo = XDocument.Parse(App("SettingsWindow.xaml")).Descendants()
            .Single(e => (string?)e.Attribute(x + "Name") == "ThemeComboBox");
        Assert.Equal("Theme", (string?)combo.Attribute("AutomationProperties.Name"));
    }

    private static double Contrast(string a, string b)
    {
        var x = Luminance(a);
        var y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int offset)
        {
            var c = Convert.ToInt32(hex.Substring(offset, 2), 16) / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }
}
