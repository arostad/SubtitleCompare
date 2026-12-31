using System.Globalization;

namespace SubtitleCompare.Core.Releases;

/// <summary>
/// Per-user update check settings stored under <c>%LOCALAPPDATA%\SubtitleCompare</c>:
/// <list type="bullet">
///   <item><c>check-updates-at-launch.txt</c> — "true" (default) or "false".</item>
///   <item><c>last-counted-update-check.txt</c> — local calendar date (<c>yyyy-MM-dd</c>) of the
///   last successful counted check against the update server. No ID or other data is stored.</item>
/// </list>
/// </summary>
public static class UpdateSettings
{
    public const string CheckAtLaunchFileName = "check-updates-at-launch.txt";
    public const string LastCountedCheckFileName = "last-counted-update-check.txt";
    public const string SkipUpdatePingEnvVar = "SUBTITLECOMPARE_SKIP_UPDATE_PING";

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SubtitleCompare");

    public static string DefaultCheckAtLaunchPath => Path.Combine(DefaultDirectory, CheckAtLaunchFileName);

    public static string DefaultLastCountedCheckPath => Path.Combine(DefaultDirectory, LastCountedCheckFileName);

    /// <summary>True by default when the file is missing or unreadable.</summary>
    public static bool LoadCheckAtLaunch(string? filePath = null)
    {
        var path = filePath ?? DefaultCheckAtLaunchPath;
        try
        {
            if (!File.Exists(path))
                return true;
            var text = File.ReadAllText(path).Trim();
            if (text.Equals("false", StringComparison.OrdinalIgnoreCase)
                || text.Equals("0", StringComparison.Ordinal)
                || text.Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (text.Equals("true", StringComparison.OrdinalIgnoreCase)
                || text.Equals("1", StringComparison.Ordinal)
                || text.Equals("on", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        catch
        {
            // default to enabled
        }

        return true;
    }

    public static void SaveCheckAtLaunch(bool enabled, string? filePath = null)
    {
        var path = filePath ?? DefaultCheckAtLaunchPath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, enabled ? "true" : "false");
    }

    /// <summary>
    /// Returns true if the app has not yet recorded a successful counted check for <paramref name="today"/>.
    /// Missing or unreadable files are treated as not yet counted.
    /// </summary>
    public static bool ShouldCountToday(DateOnly today, string? filePath = null)
    {
        var path = filePath ?? DefaultLastCountedCheckPath;
        try
        {
            if (!File.Exists(path))
                return true;
            var text = File.ReadAllText(path).Trim();
            if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var saved))
                return saved != today;
        }
        catch
        {
            // unreadable -> count
        }

        return true;
    }

    public static void RecordCountedToday(DateOnly today, string? filePath = null)
    {
        var path = filePath ?? DefaultLastCountedCheckPath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    /// <summary>Automatic checks (at launch and after closing About) respect the user's opt-out and the CI skip flag.</summary>
    public static bool ShouldRunAutomaticCheck(string? filePath = null, Func<bool>? isSkipped = null) =>
        !(isSkipped?.Invoke() ?? IsUpdatePingSkipped()) && LoadCheckAtLaunch(filePath);


    public static bool IsUpdatePingSkipped(Func<string, string?>? getEnv = null)
    {
        var value = (getEnv ?? Environment.GetEnvironmentVariable)(SkipUpdatePingEnvVar)?.Trim();
        return string.Equals(value, "1", StringComparison.Ordinal)
            || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildWorkerVersionUrl(string baseUrl, long unixMs, bool counted)
    {
        var sep = baseUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        return counted
            ? $"{baseUrl}{sep}t={unixMs}"
            : $"{baseUrl}{sep}t={unixMs}&count=0";
    }
}
