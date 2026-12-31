using SubtitleCompare.Core.Parsing;
using SubtitleCompare.Core.Pgs;

namespace SubtitleCompare.Tests;

public class FileSizeCapTests
{
    [Fact]
    public void SubtitleParser_rejects_file_over_cap_before_reading()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"sc-big-{Guid.NewGuid():N}.srt");
        try
        {
            File.WriteAllBytes(tmp, new byte[2048]);
            var ex = Assert.Throws<InvalidOperationException>(
                () => SubtitleParser.EnsureWithinSizeLimit(tmp, maxBytes: 1024));
            Assert.Contains("too large", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void PgsParser_rejects_file_over_cap_before_reading()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"sc-big-{Guid.NewGuid():N}.sup");
        try
        {
            File.WriteAllBytes(tmp, new byte[2048]);
            var ex = Assert.Throws<InvalidOperationException>(
                () => PgsParser.EnsureWithinSizeLimit(tmp, maxBytes: 1024));
            Assert.Contains("too large", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
