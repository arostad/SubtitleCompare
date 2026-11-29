namespace SubtitleCompare.Core.Ui;

/// <summary>Text and link targets shown in the About dialog.</summary>
public static class AboutInfo
{
    public const string AppName = "Subtitle Compare";

    public const string Tagline =
        "Windows app for comparing subtitle tracks inside an MKV (or similar container). " +
        "Drop a file on the window, pick up to three tracks, and compare them side by side.";

    public const string ProjectLinkText = "GitHub project page";
    public const string ProjectUrl = "https://github.com/arostad/SubtitleCompare";

    public const string CreditPrefix = "App created by ";
    public const string CreditName = "Andy Rostad";
    public const string CreditUrl = "https://github.com/arostad";

    public const string LicensePrefix = "Released under the ";
    public const string LicenseLinkText = "MIT License";
    public const string LicenseUrl = "https://github.com/arostad/SubtitleCompare/blob/main/LICENSE";

    public static string VersionLine(string version) => $"Version {version}";
}
