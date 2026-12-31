using System.Windows;
using System.Windows.Controls;

namespace SubtitleCompare.App;

/// <summary>
/// Toolbar host that drops whole trailing hint segments when space is tight,
/// so the text never ends in the middle of a word.
/// </summary>
public sealed class ToolbarHint : Decorator
{
    private const string Separator = "  ·  ";
    private string? _fullText;

    public ToolbarHint()
    {
        ClipToBounds = true;
    }

    private void Fit(double availableWidth)
    {
        if (Child is not TextBlock text) return;
        _fullText ??= text.Text ?? string.Empty;
        text.ToolTip ??= _fullText;

        var segments = _fullText.Split(Separator);
        var chosen = string.Empty;
        for (var count = segments.Length; count > 0; count--)
        {
            var candidate = string.Join(Separator, segments, 0, count);
            if (double.IsPositiveInfinity(availableWidth) || MeasureText(text, candidate) <= availableWidth + 0.01)
            {
                chosen = candidate;
                break;
            }
        }

        if (text.Text != chosen)
            text.Text = chosen;
    }

    private static double MeasureText(TextBlock text, string value)
    {
        var probe = new TextBlock
        {
            Text = value,
            FontFamily = text.FontFamily,
            FontSize = text.FontSize,
            FontStyle = text.FontStyle,
            FontWeight = text.FontWeight,
            FontStretch = text.FontStretch,
            Language = text.Language,
            FlowDirection = text.FlowDirection,
            Padding = text.Padding
        };
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }

    protected override Size MeasureOverride(Size constraint)
    {
        Fit(constraint.Width);
        return base.MeasureOverride(constraint);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Fit(arrangeSize.Width);
        return base.ArrangeOverride(arrangeSize);
    }
}
