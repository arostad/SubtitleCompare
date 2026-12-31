namespace SubtitleCompare.Core.Ui;

public enum ThemeMode
{
    Dark,
    Light,
    Auto,
}

/// <summary>
/// Persists the user's Dark / Light / Auto theme choice under
/// <c>%LOCALAPPDATA%\SubtitleCompare\theme.txt</c>. Defaults to Dark when
/// missing or unreadable; preserves existing "light" / "dark" files on upgrade.
/// </summary>
public static class ThemePreference
{
    public const string FileName = "theme.txt";

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SubtitleCompare");

    public static string DefaultFilePath => Path.Combine(DefaultDirectory, FileName);

    public static ThemeMode LoadMode(string? filePath = null)
    {
        var path = filePath ?? DefaultFilePath;
        try
        {
            if (!File.Exists(path))
                return ThemeMode.Dark;
            var text = File.ReadAllText(path).Trim();
            if (text.Equals("light", StringComparison.OrdinalIgnoreCase))
                return ThemeMode.Light;
            if (text.Equals("dark", StringComparison.OrdinalIgnoreCase))
                return ThemeMode.Dark;
            if (text.Equals("auto", StringComparison.OrdinalIgnoreCase))
                return ThemeMode.Auto;
        }
        catch
        {
            // default to Dark
        }

        return ThemeMode.Dark;
    }

    public static void SaveMode(ThemeMode mode, string? filePath = null)
    {
        var path = filePath ?? DefaultFilePath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var value = mode switch
        {
            ThemeMode.Light => "light",
            ThemeMode.Auto => "auto",
            _ => "dark",
        };
        File.WriteAllText(path, value);
    }

    public static bool Resolve(ThemeMode mode, bool osIsLight) => mode switch
    {
        ThemeMode.Light => true,
        ThemeMode.Auto => osIsLight,
        _ => false,
    };

    public static ThemeMode Cycle(ThemeMode current) => current switch
    {
        ThemeMode.Dark => ThemeMode.Light,
        ThemeMode.Light => ThemeMode.Auto,
        _ => ThemeMode.Dark,
    };
}
