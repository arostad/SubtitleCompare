namespace SubtitleCompare.Core.Releases;

public enum InstallKind
{
    /// <summary>Installed by the Inno installer: <c>unins000.exe</c> sits next to the exe.</summary>
    Installer,

    /// <summary>Portable copy, or an old Install-SubtitleCompare.ps1 install: swap the exe in place.</summary>
    Portable,
}

public static class InstallDetection
{
    public static InstallKind Detect(string exePath, Func<string, bool> fileExists)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(exePath));
        if (string.IsNullOrEmpty(dir))
            return InstallKind.Portable;
        return fileExists(Path.Combine(dir, ReleaseAssets.UninstallerName)) ? InstallKind.Installer : InstallKind.Portable;
    }

    /// <summary>
    /// Arguments for the update helper's silent installer run. The install directory is passed
    /// so the update lands where the user installed, not the default folder.
    /// </summary>
    public static IReadOnlyList<string> SilentInstallArguments(string installDir) =>
    [
        "/VERYSILENT",
        "/SUPPRESSMSGBOXES",
        "/NORESTART",
        "/NORESTARTAPPLICATIONS",
        $"/DIR={installDir.TrimEnd('\\', '/')}",
    ];

    /// <summary>Joins arguments for Start-Process, quoting any that contain spaces.</summary>
    public static string CommandLine(IEnumerable<string> arguments) =>
        string.Join(' ', arguments.Select(a => a.Contains(' ', StringComparison.Ordinal) ? $"\"{a}\"" : a));
}
