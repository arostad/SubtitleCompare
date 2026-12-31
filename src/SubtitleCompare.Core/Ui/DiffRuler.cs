using SubtitleCompare.Core.Models;

namespace SubtitleCompare.Core.Ui;

/// <summary>Kind of difference marked on the overview ruler beside the scrollbar.</summary>
public enum RulerMark
{
    None = 0,
    /// <summary>No-cue gap: neutral gray.</summary>
    Gap = 1,
    /// <summary>Wording only in one track: green.</summary>
    Unique = 2,
    /// <summary>Changed wording: gold.</summary>
    Changed = 3,
}

/// <summary>
/// Classifies aligned compare rows for the overview ruler and maps them to ruler pixels.
/// </summary>
public static class DiffRuler
{
    /// <summary>
    /// Picks the ruler mark for one aligned row.
    /// <para>
    /// Precedence when a row has several kinds of difference, highest first:
    /// changed wording (gold) &gt; wording only in one track (green) &gt; no-cue gap (gray) &gt; none.
    /// </para>
    /// <list type="bullet">
    /// <item>Changed: any pane's diff segments contain <see cref="DiffKind.Changed"/>.</item>
    /// <item>Unique: otherwise, any pane's diff segments contain <see cref="DiffKind.Unique"/>.</item>
    /// <item>Gap: otherwise, more than one pane is active and at least one active pane has no cue in the row.</item>
    /// <item>None: otherwise; the row gets no tick.</item>
    /// </list>
    /// </summary>
    public static RulerMark Classify(bool[] active, bool[] present, IReadOnlyList<DiffSegment>?[] diffByPane)
    {
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(present);
        ArgumentNullException.ThrowIfNull(diffByPane);

        var unique = false;
        foreach (var segs in diffByPane)
        {
            if (segs is null)
                continue;
            foreach (var seg in segs)
            {
                if (seg.Kind == DiffKind.Changed)
                    return RulerMark.Changed;
                if (seg.Kind == DiffKind.Unique)
                    unique = true;
            }
        }

        if (unique)
            return RulerMark.Unique;

        var activeCount = 0;
        var missing = false;
        for (var p = 0; p < active.Length; p++)
        {
            if (!active[p])
                continue;
            activeCount++;
            if (p < present.Length && !present[p])
                missing = true;
        }

        return activeCount > 1 && missing ? RulerMark.Gap : RulerMark.None;
    }

    /// <summary>
    /// Ruler y for a content offset. <paramref name="offset"/> is the row's position in the
    /// full content and <paramref name="extent"/> the full content height. Result is clamped
    /// to [0, rulerHeight].
    /// </summary>
    public static double TickY(double offset, double extent, double rulerHeight)
    {
        if (extent <= 0 || rulerHeight <= 0 || double.IsNaN(offset) || double.IsNaN(extent))
            return 0;
        var y = offset / extent * rulerHeight;
        if (y < 0) return 0;
        if (y > rulerHeight) return rulerHeight;
        return y;
    }

    /// <summary>
    /// Content offset for a click at <paramref name="y"/> on the ruler (inverse of <see cref="TickY"/>).
    /// </summary>
    public static double OffsetForY(double y, double extent, double rulerHeight)
    {
        if (extent <= 0 || rulerHeight <= 0)
            return 0;
        var f = y / rulerHeight;
        if (f < 0) f = 0;
        if (f > 1) f = 1;
        return f * extent;
    }

    /// <summary>
    /// Merges ticks that fall on the same ruler pixel, keeping the highest-precedence mark,
    /// so drawing cost is bounded by the ruler height rather than the row count.
    /// Returns one entry per occupied pixel: (pixel, mark), ordered by pixel.
    /// </summary>
    public static List<(int Pixel, RulerMark Mark)> MergeByPixel(IEnumerable<(double Y, RulerMark Mark)> ticks, double rulerHeight)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        var byPixel = new Dictionary<int, RulerMark>();
        var maxPixel = Math.Max(0, (int)Math.Ceiling(rulerHeight) - 1);
        foreach (var (y, mark) in ticks)
        {
            if (mark == RulerMark.None)
                continue;
            var px = (int)Math.Floor(y);
            if (px < 0) px = 0;
            if (px > maxPixel) px = maxPixel;
            if (!byPixel.TryGetValue(px, out var existing) || mark > existing)
                byPixel[px] = mark;
        }

        var result = new List<(int, RulerMark)>(byPixel.Count);
        foreach (var kv in byPixel)
            result.Add((kv.Key, kv.Value));
        result.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return result;
    }
}
