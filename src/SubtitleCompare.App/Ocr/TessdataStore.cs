using System.IO;
using System.Net.Http;
using SubtitleCompare.Core.Diagnostics;
using SubtitleCompare.Core.Ocr;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.App.Ocr;

/// <summary>
/// Downloads Tesseract LSTM <c>traineddata</c> from a pinned commit into
/// <c>%LOCALAPPDATA%\SubtitleCompare\tessdata</c> on first use and verifies its
/// SHA-256 against <see cref="TessdataChecksums"/> (fail closed).
/// </summary>
internal static class TessdataStore
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static string AppDataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SubtitleCompare");

    public static string TessdataDirectory => Path.Combine(AppDataRoot, "tessdata");

    /// <summary>Parent of the tessdata folder — what <c>TesseractEngine</c> expects.</summary>
    public static string DataPrefix => AppDataRoot;

    public static async Task<string> EnsureLanguageAsync(
        string language,
        IProgress<string>? status,
        CancellationToken cancellationToken)
    {
        language = string.IsNullOrWhiteSpace(language) ? TessLanguage.Default : language.Trim();
        Directory.CreateDirectory(TessdataDirectory);

        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (HasLanguage(language))
            {
                DebugLog.Info($"tessdata {language} already present ({new FileInfo(LanguagePath(language)).Length} bytes)");
                return language;
            }

            if (TessdataChecksums.TryGetExpectedSha256(language, out _))
            {
                status?.Report(LoadSteps.DownloadingOcrData(TessLanguage.DisplayName(language)));
                if (await TryDownloadAsync(language, cancellationToken).ConfigureAwait(false))
                    return language;
            }
            else
            {
                DebugLog.Error($"tessdata {language} has no pinned SHA-256 checksum; refusing unverified download");
            }

            if (!string.Equals(language, TessLanguage.Default, StringComparison.OrdinalIgnoreCase))
            {
                if (HasLanguage(TessLanguage.Default))
                    return TessLanguage.Default;

                status?.Report(LoadSteps.DownloadingOcrData("English"));
                if (await TryDownloadAsync(TessLanguage.Default, cancellationToken).ConfigureAwait(false))
                    return TessLanguage.Default;
            }

            throw new InvalidOperationException(
                "Could not download verified OCR language data. Check your internet connection and try again.");
        }
        finally
        {
            Gate.Release();
        }
    }

    public static bool HasLanguage(string language)
    {
        var path = LanguagePath(language);
        return File.Exists(path)
            && new FileInfo(path).Length > 50_000
            && TessdataChecksums.VerifyFile(path, language);
    }

    internal static string LanguagePath(string language) =>
        Path.Combine(TessdataDirectory, language + ".traineddata");

    private static async Task<bool> TryDownloadAsync(string language, CancellationToken cancellationToken)
    {
        if (!TessdataChecksums.TryGetExpectedSha256(language, out _))
        {
            DebugLog.Error($"tessdata download refused for unpinned language {language}");
            return false;
        }

        var dest = LanguagePath(language);
        var tmp = dest + ".tmp";
        try
        {
            var url = TessdataChecksums.DownloadBase + language + ".traineddata";
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                DebugLog.Error($"tessdata download failed for {language} (HTTP {(int)response.StatusCode})");
                return false;
            }

            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var output = File.Create(tmp))
            {
                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
            }

            if (!File.Exists(tmp) || new FileInfo(tmp).Length < 50_000)
            {
                TryDelete(tmp);
                DebugLog.Error($"tessdata download failed for {language} (file too small)");
                return false;
            }

            if (!TessdataChecksums.VerifyFile(tmp, language))
            {
                TryDelete(tmp);
                DebugLog.Error($"tessdata download failed SHA-256 verification for {language}");
                return false;
            }

            File.Move(tmp, dest, overwrite: true);
            DebugLog.Info($"downloaded verified tessdata {language} ({new FileInfo(dest).Length} bytes)");
            return true;
        }
        catch (OperationCanceledException)
        {
            TryDelete(tmp);
            throw;
        }
        catch (Exception ex)
        {
            TryDelete(tmp);
            DebugLog.Error($"tessdata download failed for {language}", ex);
            return false;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromMinutes(2),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SubtitleCompare");
        return client;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }
}
