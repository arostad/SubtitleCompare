using System.Collections.Concurrent;
using SubtitleCompare.Core.Ocr;
using SubtitleCompare.Core.Pgs;

namespace SubtitleCompare.Tests;

public class OcrCueBuilderTests
{
    [Fact]
    public void WorkerCount_stays_serial_on_short_tracks()
    {
        Assert.Equal(1, OcrCueBuilder.WorkerCount(1, 8));
        Assert.Equal(1, OcrCueBuilder.WorkerCount(7, 8));
        Assert.Equal(1, OcrCueBuilder.WorkerCount(80, 1));
        Assert.Equal(1, OcrCueBuilder.WorkerCount(0, 8));
    }

    [Fact]
    public void WorkerCount_caps_at_four_once_there_are_enough_cues()
    {
        Assert.Equal(4, OcrCueBuilder.WorkerCount(8, 8));
        Assert.Equal(4, OcrCueBuilder.WorkerCount(800, 16));
        Assert.Equal(2, OcrCueBuilder.WorkerCount(800, 2));
    }

    [Fact]
    public void Parallel_build_keeps_order_and_matches_serial()
    {
        var presentations = FakeCues(24);
        string Recognize(BinaryImage _) =>
            throw new InvalidOperationException("empty images skip recognize");

        var serial = OcrCueBuilder.Build(presentations, Recognize, maxDegreeOfParallelism: 1);
        var parallel = OcrCueBuilder.Build(presentations, Recognize, maxDegreeOfParallelism: 4);

        Assert.Equal(24, serial.Cues.Count);
        Assert.Equal(serial.Cues.Select(c => (c.Index, c.Start, c.End, c.Text)),
            parallel.Cues.Select(c => (c.Index, c.Start, c.End, c.Text)));
    }

    [Fact]
    public void Parallel_build_runs_recognize_on_more_than_one_thread()
    {
        var presentations = OpaqueCues(16);
        var threads = new ConcurrentDictionary<int, byte>();
        string Recognize(BinaryImage _)
        {
            threads.TryAdd(Environment.CurrentManagedThreadId, 0);
            Thread.Sleep(20);
            return "  hello   there ";
        }

        var parsed = OcrCueBuilder.Build(presentations, Recognize, maxDegreeOfParallelism: 4);
        Assert.Equal(16, parsed.Cues.Count);
        Assert.All(parsed.Cues, c => Assert.Equal("hello there", c.Text));
        Assert.Equal(Enumerable.Range(1, 16), parsed.Cues.Select(c => c.Index));
        Assert.True(threads.Count >= 2, $"expected parallel workers, saw {threads.Count} thread(s)");
    }

    [Fact]
    public void Parallel_ocr_overlaps_cues_and_preserves_order_on_enough_cues()
    {
        const int count = 24;
        var presentations = new PgsPresentation[count];
        for (var i = 0; i < count; i++)
        {
            // Each cue has a different image width so the fake engine can tell which cue it got.
            var width = i + 1;
            var rgba = new byte[width * 4];
            Array.Fill(rgba, (byte)255);
            presentations[i] = new PgsPresentation
            {
                Start = TimeSpan.FromSeconds(i),
                End = TimeSpan.FromSeconds(i + 1),
                Bitmap = new SubtitleBitmap(width, 1, rgba),
            };
        }

        var serialEngine = new ConcurrencyEngine(forceOverlap: false);
        var serial = OcrCueBuilder.Build(presentations, serialEngine.Recognize, maxDegreeOfParallelism: 1);

        var parallelEngine = new ConcurrencyEngine(forceOverlap: true);
        var parallel = OcrCueBuilder.Build(presentations, parallelEngine.Recognize, maxDegreeOfParallelism: 4);

        Assert.Equal(1, serialEngine.MaxConcurrent);
        Assert.False(parallelEngine.TimedOut, "OCR calls did not overlap: a call waited for another concurrent call and it never arrived.");
        Assert.InRange(parallelEngine.MaxConcurrent, 2, OcrCueBuilder.MaxWorkers);
        Assert.True(parallelEngine.CompletedAnotherCueBeforeFirst,
            "expected another cue to finish before the first cue returned");
        Assert.Equal(count, serialEngine.Calls);
        Assert.Equal(count, parallelEngine.Calls);

        var expected = presentations.Select((p, i) => (i + 1, p.Start, p.End, $"cue {i + 1}"));
        Assert.Equal(expected, serial.Cues.Select(c => (c.Index, c.Start, c.End, c.Text)));
        Assert.Equal(expected, parallel.Cues.Select(c => (c.Index, c.Start, c.End, c.Text)));
    }

    private sealed class ConcurrencyEngine
    {
        private readonly bool _forceOverlap;
        private readonly object _gate = new();
        private readonly ManualResetEventSlim _overlapped = new(false);
        private readonly ManualResetEventSlim _otherCompleted = new(false);
        private int _active;

        public int MaxConcurrent { get; private set; }
        public int Calls { get; private set; }
        public bool TimedOut { get; private set; }
        public bool CompletedAnotherCueBeforeFirst { get; private set; }

        public ConcurrencyEngine(bool forceOverlap) => _forceOverlap = forceOverlap;

        public string Recognize(BinaryImage image)
        {
            var index = image.Width / OcrImagePreprocessor.DefaultScale - 1;
            lock (_gate)
            {
                Calls++;
                _active++;
                MaxConcurrent = Math.Max(MaxConcurrent, _active);
                if (_active >= 2)
                    _overlapped.Set();
            }

            try
            {
                if (_forceOverlap)
                {
                    // The timeout only stops a regression to serial OCR from hanging the test run.
                    if (!WaitOrFail(_overlapped))
                        return $"cue {index + 1}";
                    if (index == 0)
                    {
                        // Finish the first cue after another cue, so output order can't come from completion order.
                        if (WaitOrFail(_otherCompleted))
                            CompletedAnotherCueBeforeFirst = true;
                    }
                    else
                    {
                        _otherCompleted.Set();
                    }
                }
                return $"cue {index + 1}";
            }
            finally
            {
                lock (_gate)
                    _active--;
            }
        }

        private bool WaitOrFail(ManualResetEventSlim signal)
        {
            lock (_gate)
            {
                if (TimedOut)
                    return false;
            }
            if (signal.Wait(TimeSpan.FromSeconds(30)))
            {
                lock (_gate)
                    return !TimedOut;
            }
            lock (_gate)
                TimedOut = true;
            _overlapped.Set();
            _otherCompleted.Set();
            return false;
        }
    }

    [Fact]
    public void Progress_reaches_the_last_cue()
    {
        var last = default(OcrProgress);
        var sink = new InlineProgress<OcrProgress>(p => last = p);
        OcrCueBuilder.Build(OpaqueCues(5), _ => "x", sink, maxDegreeOfParallelism: 2);
        Assert.Equal(5, last.Current);
        Assert.Equal(5, last.Total);
        Assert.Equal("OCR 5 / 5", last.Message);
    }

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _onNext;
        public InlineProgress(Action<T> onNext) => _onNext = onNext;
        public void Report(T value) => _onNext(value);
    }

    private static PgsPresentation[] FakeCues(int count)
    {
        var list = new PgsPresentation[count];
        for (var i = 0; i < count; i++)
        {
            list[i] = new PgsPresentation
            {
                Start = TimeSpan.FromSeconds(i),
                End = TimeSpan.FromSeconds(i + 1),
                Bitmap = new SubtitleBitmap(0, 0, []),
            };
        }

        return list;
    }

    private static PgsPresentation[] OpaqueCues(int count)
    {
        var list = new PgsPresentation[count];
        for (var i = 0; i < count; i++)
        {
            var rgba = new byte[4];
            rgba[0] = rgba[1] = rgba[2] = rgba[3] = 255;
            list[i] = new PgsPresentation
            {
                Start = TimeSpan.FromSeconds(i),
                End = TimeSpan.FromSeconds(i + 1),
                Bitmap = new SubtitleBitmap(1, 1, rgba),
            };
        }

        return list;
    }
}
