using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SubtitleCompare.Core.Releases;

namespace SubtitleCompare.App;

internal sealed class UpdateInfo
{
    public required string RemoteVersion { get; init; }
    public required bool IsNewer { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// Version check: the update-ping Worker first, then GitHub latest/version.txt.
/// Update (IPbind design, no script host): download into a staging folder (the install dir when it
/// is writable, else %LOCALAPPDATA%\SubtitleCompare\updates), check size and .sha256, copy this
/// signed exe to a helper next to it, and start the helper with --apply-update (portable: swap in
/// latest/SubtitleCompare.exe) or --apply-installer-update (installed: run the versioned installer
/// from v&lt;ver&gt; silently). The helper relaunches the app with --cleanup-update-helper.
/// Downloads only come from or redirect to GitHub hosts.
/// </summary>
internal static class UpdateChecker
{
    private const string WorkerVersionUrl =
        "https://subtitlecompare-update-pings.dataspike.workers.dev/version.txt";
    private static readonly string VersionUrl = ReleaseAssets.LatestUrl(ReleaseAssets.VersionFileName);
    private static readonly string ExeUrl = ReleaseAssets.LatestUrl(ReleaseAssets.ExeName);
    private static readonly string ChecksumUrl = ReleaseAssets.LatestUrl(ReleaseAssets.ChecksumName(ReleaseAssets.ExeName));
    private const string ExeFileName = ReleaseAssets.ExeName;
    private const long MaxExeBytes = UpdateHelper.MaxExeBytes;
    private const int MaxRedirects = 5;

    /// <summary>Hosts a download (exe, installer, checksum) may come from or redirect to.</summary>
    private static readonly HashSet<string> TrustedDownloadHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };

    /// <summary>The version check may also ask the update-ping Worker.</summary>
    private static readonly HashSet<string> TrustedVersionHosts = new(TrustedDownloadHosts, StringComparer.OrdinalIgnoreCase)
    {
        "subtitlecompare-update-pings.dataspike.workers.dev",
    };

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromMinutes(15),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SubtitleCompare");
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
        {
            NoCache = true,
            NoStore = true,
        };
        client.DefaultRequestHeaders.Pragma.ParseAdd("no-cache");
        return client;
    }

    private static string FreshUrl(string url)
    {
        var sep = url.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        return $"{url}{sep}t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    }

    private static HttpResponseMessage GetTrusted(string url, HashSet<string> hosts, bool appendTimestamp = true)
    {
        var current = new Uri(appendTimestamp ? FreshUrl(url) : url, UriKind.Absolute);
        for (var redirect = 0; ; redirect++)
        {
            EnsureTrustedUri(current, hosts);
            var response = Http.GetAsync(current, HttpCompletionOption.ResponseHeadersRead)
                .GetAwaiter().GetResult();
            if (!IsRedirect(response.StatusCode))
                return response;

            if (redirect >= MaxRedirects)
            {
                response.Dispose();
                throw new HttpRequestException("The download used too many redirects.");
            }

            var location = response.Headers.Location;
            response.Dispose();
            if (location is null)
                throw new HttpRequestException("The download redirect had no destination.");
            current = location.IsAbsoluteUri ? location : new Uri(current, location);
        }
    }

    private static void EnsureTrustedUri(Uri uri, HashSet<string> hosts)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !hosts.Contains(uri.IdnHost)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new HttpRequestException("The download was redirected to an untrusted location.");
        }
    }

    private static bool IsRedirect(System.Net.HttpStatusCode status) =>
        status is System.Net.HttpStatusCode.Moved
            or System.Net.HttpStatusCode.Redirect
            or System.Net.HttpStatusCode.RedirectMethod
            or System.Net.HttpStatusCode.TemporaryRedirect
            or System.Net.HttpStatusCode.PermanentRedirect;

    private static string ReadChecksum(string url, string fileName)
    {
        using var response = GetTrusted(url, TrustedDownloadHosts);
        response.EnsureSuccessStatusCode();
        using var input = response.Content.ReadAsStream();
        using var reader = new StreamReader(input, Encoding.ASCII, detectEncodingFromByteOrderMarks: false);
        var buffer = new char[1025];
        var count = reader.ReadBlock(buffer, 0, buffer.Length);
        if (count > 1024 || !ReleaseAssets.TryParseChecksum(new string(buffer, 0, count), fileName, out var hash))
            throw new InvalidOperationException("The update checksum was not readable.");
        return hash;
    }

    private static void DownloadFile(string url, string destination)
    {
        using var response = GetTrusted(url, TrustedDownloadHosts);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > MaxExeBytes)
            throw new InvalidOperationException("The update download was unexpectedly large.");

        using var input = response.Content.ReadAsStream();
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > MaxExeBytes)
                throw new InvalidOperationException("The update download was unexpectedly large.");
            output.Write(buffer, 0, read);
        }
    }

    /// <summary>Downloads <paramref name="url"/> to <paramref name="destination"/> and checks its size and .sha256 (two attempts).</summary>
    private static string DownloadVerified(string url, string checksumUrl, string checksumFileName, string destination)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var expectedHash = ReadChecksum(checksumUrl, checksumFileName);
                DownloadFile(url, destination);
                UpdateHelper.VerifyFile(destination, expectedHash);
                AuthenticodeVerifier.Verify(destination);
                return expectedHash;
            }
            catch when (attempt < 2)
            {
                TryDelete(destination);
            }
            catch
            {
                TryDelete(destination);
                throw;
            }
        }
    }

    internal static bool LooksLikeSingleFileExtractPath(string path)
    {
        var full = Path.GetFullPath(path);
        var temp = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!full.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(full, temp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return full.Contains($"{Path.DirectorySeparatorChar}.net{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
    }

    internal static string ResolveInstalledExe()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath) && !LooksLikeSingleFileExtractPath(processPath))
            return Path.GetFullPath(processPath);

        var installed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SubtitleCompare",
            ExeFileName);
        if (!string.IsNullOrWhiteSpace(processPath) && LooksLikeSingleFileExtractPath(processPath))
            return Path.GetFullPath(installed);

        if (File.Exists(installed))
            return Path.GetFullPath(installed);

        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            ExeFileName));
    }

    public static UpdateInfo Check()
    {
        if (UpdateSettings.IsUpdatePingSkipped())
        {
            return new UpdateInfo { RemoteVersion = "", IsNewer = false };
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var shouldCount = UpdateSettings.ShouldCountToday(today);
        var workerUrl = UpdateSettings.BuildWorkerVersionUrl(
            WorkerVersionUrl,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            shouldCount);

        if (TryReadVersion(workerUrl, out var remoteText, out var remote, out _, appendTimestamp: false))
        {
            if (shouldCount)
                UpdateSettings.RecordCountedToday(today);
            return new UpdateInfo
            {
                RemoteVersion = remoteText,
                IsNewer = remote > AppVersion.Parsed,
            };
        }

        if (TryReadVersion(VersionUrl, out remoteText, out remote, out var error, appendTimestamp: true))
        {
            return new UpdateInfo
            {
                RemoteVersion = remoteText,
                IsNewer = remote > AppVersion.Parsed,
            };
        }

        return new UpdateInfo { RemoteVersion = remoteText, IsNewer = false, Error = error };
    }

    private static bool TryReadVersion(
        string url,
        out string remoteText,
        out Version remote,
        out string error,
        bool appendTimestamp = true)
    {
        remoteText = "";
        remote = new Version();
        error = "";
        try
        {
            using var response = GetTrusted(url, TrustedVersionHosts, appendTimestamp);
            response.EnsureSuccessStatusCode();
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult()?.Trim();
            if (string.IsNullOrWhiteSpace(body))
            {
                error = "Could not read the latest version.";
                return false;
            }

            remoteText = body.Split('\n', '\r')[0].Trim();
            if (!Version.TryParse(remoteText, out var parsed))
            {
                error = "Latest version string was not readable.";
                return false;
            }

            remote = parsed;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static void DownloadAndRestart()
    {
        var exe = ResolveInstalledExe();
        var dir = Path.GetDirectoryName(exe)
            ?? throw new InvalidOperationException("Could not resolve the install directory.");
        var staging = UpdateHelper.ChooseStagingDirectory(
            dir,
            UpdateHelper.FallbackStagingDirectory(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            UpdateHelper.ProbeWritable);
        Directory.CreateDirectory(staging);

        string pending;
        HelperRequest request;
        if (InstallDetection.Detect(exe, File.Exists) == InstallKind.Installer)
        {
            var info = Check();
            if (!info.IsNewer)
                throw new InvalidOperationException(info.Error ?? "No newer version is available.");
            if (!ReleaseAssets.IsValidVersion(info.RemoteVersion))
                throw new InvalidOperationException("Latest version string was not readable.");

            var installerName = ReleaseAssets.InstallerName(info.RemoteVersion);
            pending = Path.Combine(staging, UpdateHelper.PendingName(installerName, Guid.NewGuid()));
            var hash = DownloadVerified(
                ReleaseAssets.InstallerUrl(info.RemoteVersion),
                ReleaseAssets.InstallerChecksumUrl(info.RemoteVersion),
                installerName,
                pending);
            request = new HelperRequest(HelperMode.RunInstaller, pending, dir, hash, Environment.ProcessId);
        }
        else
        {
            pending = Path.Combine(staging, UpdateHelper.PendingName(ExeFileName, Guid.NewGuid()));
            var hash = DownloadVerified(ExeUrl, ChecksumUrl, ExeFileName, pending);
            request = new HelperRequest(HelperMode.ReplaceExe, pending, exe, hash, Environment.ProcessId);
        }

        var helper = Path.Combine(staging, UpdateHelper.HelperFileName(Guid.NewGuid()));
        try
        {
            // Byte-for-byte copy of the running exe, so the helper keeps the Authenticode signature.
            var self = Environment.ProcessPath;
            File.Copy(string.IsNullOrEmpty(self) || LooksLikeSingleFileExtractPath(self) ? exe : self, helper, overwrite: false);
            StartProcess(helper, UpdateHelper.BuildArguments(request), Path.GetDirectoryName(helper)!, showWindow: false);
        }
        catch
        {
            TryDelete(helper);
            TryDelete(pending);
            throw;
        }
    }

    /// <summary>
    /// Runs the update helper when the process was started with --apply-update or
    /// --apply-installer-update. Called first thing at startup, before any UI. Returns false otherwise.
    /// </summary>
    public static bool TryRunHelper(string[] args)
    {
        if (!UpdateHelper.IsHelperSwitch(args))
            return false;

        var helperPath = Environment.ProcessPath ?? "";
        HelperRequest? request = null;
        try
        {
            request = UpdateHelper.Parse(args);
            WaitForParent(request.ParentPid);
            UpdateHelper.VerifyFile(request.Pending, request.Sha256);
            AuthenticodeVerifier.Verify(request.Pending);
            if (request.Mode == HelperMode.ReplaceExe)
                UpdateHelper.ReplaceTarget(request.Pending, request.Target, RealUpdateFileSystem.Instance, Thread.Sleep);
            else
                RunInstaller(request);

            if (!File.Exists(request.TargetExe))
                throw new InvalidOperationException("The updated executable is missing.");
            TryDelete(request.ErrorFile);
        }
        catch (Exception ex)
        {
            if (request is not null)
            {
                try { File.WriteAllText(request.ErrorFile, "Update failed: " + ex.Message); }
                catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException) { /* best effort */ }
            }
        }
        finally
        {
            if (request is not null)
                TryDelete(request.Pending);
        }

        if (request is not null && File.Exists(request.TargetExe))
        {
            try
            {
                StartProcess(request.TargetExe, [UpdateHelper.CleanupSwitch, helperPath],
                    Path.GetDirectoryName(request.TargetExe)!, showWindow: true);
            }
            catch (Exception ex3) when (ex3 is System.ComponentModel.Win32Exception or InvalidOperationException) { /* the user can start the app again */ }
        }

        return true;
    }

    /// <summary>--cleanup-update-helper: delete the helper that relaunched us, never our own exe.</summary>
    public static void BeginHelperCleanup(string[] args)
    {
        if (!UpdateHelper.TryGetCleanupTarget(args, Environment.ProcessPath ?? "", out var helperPath))
            return;

        var cleanup = new Thread(() =>
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    File.Delete(helperPath);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(250);
                }
            }
        })
        {
            IsBackground = true,
            Name = "Update helper cleanup",
        };
        cleanup.Start();
    }

    private static void WaitForParent(int parentPid)
    {
        try
        {
            using var parent = Process.GetProcessById(parentPid);
            parent.WaitForExit();
        }
        catch (ArgumentException)
        {
            // The app already exited before the helper looked for it.
        }
    }

    private static void RunInstaller(HelperRequest request)
    {
        var setup = new ProcessStartInfo
        {
            FileName = request.Pending,
            Arguments = UpdateHelper.InstallerArguments(request.Target),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(request.Pending)!,
        };
        using var process = Process.Start(setup)
            ?? throw new InvalidOperationException("Could not start the installer.");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The installer exited with code {process.ExitCode}.");
    }

    private static void StartProcess(string fileName, IEnumerable<string> arguments, string workingDirectory, bool showWindow)
    {
        var start = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = !showWindow,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Could not start the update helper.");
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { /* best effort */ }
    }
}
