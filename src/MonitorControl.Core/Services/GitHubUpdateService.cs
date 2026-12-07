using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MonitorControl.Services;

/// <summary>
/// GitHub Releases API を利用して最新バージョンの確認と自己更新を行うサービスです。
/// </summary>
public sealed class GitHubUpdateService : IUpdateService, IDisposable
{
    private const string LatestReleaseApiUrl =
        "https://api.github.com/repos/harunyan/MonitorControl/releases/latest";

    private readonly HttpClient _httpClient;
    private bool _disposed;

    /// <summary>
    /// GitHubUpdateService を初期化します。
    /// </summary>
    public GitHubUpdateService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("MonitorControl", AppVersionProvider.GetVersion()));
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <inheritdoc />
    public async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        try
        {
            using var response = await _httpClient.GetAsync(LatestReleaseApiUrl, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = doc.RootElement;

            var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            var releaseUrl = root.TryGetProperty("html_url", out var htmlProp) ? htmlProp.GetString() : null;

            if (string.IsNullOrWhiteSpace(tagName) || !TryParseVersion(tagName, out var latestVersion))
            {
                return null;
            }

            if (!TryParseVersion(AppVersionProvider.GetVersion(), out var currentVersion)
                || latestVersion <= currentVersion)
            {
                return null;
            }

            var downloadUrl = FindZipAssetUrl(root);
            if (string.IsNullOrWhiteSpace(downloadUrl))
            {
                return null;
            }

            return new UpdateInfo(
                latestVersion,
                tagName,
                downloadUrl,
                releaseUrl ?? "https://github.com/harunyan/MonitorControl/releases");
        }
        catch
        {
            // オフライン時やネットワーク一時障害時は静かにスキップする
            return null;
        }
    }

    /// <inheritdoc />
    public async Task ApplyUpdateAndRestartAsync(
        UpdateInfo updateInfo,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var currentExePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExePath)
            || !string.Equals(Path.GetFileName(currentExePath), "MonitorControl.exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("更新対象はビルド済みの MonitorControl.exe のみ対応しています。");
        }

        var installDir = Path.GetDirectoryName(currentExePath)
            ?? throw new InvalidOperationException("インストール先フォルダを特定できませんでした。");

        var workRoot = Path.Combine(Path.GetTempPath(), "MonitorControlUpdate", SanitizeFileName(updateInfo.TagName));
        var zipPath = Path.Combine(workRoot, "update.zip");
        var extractDir = Path.Combine(workRoot, "extracted");

        if (Directory.Exists(workRoot))
        {
            Directory.Delete(workRoot, recursive: true);
        }
        Directory.CreateDirectory(extractDir);

        progress?.Report(LocalizationService.Current.Format("UpdateDownloading", updateInfo.TagName.TrimStart('v', 'V')));
        using (var response = await _httpClient.GetAsync(updateInfo.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var fileStream = File.Create(zipPath);
            await sourceStream.CopyToAsync(fileStream, cancellationToken).ConfigureAwait(false);
        }

        progress?.Report(LocalizationService.Current["UpdateExtracting"]);
        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);

        var extractedExe = Directory.EnumerateFiles(extractDir, "MonitorControl.exe", SearchOption.AllDirectories)
            .FirstOrDefault();
        if (extractedExe is null)
        {
            throw new InvalidDataException("更新パッケージ内に MonitorControl.exe が見つかりませんでした。");
        }

        var sourceDir = Path.GetDirectoryName(extractedExe)!;
        var scriptPath = Path.Combine(workRoot, "apply_update.ps1");
        var scriptContent = BuildUpdaterScript(Environment.ProcessId, sourceDir, installDir, currentExePath, workRoot);
        await File.WriteAllTextAsync(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken).ConfigureAwait(false);

        progress?.Report(LocalizationService.Current["UpdateRestarting"]);
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        Process.Start(psi);
    }

    private static string? FindZipAssetUrl(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string? fallbackZip = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            var url = asset.TryGetProperty("browser_download_url", out var urlProp) ? urlProp.GetString() : null;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)
                || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            fallbackZip ??= url;
        }

        return fallbackZip;
    }

    private static bool TryParseVersion(string text, out Version version)
    {
        var normalized = text.Trim().TrimStart('v', 'V');
        var dashIndex = normalized.IndexOf('-', StringComparison.Ordinal);
        if (dashIndex >= 0)
        {
            normalized = normalized[..dashIndex];
        }

        return Version.TryParse(normalized, out version!);
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            sb.Append(invalid.Contains(ch) ? '_' : ch);
        }

        return sb.ToString();
    }

    private static string BuildUpdaterScript(
        int targetPid,
        string sourceDir,
        string installDir,
        string exePath,
        string workRoot)
    {
        static string EscapePs(string s) => s.Replace("'", "''", StringComparison.Ordinal);

        return $$"""
            $ErrorActionPreference = 'Stop'
            try {
                Wait-Process -Id {{targetPid}} -Timeout 15 -ErrorAction SilentlyContinue
            } catch { }
            Start-Sleep -Milliseconds 400
            Copy-Item -Path '{{EscapePs(sourceDir)}}\*' -Destination '{{EscapePs(installDir)}}' -Recurse -Force
            Start-Process -FilePath '{{EscapePs(exePath)}}'
            try {
                Remove-Item -Path '{{EscapePs(workRoot)}}' -Recurse -Force -ErrorAction SilentlyContinue
            } catch { }
            """;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
    }
}
