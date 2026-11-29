using System.Text.RegularExpressions;
using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.Tests;

public class UpdateHelperTests
{
    private static readonly string Hash = new('a', 64);
    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "sc-helper-tests", "Subtitle Compare");
    private static readonly string Exe = Path.Combine(Dir, "SubtitleCompare.exe");
    private static readonly string PendingExe = Path.Combine(Dir, "SubtitleCompare.exe.0123456789abcdef0123456789abcdef.new");
    private static readonly string PendingInstaller = Path.Combine(Dir, "SubtitleCompare-Installer-v1.1.34.exe.0123456789abcdef0123456789abcdef.new");

    // ---- argument validation ----

    [Fact]
    public void Parses_a_portable_replace_request()
    {
        var request = UpdateHelper.Parse(["--apply-update", PendingExe, Exe, Hash, "4242"]);
        Assert.Equal(HelperMode.ReplaceExe, request.Mode);
        Assert.Equal(PendingExe, request.Pending);
        Assert.Equal(Exe, request.Target);
        Assert.Equal(Exe, request.TargetExe);
        Assert.Equal(Path.Combine(Dir, "update-error.txt"), request.ErrorFile);
        Assert.Equal(Hash, request.Sha256);
        Assert.Equal(4242, request.ParentPid);
    }

    [Fact]
    public void Parses_an_installer_request()
    {
        var request = UpdateHelper.Parse(["--apply-installer-update", PendingInstaller, Dir, Hash.ToUpperInvariant(), "7"]);
        Assert.Equal(HelperMode.RunInstaller, request.Mode);
        Assert.Equal(Dir, request.Target);
        Assert.Equal(Exe, request.TargetExe);
        Assert.Equal(Path.Combine(Dir, "update-error.txt"), request.ErrorFile);
        Assert.Equal(7, request.ParentPid);
    }

    [Fact]
    public void Built_arguments_parse_back_to_the_same_request()
    {
        var request = new HelperRequest(HelperMode.RunInstaller, PendingInstaller, Dir, Hash, 99);
        var args = UpdateHelper.BuildArguments(request);
        Assert.Equal(5, args.Count);
        Assert.Equal("--apply-installer-update", args[0]);
        Assert.Equal(request, UpdateHelper.Parse(args));
    }

    public static TheoryData<string[]> InvalidArguments()
    {
        var other = Path.Combine(Dir, "Other.exe");
        return new TheoryData<string[]>
        {
            new[] { "--apply-update", PendingExe, Exe, Hash },
            new[] { "--apply-update", PendingExe, Exe, Hash, "1", "extra" },
            new[] { "--apply-updates", PendingExe, Exe, Hash, "1" },
            new[] { "--APPLY-UPDATE", PendingExe, Exe, Hash, "1" },
            new[] { "--apply-update", PendingExe, Exe, new string('a', 63), "1" },
            new[] { "--apply-update", PendingExe, Exe, new string('a', 65), "1" },
            new[] { "--apply-update", PendingExe, Exe, new string('g', 64), "1" },
            new[] { "--apply-update", PendingExe, Exe, Hash + "\n", "1" },
            new[] { "--apply-update", PendingExe, Exe, Hash, "0" },
            new[] { "--apply-update", PendingExe, Exe, Hash, "-5" },
            new[] { "--apply-update", PendingExe, Exe, Hash, "abc" },
            new[] { "--apply-update", PendingExe, Exe, Hash, " 5" },
            new[] { "--apply-update", PendingExe, Exe, Hash, "+5" },
            new[] { "--apply-update", PendingExe, Exe, Hash, "99999999999" },
            new[] { "--apply-update", "", Exe, Hash, "1" },
            new[] { "--apply-update", PendingExe, "", Hash, "1" },
            new[] { "--apply-update", Exe, Exe, Hash, "1" },
            new[] { "--apply-update", PendingExe, PendingExe.ToUpperInvariant(), Hash, "1" },
            new[] { "--apply-update", other, Exe, Hash, "1" },
            new[] { "--apply-update", PendingExe, Path.Combine(Dir, "SubtitleCompare.txt"), Hash, "1" },
            new[] { "--apply-installer-update", PendingInstaller, PendingInstaller, Hash, "1" },
            new[] { "--apply-installer-update", Dir, Dir, Hash, "1" },
        };
    }

    [Theory]
    [MemberData(nameof(InvalidArguments))]
    public void Rejects_invalid_arguments(string[] args)
    {
        Assert.Throws<ArgumentException>(() => UpdateHelper.Parse(args));
    }

    [Fact]
    public void Recognizes_only_the_two_helper_switches()
    {
        Assert.True(UpdateHelper.IsHelperSwitch(["--apply-update"]));
        Assert.True(UpdateHelper.IsHelperSwitch(["--apply-installer-update", "x"]));
        Assert.False(UpdateHelper.IsHelperSwitch([]));
        Assert.False(UpdateHelper.IsHelperSwitch(["--cleanup-update-helper", "x"]));
        Assert.False(UpdateHelper.IsHelperSwitch([@"C:\Movies\film.mkv"]));
    }

    // ---- staging choice ----

    [Fact]
    public void Stages_in_the_install_dir_when_it_is_writable()
    {
        Assert.Equal(Dir, UpdateHelper.ChooseStagingDirectory(Dir, @"C:\fallback", _ => true));
    }

    [Fact]
    public void Falls_back_when_the_install_dir_is_not_writable()
    {
        string? probed = null;
        Assert.Equal(@"C:\fallback", UpdateHelper.ChooseStagingDirectory(Dir, @"C:\fallback", d => { probed = d; return false; }));
        Assert.Equal(Dir, probed);
    }

    [Fact]
    public void Fallback_is_the_local_app_data_updates_folder()
    {
        Assert.Equal(@"C:\Users\a\AppData\Local\SubtitleCompare\updates",
            UpdateHelper.FallbackStagingDirectory(@"C:\Users\a\AppData\Local"));
    }

    [Fact]
    public void Write_probe_is_true_for_a_writable_folder_and_leaves_nothing_behind()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sc-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(UpdateHelper.ProbeWritable(dir));
            Assert.Empty(Directory.GetFileSystemEntries(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Write_probe_is_false_when_the_folder_cannot_exist()
    {
        var file = Path.GetTempFileName();
        try
        {
            Assert.False(UpdateHelper.ProbeWritable(Path.Combine(file, "child")));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Staging_file_names_follow_the_ipbind_pattern()
    {
        var id = Guid.Parse("0123456789abcdef0123456789abcdef");
        Assert.Equal("SubtitleCompare.exe.0123456789abcdef0123456789abcdef.new", UpdateHelper.PendingName("SubtitleCompare.exe", id));
        Assert.Equal(".SubtitleCompare-update-helper-0123456789abcdef0123456789abcdef.exe", UpdateHelper.HelperFileName(id));
        Assert.True(UpdateHelper.IsHelperFileName(UpdateHelper.HelperFileName(id)));
    }

    // ---- hash and size checks ----

    [Fact]
    public void Verify_accepts_the_right_size_and_hash_in_any_case()
    {
        using var file = new TempFile(new byte[2048]);
        var hash = UpdateHelper.Sha256(file.Path);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        UpdateHelper.VerifyFile(file.Path, hash.ToUpperInvariant(), minBytes: 1024, maxBytes: 4096);
    }

    [Fact]
    public void Verify_rejects_a_file_that_is_too_small_or_too_large()
    {
        using var file = new TempFile(new byte[2048]);
        var hash = UpdateHelper.Sha256(file.Path);
        var small = Assert.Throws<InvalidOperationException>(() => UpdateHelper.VerifyFile(file.Path, hash, 4096, 8192));
        Assert.Contains("size", small.Message);
        var large = Assert.Throws<InvalidOperationException>(() => UpdateHelper.VerifyFile(file.Path, hash, 16, 1024));
        Assert.Contains("size", large.Message);
    }

    [Fact]
    public void Verify_rejects_a_missing_file_and_a_wrong_hash()
    {
        Assert.Throws<InvalidOperationException>(() =>
            UpdateHelper.VerifyFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".new"), Hash, 1, 10));
        using var file = new TempFile(new byte[2048]);
        var wrong = Assert.Throws<InvalidOperationException>(() => UpdateHelper.VerifyFile(file.Path, Hash, 1024, 4096));
        Assert.Contains("integrity", wrong.Message);
    }

    [Fact]
    public void Default_size_bounds_match_the_downloader()
    {
        Assert.Equal(1_000_000, UpdateHelper.MinExeBytes);
        Assert.Equal(1_000_000_000, UpdateHelper.MaxExeBytes);
    }

    // ---- replace with retries (fakes) ----

    [Fact]
    public void Same_volume_replace_uses_file_replace()
    {
        var fs = new FakeFileSystem { TargetExists = true };
        var sleeps = new List<TimeSpan>();
        UpdateHelper.ReplaceTarget(@"C:\a\x.new", @"C:\a\SubtitleCompare.exe", fs, sleeps.Add);
        Assert.Equal(["replace C:\\a\\x.new C:\\a\\SubtitleCompare.exe"], fs.Calls);
        Assert.Empty(sleeps);
    }

    [Fact]
    public void Same_volume_without_a_target_moves()
    {
        var fs = new FakeFileSystem { TargetExists = false };
        UpdateHelper.ReplaceTarget(@"C:\a\x.new", @"C:\a\SubtitleCompare.exe", fs, _ => { });
        Assert.Equal(["move C:\\a\\x.new C:\\a\\SubtitleCompare.exe"], fs.Calls);
    }

    [Fact]
    public void Other_volume_copies_then_deletes()
    {
        var fs = new FakeFileSystem { TargetExists = true };
        UpdateHelper.ReplaceTarget(@"D:\stage\x.new", @"C:\a\SubtitleCompare.exe", fs, _ => { });
        Assert.Equal(["copy D:\\stage\\x.new C:\\a\\SubtitleCompare.exe True", "delete D:\\stage\\x.new"], fs.Calls);
    }

    [Fact]
    public void Retries_a_locked_target_one_second_apart()
    {
        var fs = new FakeFileSystem { TargetExists = true, FailuresBeforeSuccess = 3 };
        var sleeps = new List<TimeSpan>();
        UpdateHelper.ReplaceTarget(@"C:\a\x.new", @"C:\a\SubtitleCompare.exe", fs, sleeps.Add);
        Assert.Equal(4, fs.Calls.Count);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)], sleeps);
    }

    [Fact]
    public void Gives_up_after_eight_attempts()
    {
        var fs = new FakeFileSystem { TargetExists = true, FailuresBeforeSuccess = int.MaxValue };
        var sleeps = new List<TimeSpan>();
        Assert.Throws<IOException>(() =>
            UpdateHelper.ReplaceTarget(@"C:\a\x.new", @"C:\a\SubtitleCompare.exe", fs, sleeps.Add));
        Assert.Equal(8, fs.Calls.Count);
        Assert.Equal(7, sleeps.Count);
        Assert.Equal(8, UpdateHelper.ReplaceAttempts);
    }

    // ---- installer arguments ----

    [Fact]
    public void Installer_arguments_quote_the_install_dir()
    {
        Assert.Equal(@"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NORESTARTAPPLICATIONS /DIR=""D:\Apps\Subtitle Compare""",
            UpdateHelper.InstallerArguments(@"D:\Apps\Subtitle Compare\"));
    }

    // ---- cleanup path guard ----

    [Fact]
    public void Cleanup_accepts_a_helper_path()
    {
        var helper = Path.Combine(Dir, ".SubtitleCompare-update-helper-0123456789abcdef0123456789abcdef.exe");
        Assert.True(UpdateHelper.TryGetCleanupTarget(["--cleanup-update-helper", helper], Exe, out var path));
        Assert.Equal(helper, path);
    }

    [Fact]
    public void Cleanup_refuses_its_own_path()
    {
        var helper = Path.Combine(Dir, ".SubtitleCompare-update-helper-0123456789abcdef0123456789abcdef.exe");
        Assert.False(UpdateHelper.TryGetCleanupTarget(["--cleanup-update-helper", helper], helper.ToUpperInvariant(), out _));
    }

    [Theory]
    [InlineData("SubtitleCompare.exe")]
    [InlineData("unins000.exe")]
    [InlineData(".SubtitleCompare-update-helper-xyz.exe")]
    [InlineData(".SubtitleCompare-update-helper-0123456789abcdef0123456789abcdef.exe.txt")]
    [InlineData("theme.txt")]
    public void Cleanup_refuses_anything_that_is_not_a_helper(string name)
    {
        Assert.False(UpdateHelper.TryGetCleanupTarget(["--cleanup-update-helper", Path.Combine(Dir, name)], Exe, out _));
    }

    [Fact]
    public void Cleanup_needs_exactly_the_switch_and_one_path()
    {
        var helper = Path.Combine(Dir, ".SubtitleCompare-update-helper-0123456789abcdef0123456789abcdef.exe");
        Assert.False(UpdateHelper.TryGetCleanupTarget([helper], Exe, out _));
        Assert.False(UpdateHelper.TryGetCleanupTarget(["--cleanup-update-helper"], Exe, out _));
        Assert.False(UpdateHelper.TryGetCleanupTarget(["--cleanup-update-helper", helper, "x"], Exe, out _));
        Assert.False(UpdateHelper.TryGetCleanupTarget(["--apply-update", helper], Exe, out _));
    }

    // ---- no shell in the update path ----

    [Fact]
    public void Update_path_never_uses_powershell_or_cmd()
    {
        var root = RepoFiles.Root();
        var files = new[]
            {
                Path.Combine(root, "src", "SubtitleCompare.App", "UpdateChecker.cs"),
                Path.Combine(root, "src", "SubtitleCompare.App", "App.xaml.cs"),
            }
            .Concat(Directory.GetFiles(Path.Combine(root, "src", "SubtitleCompare.Core", "Releases"), "*.cs"));
        var banned = new Regex(@"powershell|pwsh|ExecutionPolicy|\bcmd(\.exe)?\b|\.ps1\b|Start-Process",
            RegexOptions.IgnoreCase);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            var match = banned.Match(text);
            Assert.False(match.Success, $"{Path.GetFileName(file)} mentions '{match.Value}'");
        }
    }

    [Fact]
    public void Uninstaller_remove_data_cleans_helper_leftovers()
    {
        var iss = File.ReadAllText(Path.Combine(RepoFiles.Root(), "installer", "SubtitleCompare.iss"));
        Assert.Contains(@".SubtitleCompare-update-helper-*.exe", iss);
        Assert.Contains(@"{#ExeName}.*.new", iss);
        Assert.Contains(@"SubtitleCompare-Installer-v*.new", iss);
        Assert.Contains(@"update-error.txt", iss);
    }

    private sealed class FakeFileSystem : IUpdateFileSystem
    {
        public bool TargetExists { get; init; }
        public int FailuresBeforeSuccess { get; init; }
        public List<string> Calls { get; } = [];
        private int _failures;

        public bool Exists(string path) => TargetExists;

        public void Replace(string source, string destination) => Record($"replace {source} {destination}");

        public void Move(string source, string destination) => Record($"move {source} {destination}");

        public void Copy(string source, string destination, bool overwrite) => Record($"copy {source} {destination} {overwrite}");

        public void Delete(string path) => Calls.Add($"delete {path}");

        private void Record(string call)
        {
            Calls.Add(call);
            if (_failures++ < FailuresBeforeSuccess)
                throw new IOException("The file is in use.");
        }
    }

    private sealed class TempFile : IDisposable
    {
        public TempFile(byte[] bytes)
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sc-verify-" + Guid.NewGuid().ToString("N") + ".new");
            File.WriteAllBytes(Path, bytes);
        }

        public string Path { get; }

        public void Dispose() => File.Delete(Path);
    }
}
