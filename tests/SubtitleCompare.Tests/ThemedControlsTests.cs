using System.Xml.Linq;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

/// <summary>
/// Andy's 1.1.37 bugs: the About "Check for updates at launch" box rendered as the
/// default white Windows check box in Dark, and buttons showed the default dotted
/// focus rectangle after keyboard use.
/// </summary>
public class ThemedControlsTests
{
    private static readonly XNamespace P = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string AppDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "SubtitleCompare.App");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException();
    }

    private static XDocument AppXaml() => XDocument.Load(Path.Combine(AppDir(), "App.xaml"));

    private static XElement? ImplicitStyle(XDocument doc, string targetType) =>
        doc.Root!.Element(P + "Application.Resources")!.Elements(P + "Style")
            .FirstOrDefault(s => (string?)s.Attribute("TargetType") == targetType && s.Attribute(X + "Key") is null);

    private static string? Setter(XElement style, string property) =>
        style.Elements(P + "Setter").Where(s => (string?)s.Attribute("Property") == property)
            .Select(s => (string?)s.Attribute("Value")).FirstOrDefault();

    [Fact]
    public void CheckBox_has_an_app_wide_themed_template_with_palette_box_colors()
    {
        var style = ImplicitStyle(AppXaml(), "CheckBox");
        Assert.NotNull(style);
        Assert.Equal("True", Setter(style!, "OverridesDefaultStyle"));
        var template = style!.Descendants(P + "ControlTemplate").FirstOrDefault(t => (string?)t.Attribute("TargetType") == "CheckBox");
        Assert.NotNull(template);
        var box = template!.Descendants().FirstOrDefault(e => (string?)e.Attribute(X + "Name") == "CheckBoxBd");
        Assert.NotNull(box);
        Assert.Equal("{DynamicResource CheckBoxBg}", (string?)box!.Attribute("Background"));
        Assert.Equal("{DynamicResource CheckBoxBorder}", (string?)box.Attribute("BorderBrush"));
        var mark = template.Descendants().FirstOrDefault(e => (string?)e.Attribute(X + "Name") == "CheckMark");
        Assert.NotNull(mark);
        Assert.Equal("{DynamicResource CheckBoxMark}", (string?)mark!.Attribute("Stroke"));
        // Checked state shows the mark.
        Assert.Contains(template.Descendants(P + "Trigger"), t =>
            (string?)t.Attribute("Property") == "IsChecked" && (string?)t.Attribute("Value") == "True");
    }

    [Fact]
    public void About_update_checkbox_uses_the_app_wide_style()
    {
        var about = XDocument.Load(Path.Combine(AppDir(), "AboutWindow.xaml"));
        var box = about.Descendants(P + "CheckBox").Single(e => (string?)e.Attribute(X + "Name") == "CheckUpdatesAtLaunchCheckBox");
        // No local template or style that would bypass the app-wide themed style.
        Assert.Null(box.Attribute("Template"));
        Assert.Null(box.Attribute("Style"));
        Assert.Empty(box.Descendants(P + "CheckBox.Template"));
        Assert.Empty(box.Descendants(P + "CheckBox.Style"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CheckBox_palette_colors_follow_the_theme(bool light)
    {
        var p = ThemePalette.For(light);
        foreach (var key in new[] { "CheckBoxBg", "CheckBoxBorder", "CheckBoxMark", "FocusRing" })
            Assert.True(p.ContainsKey(key), "missing " + key);
        if (!light)
        {
            // Dark: dark box, light check.
            Assert.True(Lum(p["CheckBoxBg"]) < 0.2, p["CheckBoxBg"]);
            Assert.True(Lum(p["CheckBoxMark"]) > 0.6, p["CheckBoxMark"]);
        }
        else
        {
            Assert.True(Lum(p["CheckBoxBg"]) > 0.7, p["CheckBoxBg"]);
            Assert.True(Lum(p["CheckBoxMark"]) < 0.3, p["CheckBoxMark"]);
        }
        Assert.True(Contrast(p["CheckBoxMark"], p["CheckBoxBg"]) >= 3.0);
        Assert.True(Contrast(p["CheckBoxBorder"], p["AboutBg"]) >= 1.5);
        Assert.True(Contrast(p["FocusRing"], p["AppBg"]) >= 3.0, "FocusRing on AppBg");
    }

    [Theory]
    [InlineData("Button")]
    [InlineData("ComboBox")]
    [InlineData("ComboBoxItem")]
    [InlineData("CheckBox")]
    [InlineData("ScrollBar")]
    [InlineData("Hyperlink")]
    public void Focusable_controls_use_the_themed_focus_ring_not_the_dotted_default(string targetType)
    {
        var doc = AppXaml();
        var style = ImplicitStyle(doc, targetType);
        Assert.NotNull(style);
        Assert.Equal("{StaticResource ThemedFocusVisual}", Setter(style!, "FocusVisualStyle"));

        var focus = doc.Root!.Element(P + "Application.Resources")!.Elements(P + "Style")
            .SingleOrDefault(s => (string?)s.Attribute(X + "Key") == "ThemedFocusVisual");
        Assert.NotNull(focus);
        var ring = focus!.Descendants(P + "Rectangle").Single();
        Assert.Equal("{DynamicResource FocusRing}", (string?)ring.Attribute("Stroke"));
        Assert.Null(ring.Attribute("StrokeDashArray"));
        Assert.Equal("0", (string?)ring.Attribute("RadiusX"));
        Assert.Equal("0", (string?)ring.Attribute("RadiusY"));
    }

    [Fact]
    public void Every_window_control_type_that_can_take_focus_is_covered()
    {
        var dir = AppDir();
        var used = Directory.GetFiles(dir, "*.xaml")
            .SelectMany(f => XDocument.Load(f).Descendants())
            .Where(e => (string?)e.Attribute("Focusable") != "False")
            .Select(e => e.Name.LocalName)
            .Where(n => n is "Button" or "ComboBox" or "CheckBox" or "RadioButton" or "ScrollBar" or "Hyperlink" or "ToggleButton" or "TextBox" or "ListBox" or "Slider")
            .Distinct()
            .ToList();
        Assert.NotEmpty(used);
        var doc = AppXaml();
        foreach (var type in used)
        {
            var style = ImplicitStyle(doc, type);
            Assert.True(style is not null, type + " has no app-wide style");
            Assert.Equal("{StaticResource ThemedFocusVisual}", Setter(style!, "FocusVisualStyle"));
        }
    }

    [Fact]
    public void Focus_ring_shows_only_for_keyboard_focus_including_after_a_dialog_closes()
    {
        var dir = AppDir();
        var cues = File.ReadAllText(Path.Combine(dir, "FocusCues.cs"));
        // Mouse or touch input switches to pointer mode, which hides the ring.
        Assert.Contains("PreviewMouseDownEvent", cues);
        Assert.Contains("SetMode(false)", cues);
        // Keyboard navigation switches back to keyboard mode, which restores the themed ring.
        Assert.Contains("PreviewKeyDownEvent", cues);
        Assert.Contains("SetMode(true)", cues);
        Assert.Contains("c.ClearValue(Control.FocusVisualStyleProperty)", cues);
        Assert.Contains("c.FocusVisualStyle = Hidden", cues);
        // Focus returning to the owner button after a dialog closes re-applies the current mode.
        Assert.Contains("GotKeyboardFocusEvent", cues);
        Assert.Contains("Apply(e.NewFocus)", cues);
        Assert.Contains("Key.Tab", cues);

        var app = File.ReadAllText(Path.Combine(dir, "App.xaml.cs"));
        Assert.Contains("FocusCues.Install();", app);

        // Checklist (manual, Windows): click About with the mouse, close it; the About button
        // must show no focus ring. Then press Tab until About is focused; the thin solid ring shows.
        var checklist = File.ReadAllText(Path.Combine(dir, "FocusCues.cs"));
        Assert.Contains("dialog closes", checklist);
    }

    [Fact]
    public void Themed_focus_visual_is_declared_before_the_styles_that_reference_it()
    {
        // A StaticResource can only use a resource defined earlier in the dictionary;
        // a forward reference silently became UnsetValue and made keyboard focus throw.
        var app = File.ReadAllText(Path.Combine(AppDir(), "App.xaml"));
        var declared = app.IndexOf("x:Key=\"ThemedFocusVisual\"", StringComparison.Ordinal);
        var firstUse = app.IndexOf("{StaticResource ThemedFocusVisual}", StringComparison.Ordinal);
        Assert.True(declared >= 0 && firstUse > declared, $"declared={declared} firstUse={firstUse}");
    }

    private static double Lum(string hex)
    {
        double C(int i)
        {
            var v = Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        return .2126 * C(1) + .7152 * C(3) + .0722 * C(5);
    }

    private static double Contrast(string a, string b)
    {
        var x = Lum(a);
        var y = Lum(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }
}
