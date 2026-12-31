using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.App;

/// <summary>
/// Overview ruler beside the compare scrollbar. Draws one thin tick per pixel row that
/// holds a difference, colored by kind (gold changed, green only-here, gray no-cue gap).
/// Clicking it jumps the scroll to that proportional spot.
/// </summary>
internal sealed class DiffOverviewRuler : FrameworkElement
{
    private RulerMark[] _marks = Array.Empty<RulerMark>();
    private double[] _offsets = Array.Empty<double>();
    private double _extent;
    private readonly ScrollViewer _scroll;
    private readonly Func<int, FrameworkElement?> _rowElement;

    public DiffOverviewRuler(ScrollViewer scroll, Func<int, FrameworkElement?> rowElement)
    {
        _scroll = scroll;
        _rowElement = rowElement;
        Width = 8;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        ToolTip = "Differences: gold = changed wording, green = only in one track, gray = no cue";
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Replace the per-row marks (one per aligned row) and redraw.</summary>
    public void SetMarks(RulerMark[] marks)
    {
        _marks = marks;
        _offsets = Array.Empty<double>();
        Visibility = HasAny(marks) ? Visibility.Visible : Visibility.Collapsed;
        InvalidateVisual();
    }

    private static bool HasAny(RulerMark[] marks)
    {
        foreach (var m in marks)
            if (m != RulerMark.None)
                return true;
        return false;
    }

    public void Refresh()
    {
        _offsets = Array.Empty<double>();
        InvalidateVisual();
    }

    private void EnsureOffsets()
    {
        // Recomputed on every render: at most a few thousand TranslatePoint calls,
        // and it always reflects the current layout, scroll extent and track selection.
        var content = _scroll.Content as FrameworkElement;
        var offsets = new double[_marks.Length];
        var extent = _scroll.ExtentHeight;
        var ok = content is not null && extent > 0;
        if (ok)
        {
            for (var i = 0; i < _marks.Length; i++)
            {
                var el = _rowElement(i);
                if (el is null || !el.IsVisible || el.ActualHeight <= 0)
                {
                    ok = false;
                    break;
                }
                try
                {
                    var top = el.TranslatePoint(new Point(0, 0), content!).Y;
                    offsets[i] = top + el.ActualHeight / 2;
                }
                catch (InvalidOperationException)
                {
                    ok = false;
                    break;
                }
            }
        }

        if (!ok)
        {
            extent = _marks.Length;
            for (var i = 0; i < _marks.Length; i++)
                offsets[i] = i + 0.5;
        }

        _offsets = offsets;
        _extent = extent;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var h = ActualHeight;
        var w = ActualWidth;
        dc.DrawRectangle(Theme.Get("RulerBg"), null, new Rect(0, 0, w, h));
        if (_marks.Length == 0 || h <= 0)
            return;

        EnsureOffsets();
        var ticks = new List<(double, RulerMark)>();
        for (var i = 0; i < _marks.Length; i++)
        {
            if (_marks[i] == RulerMark.None)
                continue;
            ticks.Add((DiffRuler.TickY(_offsets[i], _extent, h), _marks[i]));
        }

        foreach (var (px, mark) in DiffRuler.MergeByPixel(ticks, h))
        {
            var brush = mark switch
            {
                RulerMark.Changed => Theme.Get("ChangedBg"),
                RulerMark.Unique => Theme.Get("UniqueBg"),
                _ => Theme.Get("RulerGap"),
            };
            var top = Math.Min(px, Math.Max(0, h - 2));
            dc.DrawRectangle(brush, null, new Rect(1, top, Math.Max(1, w - 2), 2));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_marks.Length == 0 || ActualHeight <= 0)
            return;
        EnsureOffsets();
        var target = DiffRuler.OffsetForY(e.GetPosition(this).Y, _scroll.ExtentHeight, ActualHeight);
        _scroll.ScrollToVerticalOffset(Math.Max(0, target - _scroll.ViewportHeight / 2));
        e.Handled = true;
    }
}
