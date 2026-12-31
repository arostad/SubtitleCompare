using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class AuthenticodeVerifierTests
{
    [Fact]
    public void Verify_fails_closed_for_missing_file()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"sc-missing-{Guid.NewGuid():N}.exe");
        Assert.Throws<InvalidOperationException>(() => AuthenticodeVerifier.Verify(missing));
    }

    [Fact]
    public void Verify_fails_closed_for_unsigned_file()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"sc-unsigned-{Guid.NewGuid():N}.exe");
        try
        {
            File.WriteAllBytes(tmp, "not a signed pe"u8.ToArray());
            Assert.Throws<InvalidOperationException>(() => AuthenticodeVerifier.Verify(tmp));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
