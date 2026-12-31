using System.Security.Cryptography;
using SubtitleCompare.Core.Ocr;

namespace SubtitleCompare.Tests;

public class TessdataChecksumsTests
{
    [Fact]
    public void Default_english_and_common_languages_have_pinned_64_hex_sha256()
    {
        foreach (var lang in new[] { "eng", "spa", "fra", "deu", "ita", "por", "jpn", "chi_sim", "chi_tra", "kor", "rus" })
        {
            Assert.True(TessdataChecksums.TryGetExpectedSha256(lang, out var hash), $"Missing pinned hash for {lang}");
            Assert.Equal(64, hash.Length);
            Assert.Matches("^[0-9a-f]{64}$", hash);
        }
    }

    [Fact]
    public void Unknown_language_fails_closed()
    {
        Assert.False(TessdataChecksums.TryGetExpectedSha256("zz_unknown", out _));
        var tmp = Path.Combine(Path.GetTempPath(), $"sc-tess-{Guid.NewGuid():N}.traineddata");
        try
        {
            File.WriteAllBytes(tmp, new byte[64]);
            Assert.False(TessdataChecksums.VerifyFile(tmp, "zz_unknown"));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void Tampered_file_fails_closed_for_pinned_language()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"sc-tess-{Guid.NewGuid():N}.traineddata");
        try
        {
            File.WriteAllBytes(tmp, "tampered traineddata"u8.ToArray());
            Assert.False(TessdataChecksums.VerifyFile(tmp, "eng"));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void DownloadBase_uses_pinned_commit_not_floating_main()
    {
        Assert.Contains(TessdataChecksums.PinnedCommit, TessdataChecksums.DownloadBase);
        Assert.DoesNotContain("/raw/main/", TessdataChecksums.DownloadBase);
    }
}
