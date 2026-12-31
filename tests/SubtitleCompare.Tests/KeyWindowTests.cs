using System.Xml.Linq;
using SubtitleCompare.Core.Compare;
using SubtitleCompare.Core.Models;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class KeyWindowTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Key() =>
        XDocument.Load(Path.Combine(DiffHighlightColorTests.AppDir(), "KeyWindow.xaml"));

    // Visible text, joining the runs inside each TextBlock.
    private static string Visible(XElement e) =>
        e.Attribute("Text") is { } t
            ? t.Value
            : string.Concat(e.Nodes().Select(n => n is XElement child ? Visible(child) : n is XText text ? text.Value : ""));

    private static string KeyText() =>
        string.Join("\n", Key().Descendants().Where(e => e.Name.LocalName == "TextBlock").Select(Visible)
            .Select(s => System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim())
            .Where(s => s.Length > 0));

    [Fact]
    public void Key_and_readme_explain_the_same_display_and_shortcuts()
    {
        var key = KeyText();
        var readme = File.ReadAllText(Path.Combine(DiffHighlightColorTests.AppDir(), "..", "..", "README.md"))
            .Replace("**", "");
        foreach (var phrase in new[] {
            "Gold: worded differently. The word differs from at least one other track.",
            "Green: only in this track.",
            "Plain: same in every track.",
            "Gold stripe: this row has a difference somewhere.",
            "this track has nothing at that time.",
            "A track can show no cue even when the dialogue exists, because files often split or time lines differently. Rows line up by overlapping timestamps, not cue numbers.",
            "Scrollbar strip",
            "Getting around",
            "F7 / F8 or Previous / Next difference: move between differences.",
            "Ctrl+O opens a file." })
        {
            Assert.Contains(phrase, key);
            Assert.Contains(phrase, readme);
        }

        Assert.Contains("No cue: this track has nothing at that time.", key);
        Assert.Contains("No cue (hatched): this track has nothing at that time.", readme);
        Assert.Contains("Gold, green and gray ticks show where differences are. Click the strip to jump there.", key);
        Assert.Contains("gold, green and gray ticks show where differences are. Click the strip to jump there.", readme);

        foreach (var heading in new[] { "Example", "Word colors", "Row markers" })
            Assert.Contains(heading, key);
        Assert.DoesNotMatch(@"=""#[0-9A-Fa-f]{6,8}""", Key().ToString());
    }

    [Fact]
    public void Key_sample_matches_a_real_comparison()
    {
        var sample = Key().Descendants().Single(e => (string?)e.Attribute(X + "Name") == "KeySample");
        var cells = sample.Elements()
            .Where(e => e.Name.LocalName == "Border" && (string?)e.Attribute("Grid.Column") is "0" or "2")
            .ToList();
        XElement Cell(int row, int col) => cells.Single(e =>
            (string?)e.Attribute("Grid.Row") == row.ToString() && (string?)e.Attribute("Grid.Column") == col.ToString());
        string? Text(int row, int col)
        {
            var c = Cell(row, col);
            return (string?)c.Attribute("Background") == "{DynamicResource NoCueHatchBrush}" ? null : Visible(c);
        }

        Assert.Equal(8, cells.Count);
        Assert.Equal("Alexei?", Text(1, 0));
        Assert.Equal("[WOMAN] Alexei?", Text(1, 2));
        Assert.Equal("[WOMAN]", Cell(1, 2).Descendants().Single(e => (string?)e.Attribute("Background") == "{DynamicResource UniqueBg}").Attribute("Text")!.Value);
        Assert.Contains(Cell(2, 0).Descendants(), e => (string?)e.Attribute("Background") == "{DynamicResource ChangedBg}");
        Assert.Contains(Cell(2, 2).Descendants(), e => (string?)e.Attribute("Background") == "{DynamicResource ChangedBg}");
        Assert.Null(Text(3, 2));

        ParsedSubtitles Track(int col) => new()
        {
            Format = "srt",
            Cues = Enumerable.Range(1, 4)
                .Where(r => Text(r, col) is not null)
                .Select(r => new SubtitleCue
                {
                    Index = r,
                    Start = TimeSpan.FromSeconds(r * 3),
                    End = TimeSpan.FromSeconds(r * 3 + 2),
                    Text = Text(r, col)!,
                })
                .ToList(),
        };

        var model = CompareGridBuilder.Build([Track(0), Track(2), null]);
        Assert.Equal(4, model.Rows.Count);
        var expected = new[] { RulerMark.Unique, RulerMark.Changed, RulerMark.Gap, RulerMark.None };
        for (var i = 0; i < 4; i++)
        {
            var row = model.Rows[i];
            Assert.Equal(expected[i], DiffRuler.Classify(model.Active, row.Present, row.DiffByPane));
            for (var p = 0; p < 2; p++)
            {
                var cell = Cell(i + 1, p * 2);
                Assert.Equal(row.IsDiff ? "{DynamicResource DiffAccent}" : "{DynamicResource GutterBg}", (string?)cell.Attribute("BorderBrush"));
                var shown = cell.Descendants()
                    .Where(e => (string?)e.Attribute("Background") is "{DynamicResource ChangedBg}" or "{DynamicResource UniqueBg}")
                    .Select(e => (string?)e.Attribute("Text"))
                    .ToList();
                var actual = (row.DiffByPane[p] ?? [])
                    .Where(s => s.Kind is DiffKind.Changed or DiffKind.Unique)
                    .Select(s => s.Text.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();
                Assert.Equal(actual, shown.Select(s => s!.Trim()).ToList());
            }
        }
    }

    [Fact]
    public void Key_legend_uses_palette_colors_and_keeps_close_button()
    {
        var key = Key();
        var ticks = key.Descendants().Where(e => e.Name.LocalName == "Rectangle")
            .Select(e => (string?)e.Attribute("Fill")).Distinct().ToList();
        foreach (var fill in new[] { "ChangedBg", "UniqueBg", "RulerGap" })
            Assert.Contains("{DynamicResource " + fill + "}", ticks);

        var close = key.Descendants().Single(e => e.Name.LocalName == "Button");
        Assert.Equal("Close", (string?)close.Attribute("Content"));
        Assert.Equal("True", (string?)close.Attribute("IsDefault"));
        Assert.Equal("True", (string?)close.Attribute("IsCancel"));
        Assert.Equal("OnCloseClick", (string?)close.Attribute("Click"));
    }
}
