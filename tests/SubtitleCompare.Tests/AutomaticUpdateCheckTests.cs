namespace SubtitleCompare.Tests;

public class AutomaticUpdateCheckTests
{
    private static string MainWindowSource() =>
        File.ReadAllText(Path.Combine(RepoFiles.Root(), "src", "SubtitleCompare.App", "MainWindow.xaml.cs"));

    [Fact]
    public void Automatic_checks_respect_opt_out_and_skip_flag()
    {
        var source = MainWindowSource();
        Assert.DoesNotContain("!forceBanner &&", source);
        Assert.Matches(@"UpdateSettings\.ShouldRunAutomaticCheck\(", source);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void Automatic_check_decision(bool enabled, bool skipped, bool expected)
    {
        var dir = Path.Combine(Path.GetTempPath(), "sc-auto-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "check.txt");
        try
        {
            SubtitleCompare.Core.Releases.UpdateSettings.SaveCheckAtLaunch(enabled, path);
            Assert.Equal(expected, SubtitleCompare.Core.Releases.UpdateSettings.ShouldRunAutomaticCheck(path, () => skipped));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
