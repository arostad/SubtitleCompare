using SubtitleCompare.Core.Models;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.Tests;

public class DiffRulerTests
{
    private static readonly bool[] All = [true, true, true];
    private static readonly bool[] Two = [true, true, false];

    private static IReadOnlyList<DiffSegment> Segs(params DiffKind[] kinds) =>
        kinds.Select(k => new DiffSegment("x", k)).ToList();

    [Fact]
    public void Identical_row_gets_no_tick()
    {
        var mark = DiffRuler.Classify(All, [true, true, true], [Segs(DiffKind.Equal), Segs(DiffKind.Equal), Segs(DiffKind.Equal)]);
        Assert.Equal(RulerMark.None, mark);
    }

    [Fact]
    public void Changed_wording_is_gold()
    {
        var mark = DiffRuler.Classify(Two, [true, true, false], [Segs(DiffKind.Equal, DiffKind.Changed), Segs(DiffKind.Changed), null]);
        Assert.Equal(RulerMark.Changed, mark);
    }

    [Fact]
    public void Only_in_one_track_wording_is_green()
    {
        var mark = DiffRuler.Classify(Two, [true, true, false], [Segs(DiffKind.Equal, DiffKind.Unique), Segs(DiffKind.Equal), null]);
        Assert.Equal(RulerMark.Unique, mark);
    }

    [Fact]
    public void No_cue_gap_alone_is_gray()
    {
        Assert.Equal(RulerMark.Gap, DiffRuler.Classify(All, [true, true, false], [null, null, null]));
        Assert.Equal(RulerMark.Gap, DiffRuler.Classify(Two, [true, false, false], [null, null, null]));
    }

    [Fact]
    public void Changed_beats_unique_and_gap()
    {
        var mark = DiffRuler.Classify(All, [true, true, false],
            [Segs(DiffKind.Unique, DiffKind.Changed), Segs(DiffKind.Unique), null]);
        Assert.Equal(RulerMark.Changed, mark);
    }

    [Fact]
    public void Unique_beats_gap()
    {
        var mark = DiffRuler.Classify(All, [true, true, false],
            [Segs(DiffKind.Equal, DiffKind.Unique), Segs(DiffKind.Equal), null]);
        Assert.Equal(RulerMark.Unique, mark);
    }

    [Fact]
    public void Single_active_pane_never_marks_a_gap()
    {
        var mark = DiffRuler.Classify([true, false, false], [false, false, false], [null, null, null]);
        Assert.Equal(RulerMark.None, mark);
    }

    [Fact]
    public void Inactive_pane_missing_cue_is_not_a_gap()
    {
        // Pane C is not active, so its empty slot does not count.
        var mark = DiffRuler.Classify(Two, [true, true, false], [Segs(DiffKind.Equal), Segs(DiffKind.Equal), null]);
        Assert.Equal(RulerMark.None, mark);
    }

    [Theory]
    [InlineData(0, 1000, 500, 0)]
    [InlineData(500, 1000, 500, 250)]
    [InlineData(1000, 1000, 500, 500)]
    [InlineData(250, 1000, 800, 200)]
    [InlineData(-10, 1000, 500, 0)]
    [InlineData(2000, 1000, 500, 500)]
    [InlineData(10, 0, 500, 0)]
    public void Tick_y_is_proportional_and_clamped(double offset, double extent, double height, double expected)
    {
        Assert.Equal(expected, DiffRuler.TickY(offset, extent, height), 6);
    }

    [Fact]
    public void Click_offset_inverts_tick_y()
    {
        var y = DiffRuler.TickY(300, 1200, 600);
        Assert.Equal(300, DiffRuler.OffsetForY(y, 1200, 600), 6);
        Assert.Equal(0, DiffRuler.OffsetForY(-5, 1200, 600), 6);
        Assert.Equal(1200, DiffRuler.OffsetForY(900, 1200, 600), 6);
    }

    [Fact]
    public void Ticks_on_the_same_pixel_keep_the_highest_precedence_mark()
    {
        var merged = DiffRuler.MergeByPixel(
        [
            (10.2, RulerMark.Gap),
            (10.8, RulerMark.Changed),
            (10.5, RulerMark.Unique),
            (20.1, RulerMark.Unique),
            (20.9, RulerMark.Gap),
            (30.0, RulerMark.Gap),
            (40.0, RulerMark.None),
            (5000, RulerMark.Unique),
        ], 100);

        Assert.Equal([(10, RulerMark.Changed), (20, RulerMark.Unique), (30, RulerMark.Gap), (99, RulerMark.Unique)], merged);
    }

    [Fact]
    public void Merge_bounds_draw_count_by_ruler_height_for_thousands_of_rows()
    {
        var ticks = Enumerable.Range(0, 2600)
            .Where(i => i % 2 == 0)
            .Select(i => (DiffRuler.TickY(i + 0.5, 2600, 700), i % 6 == 0 ? RulerMark.Gap : RulerMark.Changed));
        var merged = DiffRuler.MergeByPixel(ticks, 700);
        Assert.True(merged.Count <= 700);
        Assert.True(merged.Count > 300);
    }
}
