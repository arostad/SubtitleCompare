using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class UpdateSettingsTests
{
    [Fact]
    public void CheckAtLaunch_defaults_to_true_when_missing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sc-upd-{Guid.NewGuid():N}", "check.txt");
        Assert.True(UpdateSettings.LoadCheckAtLaunch(path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckAtLaunch_round_trips(bool enabled)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sc-upd-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "check.txt");
        try
        {
            UpdateSettings.SaveCheckAtLaunch(enabled, path);
            Assert.Equal(enabled, UpdateSettings.LoadCheckAtLaunch(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Once_a_day_counting_counts_first_check_only_and_resets_next_day()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sc-day-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "last.txt");
        try
        {
            var day1 = new DateOnly(2026, 12, 31);
            var day2 = new DateOnly(2027, 1, 1);

            Assert.True(UpdateSettings.ShouldCountToday(day1, path));
            UpdateSettings.RecordCountedToday(day1, path);
            Assert.False(UpdateSettings.ShouldCountToday(day1, path));
            Assert.True(UpdateSettings.ShouldCountToday(day2, path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Unreadable_or_corrupt_last_counted_date_is_counted()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sc-day-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "last.txt");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, "not-a-date");
            Assert.True(UpdateSettings.ShouldCountToday(new DateOnly(2026, 12, 31), path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BuildWorkerVersionUrl_omits_count_when_counted_and_adds_count_zero_when_not()
    {
        const string baseUrl = "https://subtitlecompare-update-pings.dataspike.workers.dev/version.txt";
        Assert.Equal($"{baseUrl}?t=12345", UpdateSettings.BuildWorkerVersionUrl(baseUrl, 12345, counted: true));
        Assert.Equal($"{baseUrl}?t=12345&count=0", UpdateSettings.BuildWorkerVersionUrl(baseUrl, 12345, counted: false));
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SkipUpdatePing_env_var_detection(string? val, bool expected)
    {
        Assert.Equal(expected, UpdateSettings.IsUpdatePingSkipped(_ => val));
    }
}
