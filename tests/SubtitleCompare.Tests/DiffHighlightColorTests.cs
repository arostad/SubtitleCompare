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
        Assert.Equal("#00A63E", p["UniqueBg"]);

        foreach (var (fg, bg) in new[] {
            ("ChangedFg", "ChangedBg"),
            ("UniqueFg", "UniqueBg") })
        {
            var ratio = Contrast(p[fg], p[bg]);
            Assert.True(ratio >= 4.5, fg + " on " + bg + " = " + ratio);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_cue_placeholder_is_a_neutral_hatch_with_dim_gray_text(bool light)
    {
        var p = ThemePalette.For(light);
        foreach (var key in new[] { "NoCueBg", "NoCueHatch", "NoCueFg", "RulerBg", "RulerGap" })
        {
            Assert.True(IsGray(p[key]), key + " should be neutral gray, got " + p[key]);
            Assert.NotEqual("#C30425", p[key]);
        }

        // The hatch lines are visible against the base but stay faint.
        var hatch = Contrast(p["NoCueHatch"], p["NoCueBg"]);
        Assert.InRange(hatch, 1.1, 2.0);

        // Dim gray text: readable, but quieter than the normal subtitle text.
        var text = Contrast(p["NoCueFg"], p["NoCueBg"]);
        Assert.True(text >= 4.5, "NoCueFg on NoCueBg = " + text);
        Assert.True(text < Contrast(p["EqualFg"], p["RowBg"]), "no-cue text should be dimmer than subtitle text");

        Assert.False(p.ContainsKey("MissingBg"));
        Assert.False(p.ContainsKey("MissingAccent"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ruler_ticks_use_gold_green_and_a_visible_neutral_gray(bool light)
    {
        var p = ThemePalette.For(light);
        Assert.Equal("#EFB100", p["ChangedBg"]);
        Assert.Equal("#00A63E", p["UniqueBg"]);
        Assert.True(IsGray(p["RulerGap"]), p["RulerGap"]);
        var gap = Contrast(p["RulerGap"], p["RulerBg"]);
        Assert.True(gap >= 2.5, "RulerGap on RulerBg = " + gap);
    }

    [Fact]
    public void Panes_and_key_use_the_same_diff_backgrounds_and_foregrounds()
    {
        var dir = AppDir();
        var key = XDocument.Load(Path.Combine(dir, "KeyWindow.xaml"));
        foreach (var (fg, bg) in new[] {
            ("ChangedFg", "ChangedBg"),
            ("UniqueFg", "UniqueBg") })
        {
            var foreground = "{DynamicResource " + fg + "}";
            var background = "{DynamicResource " + bg + "}";
            var text = key.Descendants().Where(e => (string?)e.Attribute("Foreground") == foreground).ToList();
            Assert.Contains(text, e =>
                (string?)e.Attribute("Background") == background ||
                e.Ancestors().Any(a => (string?)a.Attribute("Background") == background));
        }
        Assert.Contains(key.Descendants(), e =>
            (string?)e.Attribute("Background") == "{DynamicResource NoCueHatchBrush}" &&
            e.Descendants().Any(t => (string?)t.Attribute("Foreground") == "{DynamicResource NoCueFg}"));

        var main = File.ReadAllText(Path.Combine(dir, "MainWindow.xaml.cs"));
        Assert.Contains("DiffKind.Unique => Theme.Get(\"UniqueFg\")", main);
        Assert.Contains("DiffKind.Changed => Theme.Get(\"ChangedFg\")", main);
        Assert.Contains("DiffKind.Unique => Theme.Get(\"UniqueBg\")", main);
        Assert.Contains("DiffKind.Changed => Theme.Get(\"ChangedBg\")", main);
        Assert.Contains("border.Background = Theme.Get(\"NoCueHatchBrush\")", main);
        Assert.Contains("Foreground = Theme.Get(\"NoCueFg\")", main);
        Assert.Contains("previous[p].Background = wasMissing ? Theme.Get(\"NoCueHatchBrush\") : prevBg;", main);
        Assert.DoesNotContain("MissingBg", main);
        Assert.DoesNotContain("MissingAccent", main);
        Assert.DoesNotContain("#C30425", main);
    }

    [Fact]
    public void Key_and_readme_describe_the_no_cue_placeholder_as_hatched_not_red()
    {
        var dir = AppDir();
        var key = File.ReadAllText(Path.Combine(dir, "KeyWindow.xaml"));
        Assert.Contains(" this track has nothing at that time.", key);
        Assert.DoesNotContain("red row", key);
        Assert.DoesNotContain("MissingBg", key);

        var readme = File.ReadAllText(Path.Combine(dir, "..", "..", "README.md"));
        Assert.Contains("a hatched “no cue” placeholder means this track has nothing at that time", readme);
        Assert.Contains("the hatched no-cue placeholder, the scrollbar strip and the shortcuts.", readme);
        Assert.DoesNotContain("red “no cue”", readme);
        Assert.DoesNotContain("red no-cue", readme);
    }

    internal static string AppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException();
    }

    private static bool IsGray(string hex)
    {
        var r = Convert.ToInt32(hex.Substring(1, 2), 16);
        var g = Convert.ToInt32(hex.Substring(3, 2), 16);
        var b = Convert.ToInt32(hex.Substring(5, 2), 16);
        return Math.Abs(r - g) <= 4 && Math.Abs(g - b) <= 4 && Math.Abs(r - b) <= 4;
    }

    internal static double Contrast(string a, string b)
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
