using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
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
/// Update: an installed copy (unins000.exe next to the exe) downloads the versioned installer from
/// the permanent v&lt;ver&gt; release and runs it silently into the same folder. A portable or old-style
/// copy swaps in latest/SubtitleCompare.exe. Every download is checked against its .sha256 and only
/// follows redirects to GitHub hosts.
/// </summary>
internal static class UpdateChecker
{
    private const string WorkerVersionUrl =
        "https://subtitlecompare-update-pings.dataspike.workers.dev/version.txt";
    private static readonly string VersionUrl = ReleaseAssets.LatestUrl(ReleaseAssets.VersionFileName);
    private static readonly string ExeUrl = ReleaseAssets.LatestUrl(ReleaseAssets.ExeName);
    private static readonly string ChecksumUrl = ReleaseAssets.LatestUrl(ReleaseAssets.ChecksumName(ReleaseAssets.ExeName));
    private const string ExeFileName = ReleaseAssets.ExeName;
    private const long MinExeBytes = 1_000_000;
    private const long MaxExeBytes = 1_000_000_000;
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

    private static HttpResponseMessage GetTrusted(string url, HashSet<string> hosts)
    {
        var current = new Uri(FreshUrl(url), UriKind.Absolute);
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

    private static string Sha256(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    /// <summary>Downloads <paramref name="url"/> to <paramref name="destination"/> and checks it against its .sha256.</summary>
    private static string DownloadVerified(string url, string checksumUrl, string checksumFileName, string destination)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                var expectedHash = ReadChecksum(checksumUrl, checksumFileName);
                DownloadFile(url, destination);
                if (new FileInfo(destination).Length < MinExeBytes)
                    throw new InvalidOperationException("Download failed.");
                if (string.Equals(Sha256(destination), expectedHash, StringComparison.OrdinalIgnoreCase))
                    return expectedHash;
            }
            catch
            {
                try { File.Delete(destination); } catch { /* best effort */ }
                if (attempt == 1)
                    throw;
            }

            try { File.Delete(destination); } catch { /* best effort */ }
        }

        throw new InvalidOperationException("The downloaded update failed its integrity check.");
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
        if (TryReadVersion(WorkerVersionUrl, out var remoteText, out var remote, out _)
            || TryReadVersion(VersionUrl, out remoteText, out remote, out var error))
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
        out string error)
    {
        remoteText = "";
        remote = new Version();
        error = "";
        try
        {
            using var response = GetTrusted(url, TrustedVersionHosts);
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
        if (InstallDetection.Detect(exe, File.Exists) == InstallKind.Installer)
            UpdateWithInstaller(exe, dir);
        else
            SwapExe(exe, dir);
    }

    /// <summary>Installed copy: run the versioned installer silently into the same folder.</summary>
    private static void UpdateWithInstaller(string exe, string dir)
    {
        var info = Check();
        if (!info.IsNewer)
            throw new InvalidOperationException(info.Error ?? "No newer version is available.");
        if (!ReleaseAssets.IsValidVersion(info.RemoteVersion))
            throw new InvalidOperationException("Latest version string was not readable.");

        var version = info.RemoteVersion;
        var installerName = ReleaseAssets.InstallerName(version);
        var work = Path.Combine(Path.GetTempPath(), $"SubtitleCompare-update-{Guid.NewGuid():N}");
        Directory.CreateDirectory(work);
        try
        {
            var installer = Path.Combine(work, installerName);
            var expectedHash = DownloadVerified(
                ReleaseAssets.InstallerUrl(version),
                ReleaseAssets.InstallerChecksumUrl(version),
                installerName,
                installer);

            const string scriptText = """
                $ErrorActionPreference = "Stop"
                $installer = $env:SUBTITLECOMPARE_UPDATE_INSTALLER
                $exe = $env:SUBTITLECOMPARE_UPDATE_EXE
                $expectedHash = $env:SUBTITLECOMPARE_UPDATE_SHA256
                $errorFile = $env:SUBTITLECOMPARE_UPDATE_ERROR
                $work = Split-Path -Parent $installer
                try {
                    $process = Get-Process -Id ([int]$env:SUBTITLECOMPARE_UPDATE_PID) -ErrorAction SilentlyContinue
                    if ($process) { $process.WaitForExit() }
                    if ((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $expectedHash) {
                        throw "The downloaded installer failed its integrity check."
                    }
                    $arguments = $env:SUBTITLECOMPARE_UPDATE_ARGS
                    $run = Start-Process -FilePath $installer -ArgumentList $arguments -Wait -PassThru
                    if ($run.ExitCode -ne 0) { throw "The installer exited with code $($run.ExitCode)." }
                    Remove-Item -LiteralPath $errorFile -Force -ErrorAction SilentlyContinue
                    Start-Process -FilePath $exe
                } catch {
                    "Update failed: $($_.Exception.Message)" | Set-Content -LiteralPath $errorFile
                    if (Test-Path -LiteralPath $exe) {
                        Start-Process -FilePath $exe
                    }
                } finally {
                    Set-Location -LiteralPath $env:TEMP
                    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
                }
                """;
            var script = Path.Combine(work, "update.ps1");
            WriteScript(script, scriptText);
            StartHelper(script, new Dictionary<string, string>
            {
                ["SUBTITLECOMPARE_UPDATE_INSTALLER"] = installer,
                ["SUBTITLECOMPARE_UPDATE_EXE"] = exe,
                ["SUBTITLECOMPARE_UPDATE_ARGS"] = InstallDetection.CommandLine(InstallDetection.SilentInstallArguments(dir)),
                ["SUBTITLECOMPARE_UPDATE_SHA256"] = expectedHash,
                ["SUBTITLECOMPARE_UPDATE_ERROR"] = Path.Combine(dir, "update-error.txt"),
            });
        }
        catch
        {
            try { Directory.Delete(work, recursive: true); } catch { /* best effort */ }
            throw;
        }
    }

    /// <summary>Portable or old-style copy: swap in latest/SubtitleCompare.exe.</summary>
    private static void SwapExe(string exe, string dir)
    {
        Directory.CreateDirectory(dir);
        var pending = Path.Combine(dir, $"{ExeFileName}.{Guid.NewGuid():N}.new");
        var expectedHash = DownloadVerified(ExeUrl, ChecksumUrl, ExeFileName, pending);

        var script = Path.Combine(dir, $".SubtitleCompare-update-{Guid.NewGuid():N}.ps1");
        const string scriptText = """
            $ErrorActionPreference = "Stop"
            $pending = $env:SUBTITLECOMPARE_UPDATE_PENDING
            $exe = $env:SUBTITLECOMPARE_UPDATE_EXE
            $expectedHash = $env:SUBTITLECOMPARE_UPDATE_SHA256
            $errorFile = $env:SUBTITLECOMPARE_UPDATE_ERROR
            try {
                $process = Get-Process -Id ([int]$env:SUBTITLECOMPARE_UPDATE_PID) -ErrorAction SilentlyContinue
                if ($process) { $process.WaitForExit() }
                if ((Get-FileHash -LiteralPath $pending -Algorithm SHA256).Hash -ne $expectedHash) {
                    throw "The downloaded update failed its integrity check."
                }
                for ($attempt = 0; $attempt -lt 8; $attempt++) {
                    try {
                        Move-Item -LiteralPath $pending -Destination $exe -Force
                        break
                    } catch {
                        if ($attempt -eq 7) { throw }
                        Start-Sleep -Seconds 1
                    }
                }
                if (-not (Test-Path -LiteralPath $exe) -or (Get-Item -LiteralPath $exe).Length -lt 1MB) {
                    throw "The updated executable is missing or too small."
                }
                Remove-Item -LiteralPath $errorFile -Force -ErrorAction SilentlyContinue
                Start-Process -FilePath $exe
            } catch {
                "Update failed: $($_.Exception.Message)" | Set-Content -LiteralPath $errorFile
                if (Test-Path -LiteralPath $exe) {
                    Start-Process -FilePath $exe
                }
            } finally {
                Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
            }
            """;
        try
        {
            WriteScript(script, scriptText);
            StartHelper(script, new Dictionary<string, string>
            {
                ["SUBTITLECOMPARE_UPDATE_PENDING"] = pending,
                ["SUBTITLECOMPARE_UPDATE_EXE"] = exe,
                ["SUBTITLECOMPARE_UPDATE_SHA256"] = expectedHash,
                ["SUBTITLECOMPARE_UPDATE_ERROR"] = Path.Combine(dir, "update-error.txt"),
            });
        }
        catch
        {
            try { File.Delete(script); } catch { /* best effort */ }
            try { File.Delete(pending); } catch { /* best effort */ }
            throw;
        }
    }

    private static void WriteScript(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.Write(text);
    }

    private static void StartHelper(string script, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-ExecutionPolicy");
        start.ArgumentList.Add("Bypass");
        start.ArgumentList.Add("-File");
        start.ArgumentList.Add(script);
        foreach (var (key, value) in environment)
            start.Environment[key] = value;
        start.Environment["SUBTITLECOMPARE_UPDATE_PID"] = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Process.Start(start) is null)
            throw new InvalidOperationException("Could not start the update helper.");
    }
}
