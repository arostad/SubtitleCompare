namespace SubtitleCompare.Core.Releases;

public enum InstallKind
{
    /// <summary>Installed by the Inno installer: <c>unins000.exe</c> sits next to the exe.</summary>
    Installer,

    /// <summary>Portable copy, or an old script install: swap the exe in place.</summary>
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
}
