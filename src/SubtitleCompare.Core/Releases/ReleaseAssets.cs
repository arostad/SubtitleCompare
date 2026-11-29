using System.Text.RegularExpressions;

namespace SubtitleCompare.Core.Releases;

/// <summary>
/// Release asset names and download URLs. Andy's rule: no architecture in any file name,
/// the installer is always versioned (<c>SubtitleCompare-Installer-v&lt;ver&gt;.exe</c>), and the
/// portable download is the generic <c>SubtitleCompare-Portable.exe</c>.
/// </summary>
public static class ReleaseAssets
{
    public const string Repo = "arostad/SubtitleCompare";
    public const string ReleaseDownloadBase = "https://github.com/" + Repo + "/releases/download";
    public const string LatestTag = "latest";

    /// <summary>The app exe. Stays on <c>latest</c> so already-installed old versions keep updating.</summary>
    public const string ExeName = "SubtitleCompare.exe";
    public const string PortableName = "SubtitleCompare-Portable.exe";
    public const string VersionFileName = "version.txt";
    public const string UninstallerName = "unins000.exe";
    public const string ChecksumSuffix = ".sha256";

    private static readonly Regex VersionPattern = new(@"\A\d+(?:\.\d+){2,3}\z", RegexOptions.CultureInvariant);

    /// <summary>True for a plain numeric version like 1.1.33, safe to put in a URL or file name.</summary>
    public static bool IsValidVersion(string? version) =>
        version is not null && VersionPattern.IsMatch(version);

    public static string InstallerName(string version)
    {
        if (!IsValidVersion(version))
            throw new ArgumentException($"Not a release version: '{version}'.", nameof(version));
        return $"SubtitleCompare-Installer-v{version}.exe";
    }

    public static string ChecksumName(string fileName) => fileName + ChecksumSuffix;

    public static string VersionTag(string version)
    {
        if (!IsValidVersion(version))
            throw new ArgumentException($"Not a release version: '{version}'.", nameof(version));
        return "v" + version;
    }

    public static string DownloadUrl(string tag, string fileName) => $"{ReleaseDownloadBase}/{tag}/{fileName}";

    public static string LatestUrl(string fileName) => DownloadUrl(LatestTag, fileName);

    /// <summary>Installer from the permanent <c>v&lt;ver&gt;</c> release.</summary>
    public static string InstallerUrl(string version) => DownloadUrl(VersionTag(version), InstallerName(version));

    public static string InstallerChecksumUrl(string version) =>
        DownloadUrl(VersionTag(version), ChecksumName(InstallerName(version)));

    /// <summary>GNU sha256sum line: <c>&lt;hash&gt;  &lt;file&gt;</c>.</summary>
    public static string ChecksumLine(string sha256Hex, string fileName) =>
        $"{sha256Hex.ToLowerInvariant()}  {fileName}";

    /// <summary>
    /// Reads a <c>.sha256</c> file: 64 hex digits, optionally followed by the file name
    /// (GNU text or binary mode). A different file name is rejected. Returns the hash in upper case.
    /// </summary>
    public static bool TryParseChecksum(string? text, string expectedFileName, out string hash)
    {
        hash = "";
        if (text is null || text.Length > 1024)
            return false;

        var m = Regex.Match(text, @"\A\s*(?<hash>[0-9a-fA-F]{64})(?:[ \t]+\*?(?<name>[^\r\n]+?))?\s*\z", RegexOptions.CultureInvariant);
        if (!m.Success)
            return false;
        if (m.Groups["name"].Success && !string.Equals(m.Groups["name"].Value, expectedFileName, StringComparison.Ordinal))
            return false;

        hash = m.Groups["hash"].Value.ToUpperInvariant();
        return true;
    }

    private static readonly Regex AssetToken = new(
        @"SubtitleCompare(?<rest>(?:[-.\w]|\$\{\{[^}]*\}\}|\$env:\w+|\$\(\w+\)|\$\w+)*?)\.exe",
        RegexOptions.CultureInvariant);

    private static readonly Regex ArchToken = new(
        @"(?:^|[-_.])(?:x64|x86|arm64|amd64|win64|win32|win-x64|win-arm64)(?:$|[-_.])",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// Checks every <c>SubtitleCompare*.exe</c> name in a workflow, script, or upload list.
    /// Allowed: <c>SubtitleCompare.exe</c>, <c>SubtitleCompare-Portable.exe</c>, and
    /// <c>SubtitleCompare-Installer-v&lt;version&gt;.exe</c> (a literal or a variable version).
    /// Anything else, a <c>-Setup.exe</c>, an unversioned installer, or an architecture tag fails.
    /// </summary>
    public static IReadOnlyList<string> NamingViolations(string text)
    {
        var errors = new List<string>();
        foreach (Match m in AssetToken.Matches(text))
        {
            var name = m.Value;
            var rest = m.Groups["rest"].Value;
            if (rest.Length == 0 || rest == "-Portable")
                continue;
            if (rest.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{name}: a generic -Setup installer name is not allowed");
            else if (ArchToken.IsMatch(rest))
                errors.Add($"{name}: file names must not include an architecture");
            else if (Regex.IsMatch(rest, @"\A-Installer-v(?:\d+(?:\.\d+){2,3}|\$\{\{[^}]+\}\}|\$env:\w+|\$\(\w+\)|\$\w+|\{#\w+\})\z"))
                continue;
            else if (rest.StartsWith("-Installer", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{name}: the installer name must be versioned (SubtitleCompare-Installer-v<ver>.exe)");
            else if (rest.StartsWith("-Portable", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{name}: the portable download is the generic SubtitleCompare-Portable.exe");
        }

        return errors;
    }
}
