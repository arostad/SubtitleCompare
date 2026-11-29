using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class ReleaseAssetsTests
{
    [Fact]
    public void Installer_name_is_versioned_with_no_architecture()
    {
        Assert.Equal("SubtitleCompare-Installer-v1.1.33.exe", ReleaseAssets.InstallerName("1.1.33"));
        Assert.Equal("SubtitleCompare-Installer-v1.1.33.exe.sha256", ReleaseAssets.ChecksumName(ReleaseAssets.InstallerName("1.1.33")));
        Assert.Equal("SubtitleCompare-Portable.exe", ReleaseAssets.PortableName);
        Assert.Equal("SubtitleCompare.exe", ReleaseAssets.ExeName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.1")]
    [InlineData("1.1.33-beta")]
    [InlineData("1.1.33/../x")]
    [InlineData("v1.1.33")]
    [InlineData(" 1.1.33")]
    public void Installer_name_rejects_versions_that_are_not_plain_numbers(string version)
    {
        Assert.False(ReleaseAssets.IsValidVersion(version));
        Assert.Throws<ArgumentException>(() => ReleaseAssets.InstallerName(version));
        Assert.Throws<ArgumentException>(() => ReleaseAssets.InstallerUrl(version));
    }

    [Fact]
    public void Installer_urls_point_at_the_permanent_version_release()
    {
        Assert.Equal(
            "https://github.com/arostad/SubtitleCompare/releases/download/v1.1.33/SubtitleCompare-Installer-v1.1.33.exe",
            ReleaseAssets.InstallerUrl("1.1.33"));
        Assert.Equal(
            "https://github.com/arostad/SubtitleCompare/releases/download/v1.1.33/SubtitleCompare-Installer-v1.1.33.exe.sha256",
            ReleaseAssets.InstallerChecksumUrl("1.1.33"));
        Assert.Equal(
            "https://github.com/arostad/SubtitleCompare/releases/download/latest/SubtitleCompare.exe",
            ReleaseAssets.LatestUrl(ReleaseAssets.ExeName));
    }

    [Fact]
    public void Checksum_line_is_gnu_format()
    {
        Assert.Equal(new string('a', 64) + "  SubtitleCompare-Portable.exe",
            ReleaseAssets.ChecksumLine(new string('A', 64), "SubtitleCompare-Portable.exe"));
    }

    [Theory]
    [InlineData("HASH")]
    [InlineData("HASH  SubtitleCompare.exe")]
    [InlineData("HASH *SubtitleCompare.exe")]
    [InlineData("HASH  SubtitleCompare.exe\r\n")]
    [InlineData("  HASH\n")]
    public void Checksum_parses_bare_and_gnu_lines(string template)
    {
        var hash = new string('c', 64);
        Assert.True(ReleaseAssets.TryParseChecksum(template.Replace("HASH", hash), "SubtitleCompare.exe", out var parsed));
        Assert.Equal(hash.ToUpperInvariant(), parsed);
    }

    [Theory]
    [InlineData("HASH  SubtitleCompare-Portable.exe")]
    [InlineData("HASH  SubtitleCompare.exe extra\nsecond line")]
    [InlineData("abc  SubtitleCompare.exe")]
    [InlineData("")]
    [InlineData(null)]
    public void Checksum_rejects_wrong_file_or_bad_text(string? template)
    {
        var text = template?.Replace("HASH", new string('c', 64));
        Assert.False(ReleaseAssets.TryParseChecksum(text, "SubtitleCompare.exe", out _));
    }

    [Fact]
    public void Checksum_rejects_oversized_text()
    {
        Assert.False(ReleaseAssets.TryParseChecksum(new string('c', 64) + new string(' ', 2000), "SubtitleCompare.exe", out _));
    }

    [Fact]
    public void Installed_copy_is_detected_by_the_uninstaller_next_to_the_exe()
    {
        var exe = @"C:\Users\a\AppData\Local\Programs\SubtitleCompare\SubtitleCompare.exe";
        Assert.Equal(InstallKind.Installer, InstallDetection.Detect(exe,
            p => p == @"C:\Users\a\AppData\Local\Programs\SubtitleCompare\unins000.exe"));
        Assert.Equal(InstallKind.Portable, InstallDetection.Detect(exe, _ => false));
        Assert.Equal(InstallKind.Portable, InstallDetection.Detect(@"C:\Users\a\AppData\Local\SubtitleCompare\SubtitleCompare.exe",
            p => p == @"C:\Users\a\AppData\Local\Programs\SubtitleCompare\unins000.exe"));
    }

    [Fact]
    public void Silent_install_arguments_keep_the_install_dir()
    {
        Assert.Equal(
            ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NORESTARTAPPLICATIONS", @"/DIR=D:\Apps\Subtitle Compare"],
            InstallDetection.SilentInstallArguments(@"D:\Apps\Subtitle Compare\"));
        Assert.Equal(@"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NORESTARTAPPLICATIONS ""/DIR=D:\Apps\Subtitle Compare""",
            InstallDetection.CommandLine(InstallDetection.SilentInstallArguments(@"D:\Apps\Subtitle Compare")));
    }

    [Theory]
    [InlineData("release/SubtitleCompare.exe release/SubtitleCompare.exe.sha256")]
    [InlineData("publish/SubtitleCompare-Portable.exe.sha256")]
    [InlineData("dist/SubtitleCompare-Installer-v${{ needs.build.outputs.version }}.exe")]
    [InlineData("$installer = \"SubtitleCompare-Installer-v$env:VERSION.exe\"")]
    [InlineData("SubtitleCompare-Installer-v$version.exe")]
    [InlineData("SubtitleCompare-Installer-v1.1.33.exe.sha256")]
    public void Naming_check_allows_the_standard_names(string text)
    {
        Assert.Empty(ReleaseAssets.NamingViolations(text));
    }

    [Theory]
    [InlineData("release/SubtitleCompare-Setup.exe")]
    [InlineData("SubtitleCompare-Setup-v1.1.33.exe")]
    [InlineData("dist/SubtitleCompare-Installer.exe")]
    [InlineData("SubtitleCompare-Installer-v.exe")]
    [InlineData("SubtitleCompare-Installer-latest.exe")]
    [InlineData("SubtitleCompare-x64.exe")]
    [InlineData("SubtitleCompare-Installer-v1.1.33-win-x64.exe")]
    [InlineData("SubtitleCompare-Portable-v1.1.33.exe")]
    [InlineData("SubtitleCompare-Portable-arm64.exe")]
    public void Naming_check_rejects_setup_unversioned_and_architecture_names(string text)
    {
        Assert.NotEmpty(ReleaseAssets.NamingViolations(text));
    }

    [Fact]
    public void Workflow_upload_lists_follow_the_naming_rule()
    {
        var workflow = File.ReadAllText(Path.Combine(RepoFiles.Root(), ".github", "workflows", "build-windows.yml"));
        Assert.Empty(ReleaseAssets.NamingViolations(workflow));
        Assert.Contains("SubtitleCompare-Installer-v", workflow);
        Assert.Contains("SubtitleCompare-Portable.exe", workflow);
        Assert.DoesNotContain("Install-SubtitleCompare.ps1", workflow);
    }

    [Fact]
    public void Installer_script_outputs_the_versioned_name()
    {
        var root = RepoFiles.Root();
        var iss = File.ReadAllText(Path.Combine(root, "installer", "SubtitleCompare.iss"));
        Assert.Contains("OutputBaseFilename=SubtitleCompare-Installer-v{#AppVersion}", iss);
        Assert.Contains("PrivilegesRequired=lowest", iss);
        Assert.Contains(@"DefaultDirName={localappdata}\Programs\SubtitleCompare", iss);
        Assert.Contains("SignedUninstaller=yes", iss);
        Assert.Empty(ReleaseAssets.NamingViolations(iss));
        Assert.Empty(ReleaseAssets.NamingViolations(File.ReadAllText(Path.Combine(root, "installer", "Build-Installer.ps1"))));
    }

    [Fact]
    public void Readme_links_the_installer_release_and_the_portable_download()
    {
        var readme = File.ReadAllText(Path.Combine(RepoFiles.Root(), "README.md"));
        Assert.Contains("https://github.com/arostad/SubtitleCompare/releases/latest", readme);
        Assert.Contains("https://github.com/arostad/SubtitleCompare/releases/download/latest/SubtitleCompare-Portable.exe", readme);
        Assert.DoesNotContain("Install-SubtitleCompare.ps1", readme);
        Assert.DoesNotContain("workers.dev", readme);
        Assert.DoesNotContain("handoffs", readme);
        Assert.DoesNotContain("no admin", readme, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(ReleaseAssets.NamingViolations(readme));
    }
}

internal static class RepoFiles
{
    public static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SubtitleCompare.sln")))
                return dir.FullName;
        }

        throw new DirectoryNotFoundException("Repository root (SubtitleCompare.sln) not found above the test output.");
    }
}
