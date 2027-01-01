using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using SubtitleCompare.App;

namespace SubtitleCompare.Tests;

public class ToolbarHintTests
{
    private const string Separator = "  ·  ";
    private const string Full = "Drop an MKV to compare subtitle tracks  ·  Ctrl+O open  ·  F7 / F8 jump differences";

    [Fact]
    public void Main_toolbar_uses_responsive_hint_with_the_full_text()
    {
        var doc = XDocument.Load(Path.Combine(CheckBoxCenteringTests.AppDir(), "MainWindow.xaml"));
        XNamespace local = "clr-namespace:SubtitleCompare.App";
        var hint = Assert.Single(doc.Descendants(local + "ToolbarHint"));
        XNamespace p = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        Assert.Equal(Full, (string?)hint.Element(p + "TextBlock")?.Attribute("Text"));
    }

    [Fact]
    public void Narrow_toolbar_shows_only_whole_segments_and_restores_them_when_widened()
    {
        CheckBoxCenteringTests.RunSta(() =>
        {
            var hint = new TextBlock { Text = Full };
            var host = new ToolbarHint
            {
                Child = hint,
                Margin = new Thickness(16, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var key = new Button { Content = "Key", Width = 60 };
            var toolbar = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(key, Dock.Right);
            toolbar.Children.Add(key);
            toolbar.Children.Add(host);

            string? previous = null;
            var seen = new HashSet<string>();
            // Shrink and then widen again to verify that hidden segments return.
            var widths = Enumerable.Range(0, 36).Select(i => 700 - i * 20).ToList();
            widths.AddRange(widths.AsEnumerable().Reverse().ToList());
            foreach (var width in widths)
            {
                toolbar.Measure(new Size(width, 50));
                toolbar.Arrange(new Rect(0, 0, width, 50));
                toolbar.UpdateLayout();

                var text = hint.Text;
                var allowed = Enumerable.Range(0, 4)
                    .Select(n => string.Join(Separator, Full.Split(Separator).Take(n)));
                Assert.Contains(text, allowed);

                var probe = new TextBlock
                {
                    Text = text,
                    FontFamily = hint.FontFamily,
                    FontSize = hint.FontSize,
                    FontWeight = hint.FontWeight,
                    FontStyle = hint.FontStyle,
                    FontStretch = hint.FontStretch
                };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var right = hint.TranslatePoint(new Point(probe.DesiredSize.Width, 0), toolbar).X;
                var keyLeft = key.TranslatePoint(new Point(0, 0), toolbar).X;
                if (text.Length > 0)
                    Assert.True(right <= keyLeft - host.Margin.Right + 0.5,
                        $"width={width}: '{text}' ends at {right}, Key starts at {keyLeft}");

                if (width == 700) Assert.Equal(Full, text);
                if (width == 0) Assert.Equal(string.Empty, text);
                seen.Add(text);
                previous = text;
            }
            Assert.Equal(Full, previous);
            Assert.True(seen.Count >= 3, "The hint should drop segments gradually.");
        });
    }
}
