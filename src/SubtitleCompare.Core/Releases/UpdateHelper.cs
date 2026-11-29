using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SubtitleCompare.Core.Releases;

public enum HelperMode
{
    /// <summary>Portable or old-style copy: replace the exe with the verified download.</summary>
    ReplaceExe,

    /// <summary>Installed copy: run the verified versioned installer silently into the install dir.</summary>
    RunInstaller,
}

/// <param name="Target">The exe to replace (<see cref="HelperMode.ReplaceExe"/>) or the install dir (<see cref="HelperMode.RunInstaller"/>).</param>
public sealed record HelperRequest(HelperMode Mode, string Pending, string Target, string Sha256, int ParentPid)
{
    public string TargetExe => Mode == HelperMode.ReplaceExe ? Target : Path.Combine(Target, ReleaseAssets.ExeName);

    public string ErrorFile => Path.Combine(
        Mode == HelperMode.ReplaceExe ? Path.GetDirectoryName(Target) ?? Target : Target,
        UpdateHelper.ErrorFileName);
}

/// <summary>File operations the exe swap needs, so the retry logic can be tested with fakes.</summary>
public interface IUpdateFileSystem
{
    bool Exists(string path);
    void Replace(string source, string destination);
    void Move(string source, string destination);
    void Copy(string source, string destination, bool overwrite);
    void Delete(string path);
}

public sealed class RealUpdateFileSystem : IUpdateFileSystem
{
    public static readonly RealUpdateFileSystem Instance = new();

    public bool Exists(string path) => File.Exists(path);
    public void Replace(string source, string destination) => File.Replace(source, destination, destinationBackupFileName: null);
    public void Move(string source, string destination) => File.Move(source, destination);
    public void Copy(string source, string destination, bool overwrite) => File.Copy(source, destination, overwrite);
    public void Delete(string path) => File.Delete(path);
}

/// <summary>
/// The in-app update helper, modeled on IPbind: the app copies its own signed exe to
/// <c>.SubtitleCompare-update-helper-&lt;guid&gt;.exe</c> and starts it with
/// <c>--apply-update</c> or <c>--apply-installer-update</c>. The helper waits for the app to exit,
/// re-checks the download, swaps the exe or runs the installer, then relaunches the app with
/// <c>--cleanup-update-helper</c> so the new process deletes the helper.
/// </summary>
public static partial class UpdateHelper
{
    public const string ApplyUpdateSwitch = "--apply-update";
    public const string ApplyInstallerSwitch = "--apply-installer-update";
    public const string CleanupSwitch = "--cleanup-update-helper";
    public const string ErrorFileName = "update-error.txt";
    public const string HelperPrefix = ".SubtitleCompare-update-helper-";
    public const string PendingSuffix = ".new";
    public const long MinExeBytes = 1_000_000;
    public const long MaxExeBytes = 1_000_000_000;
    public const int ReplaceAttempts = 8;
    public static readonly TimeSpan ReplaceDelay = TimeSpan.FromSeconds(1);

    [GeneratedRegex(@"\A[0-9a-fA-F]{64}\z")]
    private static partial Regex HashPattern();

    [GeneratedRegex(@"\A\.SubtitleCompare-update-helper-[0-9a-f]{32}\.exe\z", RegexOptions.IgnoreCase)]
    private static partial Regex HelperNamePattern();

    public static bool IsHelperSwitch(IReadOnlyList<string> args) =>
        args.Count > 0 && (args[0] == ApplyUpdateSwitch || args[0] == ApplyInstallerSwitch);

    /// <summary>Strict validation: exactly 5 args, a known switch, a 64-hex hash, a positive PID, and a .new pending file that is not the target.</summary>
    public static HelperRequest Parse(IReadOnlyList<string> args)
    {
        if (args.Count != 5)
            throw Invalid();

        var mode = args[0] switch
        {
            ApplyUpdateSwitch => HelperMode.ReplaceExe,
            ApplyInstallerSwitch => HelperMode.RunInstaller,
            _ => throw Invalid(),
        };

        if (string.IsNullOrWhiteSpace(args[1]) || string.IsNullOrWhiteSpace(args[2]))
            throw Invalid();

        string pending, target;
        try
        {
            pending = Path.GetFullPath(args[1]);
            target = Path.GetFullPath(args[2]);
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            throw Invalid();
        }

        if (!HashPattern().IsMatch(args[3])
            || !int.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out var parentPid)
            || parentPid <= 0
            || string.Equals(pending, target, StringComparison.OrdinalIgnoreCase)
            || !pending.EndsWith(PendingSuffix, StringComparison.OrdinalIgnoreCase)
            || (mode == HelperMode.ReplaceExe && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
        {
            throw Invalid();
        }

        return new HelperRequest(mode, pending, target, args[3].ToLowerInvariant(), parentPid);
    }

    public static IReadOnlyList<string> BuildArguments(HelperRequest request) =>
    [
        request.Mode == HelperMode.ReplaceExe ? ApplyUpdateSwitch : ApplyInstallerSwitch,
        request.Pending,
        request.Target,
        request.Sha256,
        request.ParentPid.ToString(CultureInfo.InvariantCulture),
    ];

    private static ArgumentException Invalid() => new("The update helper arguments were invalid.");

    public static string HelperFileName(Guid id) => $"{HelperPrefix}{id:N}.exe";

    public static string PendingName(string fileName, Guid id) => $"{fileName}.{id:N}{PendingSuffix}";

    public static bool IsHelperFileName(string fileName) => HelperNamePattern().IsMatch(fileName);

    public static string FallbackStagingDirectory(string localAppData) =>
        Path.Combine(localAppData, "SubtitleCompare", "updates");

    /// <summary>The install dir when a write probe succeeds, otherwise the fallback.</summary>
    public static string ChooseStagingDirectory(string installDir, string fallbackDir, Func<string, bool> canWrite) =>
        canWrite(installDir) ? installDir : fallbackDir;

    public static bool ProbeWritable(string directory)
    {
        var probe = Path.Combine(directory, $".SubtitleCompare-write-{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(directory);
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
            }

            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            try { File.Delete(probe); } catch (IOException) { /* best effort */ } catch (UnauthorizedAccessException) { /* best effort */ }
            return false;
        }
    }

    public static string Sha256(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }

    /// <summary>Throws unless the file exists, is within the size bounds, and matches the expected SHA-256.</summary>
    public static void VerifyFile(string path, string expectedHash, long minBytes = MinExeBytes, long maxBytes = MaxExeBytes)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length < minBytes || file.Length > maxBytes)
            throw new InvalidOperationException("The downloaded update has an unexpected size.");
        if (!string.Equals(Sha256(path), expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The downloaded update failed its integrity check.");
    }

    public static bool SameVolume(string a, string b) =>
        string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>File.Replace on the same volume, otherwise copy then delete; 8 attempts, 1 second apart.</summary>
    public static void ReplaceTarget(string pending, string target, IUpdateFileSystem fs, Action<TimeSpan> sleep)
    {
        var sameVolume = SameVolume(pending, target);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var exists = fs.Exists(target);
                if (sameVolume && exists)
                {
                    fs.Replace(pending, target);
                }
                else if (sameVolume)
                {
                    fs.Move(pending, target);
                }
                else
                {
                    fs.Copy(pending, target, exists);
                    fs.Delete(pending);
                }

                return;
            }
            catch (Exception ex) when (attempt < ReplaceAttempts && ex is IOException or UnauthorizedAccessException)
            {
                sleep(ReplaceDelay);
            }
        }
    }

    /// <summary>Silent Inno arguments that keep the user's install dir.</summary>
    public static string InstallerArguments(string installDir) =>
        $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NORESTARTAPPLICATIONS /DIR=\"{installDir.TrimEnd('\\', '/')}\"";

    /// <summary>
    /// <c>--cleanup-update-helper &lt;path&gt;</c>: only a helper-named file, never the running exe.
    /// </summary>
    public static bool TryGetCleanupTarget(IReadOnlyList<string> args, string ownPath, out string helperPath)
    {
        helperPath = "";
        if (args.Count != 2 || args[0] != CleanupSwitch || string.IsNullOrWhiteSpace(args[1]))
            return false;

        string full;
        try
        {
            full = Path.GetFullPath(args[1]);
            if (!string.IsNullOrEmpty(ownPath)
                && string.Equals(full, Path.GetFullPath(ownPath), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!IsHelperFileName(Path.GetFileName(full)))
            return false;

        helperPath = full;
        return true;
    }
}
