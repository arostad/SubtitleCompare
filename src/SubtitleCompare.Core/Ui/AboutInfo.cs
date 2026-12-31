namespace SubtitleCompare.Core.Ui;

/// <summary>Text and link targets shown in the About dialog.</summary>
public static class AboutInfo
{
    public const string AppName = "Subtitle Compare";

    public const string Tagline =
        "Compare up to three subtitle tracks side by side from MKV and other video files.";

    public const string ProjectLinkText = "GitHub project page";
    public const string ProjectUrl = "https://github.com/arostad/SubtitleCompare";

    public const string CreditPrefix = "App created by ";
    public const string CreditName = "Andy Rostad";
    public const string CreditUrl = "https://github.com/arostad";

    public const string LicensePrefix = "Released under the ";
    public const string LicenseLinkText = "MIT License";
    public const string LicenseUrl = "https://github.com/arostad/SubtitleCompare/blob/main/LICENSE";

    public const string CheckUpdatesAtLaunchLabel = "Check for updates at launch (recommended)";

    public const string UpdatePrivacyDisclaimer =
        "Each update check sends one anonymous request to the Subtitle Compare update server. " +
        "It counts only the country and region the request came from, for a rough guesstimate of the app\u2019s popularity (or lack thereof) for my own curiosity. " +
        "Your IP address is never stored; to avoid counting repeat checks, the server keeps a one-way scrambled code for up to one day, then deletes it. " +
        "No identifiers, cookies, or telemetry are used.";

    public static string VersionLine(string version) => $"Version {version}";
}
