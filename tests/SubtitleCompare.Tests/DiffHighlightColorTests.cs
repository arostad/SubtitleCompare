using System.Xml.Linq;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class DiffHighlightColorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Both_themes_use_the_approved_solid_diff_colors(bool light)
    {
        var p = ThemePalette.For(light);
        Assert.Equal("#EFB100", p["ChangedBg"]);
        Assert.Equal("#EFB100", p["DiffAccent"]);
        Assert.Equal("#C30425", p["MissingBg"]);
        Assert.Equal("#C30425", p["MissingAccent"]);
        Assert.Equal("#00A63E", p["UniqueBg"]);

        foreach (var (fg, bg) in new[] {
            ("ChangedFg", "ChangedBg"),
            ("UniqueFg", "UniqueBg"),
            ("MissingFg", "MissingBg"),
            ("MissingFg", "MissingAccent") })
        {
            var ratio = Contrast(p[fg], p[bg]);
            Assert.True(ratio >= 4.5, fg + " on " + bg + " = " + ratio);
        }
    }

    [Fact]
    public void Panes_and_key_use_the_same_diff_backgrounds_and_foregrounds()
    {
        var dir = AppDir();
        var key = XDocument.Load(Path.Combine(dir, "KeyWindow.xaml"));
        foreach (var (fg, bg) in new[] {
            ("ChangedFg", "ChangedBg"),
            ("UniqueFg", "UniqueBg"),
            ("MissingFg", "MissingBg") })
        {
            var foreground = "{DynamicResource " + fg + "}";
            var background = "{DynamicResource " + bg + "}";
            var text = key.Descendants().Where(e => (string?)e.Attribute("Foreground") == foreground).ToList();
            Assert.Contains(text, e =>
                (string?)e.Attribute("Background") == background ||
                e.Ancestors().Any(a => (string?)a.Attribute("Background") == background));
        }
        Assert.Contains(key.Descendants(), e => (string?)e.Attribute("Background") == "{DynamicResource MissingAccent}");

        var main = File.ReadAllText(Path.Combine(dir, "MainWindow.xaml.cs"));
        Assert.Contains("DiffKind.Unique => Theme.Get(\"UniqueFg\")", main);
        Assert.Contains("DiffKind.Changed => Theme.Get(\"ChangedFg\")", main);
        Assert.Contains("DiffKind.Unique => Theme.Get(\"UniqueBg\")", main);
        Assert.Contains("DiffKind.Changed => Theme.Get(\"ChangedBg\")", main);
        Assert.Contains("Theme.Get(\"MissingBg\")", main);
        Assert.Contains("Theme.Get(\"MissingAccent\")", main);
        Assert.Contains("Theme.Get(\"MissingFg\")", main);
        Assert.Contains("cell.Background = Theme.Get(IsMissingCell(index, p) ? \"MissingBg\" : \"SelectedBg\")", main);
    }

    private static string AppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException();
    }

    private static double Contrast(string a, string b)
    {
        static double Lum(string hex)
        {
            double C(int i)
            {
                var v = Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return .2126 * C(1) + .7152 * C(3) + .0722 * C(5);
        }
        var x = Lum(a);
        var y = Lum(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }
}
