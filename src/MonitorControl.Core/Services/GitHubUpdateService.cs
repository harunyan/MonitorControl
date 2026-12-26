using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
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
    private readonly Func<bool> _isWindowsDesktopRuntimeInstalled;
    private bool _disposed;

    /// <summary>
    /// GitHubUpdateService を初期化します。
    /// </summary>
    public GitHubUpdateService()
        : this(new HttpClientHandler())
    {
    }

    /// <summary>
    /// テスト用 HTTP ハンドラおよびランタイム判定デリゲートを指定して GitHubUpdateService を初期化します。
    /// </summary>
    internal GitHubUpdateService(
        HttpMessageHandler messageHandler,
        Func<bool>? isWindowsDesktopRuntimeInstalled = null)
    {
        _isWindowsDesktopRuntimeInstalled = isWindowsDesktopRuntimeInstalled ?? IsWindowsDesktopRuntime10Installed;
        _httpClient = new HttpClient(messageHandler)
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

            var downloadUrl = FindZipAssetUrl(root, _isWindowsDesktopRuntimeInstalled());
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

        if (OperatingSystem.IsMacOS())
        {
            await ApplyMacUpdateAndRestartAsync(updateInfo, progress, cancellationToken).ConfigureAwait(false);
            return;
        }

        var currentExePath = Environment.ProcessPath;
        var currentFileName = Path.GetFileName(currentExePath);
        if (string.IsNullOrWhiteSpace(currentExePath)
            || (!string.Equals(currentFileName, "MonitorControl.exe", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(currentFileName, "MoniCon.exe", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("更新対象はビルド済みの MonitorControl.exe または MoniCon.exe のみ対応しています。");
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

        await DownloadUpdateZipAsync(updateInfo, zipPath, progress, cancellationToken).ConfigureAwait(false);

        progress?.Report(LocalizationService.Current["UpdateExtracting"]);
        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);

        var extractedExe = Directory.EnumerateFiles(extractDir, "MoniCon.exe", SearchOption.AllDirectories).FirstOrDefault()
            ?? Directory.EnumerateFiles(extractDir, "MonitorControl.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (extractedExe is null)
        {
            throw new InvalidDataException("更新パッケージ内に MoniCon.exe または MonitorControl.exe が見つかりませんでした。");
        }

        var sourceDir = Path.GetDirectoryName(extractedExe)!;
        var targetExePath = Path.Combine(installDir, Path.GetFileName(extractedExe));
        var legacyExePath = !string.Equals(currentExePath, targetExePath, StringComparison.OrdinalIgnoreCase)
            ? currentExePath
            : null;
        var scriptPath = Path.Combine(workRoot, "apply_update.ps1");
        var scriptContent = BuildWindowsUpdaterScript(Environment.ProcessId, sourceDir, installDir, targetExePath, workRoot, legacyExePath);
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

    private async Task ApplyMacUpdateAndRestartAsync(
        UpdateInfo updateInfo,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var currentProcessPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentProcessPath)
            || string.Equals(Path.GetFileNameWithoutExtension(currentProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("更新対象はビルド済みの MoniCon.app / MonitorControl.app または単一実行ファイルのみ対応しています。");
        }

        var targetAppBundle = TryResolveMacAppBundlePath(currentProcessPath);
        var workRoot = Path.Combine(Path.GetTempPath(), "MonitorControlUpdate", SanitizeFileName(updateInfo.TagName));
        var zipPath = Path.Combine(workRoot, "update.zip");
        var extractDir = Path.Combine(workRoot, "extracted");

        if (Directory.Exists(workRoot))
        {
            Directory.Delete(workRoot, recursive: true);
        }
        Directory.CreateDirectory(extractDir);

        await DownloadUpdateZipAsync(updateInfo, zipPath, progress, cancellationToken).ConfigureAwait(false);

        progress?.Report(LocalizationService.Current["UpdateExtracting"]);
        await ExtractZipWithDittoAsync(zipPath, extractDir, cancellationToken).ConfigureAwait(false);

        string scriptContent;
        if (!string.IsNullOrWhiteSpace(targetAppBundle))
        {
            var extractedApp = Directory.EnumerateDirectories(extractDir, "*.app", SearchOption.AllDirectories)
                .FirstOrDefault();
            if (extractedApp is not null)
            {
                // 旧 MonitorControl.app から新 MoniCon.app へバンドル名が変わった場合も自動で移行する
                var parentDir = Path.GetDirectoryName(targetAppBundle);
                var desiredTargetApp = !string.IsNullOrWhiteSpace(parentDir)
                    ? Path.Combine(parentDir, Path.GetFileName(extractedApp))
                    : targetAppBundle;
                var legacyApp = !string.Equals(targetAppBundle, desiredTargetApp, StringComparison.OrdinalIgnoreCase)
                    ? targetAppBundle
                    : null;

                scriptContent = BuildMacAppUpdaterScript(
                    Environment.ProcessId,
                    extractedApp,
                    desiredTargetApp,
                    workRoot,
                    legacyApp);
            }
            else
            {
                var extractedBinary = FindMacBinary(extractDir)
                    ?? throw new InvalidDataException("更新パッケージ内に MoniCon.app または実行ファイルが見つかりませんでした。");
                scriptContent = BuildMacBinaryUpdaterScript(
                    Environment.ProcessId,
                    extractedBinary,
                    currentProcessPath,
                    targetAppBundle,
                    workRoot);
            }
        }
        else
        {
            var extractedBinary = FindMacBinary(extractDir)
                ?? throw new InvalidDataException("更新パッケージ内に macOS 用実行ファイルが見つかりませんでした。");
            scriptContent = BuildMacBinaryUpdaterScript(
                Environment.ProcessId,
                extractedBinary,
                currentProcessPath,
                null,
                workRoot);
        }

        var scriptPath = Path.Combine(workRoot, "apply_update.sh");
        await File.WriteAllTextAsync(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken)
            .ConfigureAwait(false);

        progress?.Report(LocalizationService.Current["UpdateRestarting"]);
        var psi = new ProcessStartInfo
        {
            FileName = "/bin/bash",
            Arguments = $"\"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        Process.Start(psi);
    }

    private async Task DownloadUpdateZipAsync(
        UpdateInfo updateInfo,
        string zipPath,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        progress?.Report(LocalizationService.Current.Format("UpdateDownloading", updateInfo.TagName.TrimStart('v', 'V')));
        using var response = await _httpClient.GetAsync(updateInfo.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var fileStream = File.Create(zipPath);
        await sourceStream.CopyToAsync(fileStream, cancellationToken).ConfigureAwait(false);
    }

    private static async Task ExtractZipWithDittoAsync(
        string zipPath,
        string extractDir,
        CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/ditto",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-xk");
        psi.ArgumentList.Add(zipPath);
        psi.ArgumentList.Add(extractDir);

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("ditto プロセスの起動に失敗しました。");
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"更新パッケージの展開に失敗しました (exit={process.ExitCode})。");
        }
    }

    internal static string? TryResolveMacAppBundlePath(string executablePath)
    {
        // *.app/Contents/MacOS/<Executable> 構造を辿って .app バンドルルートを特定する
        var macOsDir = Path.GetDirectoryName(executablePath);
        var contentsDir = macOsDir is not null ? Path.GetDirectoryName(macOsDir) : null;
        var appDir = contentsDir is not null ? Path.GetDirectoryName(contentsDir) : null;

        if (!string.IsNullOrWhiteSpace(macOsDir)
            && !string.IsNullOrWhiteSpace(contentsDir)
            && !string.IsNullOrWhiteSpace(appDir)
            && string.Equals(Path.GetFileName(macOsDir), "MacOS", StringComparison.Ordinal)
            && string.Equals(Path.GetFileName(contentsDir), "Contents", StringComparison.Ordinal)
            && appDir.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
        {
            return appDir;
        }

        return null;
    }

    internal static string? FindMacBinary(string extractDir)
    {
        return Directory.EnumerateFiles(extractDir, "MoniCon", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(extractDir, "MonitorControl", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(extractDir, "MonitorControl.Mac", SearchOption.AllDirectories))
            .FirstOrDefault();
    }

    private static string? FindZipAssetUrl(JsonElement root, bool preferFrameworkDependent)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        if (OperatingSystem.IsMacOS())
        {
            return FindMacZipAssetUrl(assets);
        }

        return FindWindowsZipAssetUrl(assets, preferFrameworkDependent);
    }

    internal static string? FindWindowsZipAssetUrl(JsonElement assets, bool preferFrameworkDependent)
    {
        string? fdZip = null;
        string? selfContainedZip = null;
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

            if (name.Contains("osx-", StringComparison.OrdinalIgnoreCase)
                || name.Contains("mac", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var isFrameworkDependent = name.EndsWith("-fd.zip", StringComparison.OrdinalIgnoreCase);
            if (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
            {
                if (isFrameworkDependent)
                {
                    fdZip ??= url;
                }
                else
                {
                    selfContainedZip ??= url;
                }
            }
            else if (!isFrameworkDependent)
            {
                fallbackZip ??= url;
            }
        }

        if (preferFrameworkDependent)
        {
            return fdZip ?? selfContainedZip ?? fallbackZip;
        }

        return selfContainedZip ?? fallbackZip ?? fdZip;
    }

    internal static bool IsWindowsDesktopRuntime10Installed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var candidates = new[]
        {
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            Environment.GetEnvironmentVariable("ProgramW6432") is { Length: > 0 } pw64
                ? Path.Combine(pw64, "dotnet")
                : null,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet")
        };

        foreach (var root in candidates.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (IsWindowsDesktopRuntimeInstalled(root, 10))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsWindowsDesktopRuntimeInstalled(string? dotnetRoot, int majorVersion)
    {
        if (string.IsNullOrWhiteSpace(dotnetRoot))
        {
            return false;
        }

        var desktopAppDir = Path.Combine(dotnetRoot, "shared", "Microsoft.WindowsDesktop.App");
        var hostFxrDir = Path.Combine(dotnetRoot, "host", "fxr");
        if (!Directory.Exists(desktopAppDir) || !Directory.Exists(hostFxrDir))
        {
            return false;
        }

        var prefix = $"{majorVersion}.";
        var hasDesktopRuntime = Directory.EnumerateDirectories(desktopAppDir)
            .Any(dir => Path.GetFileName(dir).StartsWith(prefix, StringComparison.Ordinal));
        var hasHostFxr = Directory.EnumerateDirectories(hostFxrDir)
            .Any(dir => Path.GetFileName(dir).StartsWith(prefix, StringComparison.Ordinal));

        return hasDesktopRuntime && hasHostFxr;
    }

    internal static string? FindMacZipAssetUrl(JsonElement assets)
    {
        var preferredRid = RuntimeInformation.ProcessArchitecture == Architecture.Arm64
            ? "osx-arm64"
            : "osx-x64";

        string? genericMacZip = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            var url = asset.TryGetProperty("browser_download_url", out var urlProp) ? urlProp.GetString() : null;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)
                || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.Contains(preferredRid, StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            if (name.Contains("osx-", StringComparison.OrdinalIgnoreCase)
                || name.Contains("mac", StringComparison.OrdinalIgnoreCase))
            {
                genericMacZip ??= url;
            }
        }

        return genericMacZip;
    }

    internal static bool TryParseVersion(string text, out Version version)
    {
        var normalized = text.Trim().TrimStart('v', 'V');
        var dashIndex = normalized.IndexOf('-', StringComparison.Ordinal);
        if (dashIndex >= 0)
        {
            normalized = normalized[..dashIndex];
        }

        return Version.TryParse(normalized, out version!);
    }

    internal static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            sb.Append(invalid.Contains(ch) ? '_' : ch);
        }

        return sb.ToString();
    }

    internal static string BuildWindowsUpdaterScript(
        int targetPid,
        string sourceDir,
        string installDir,
        string exePath,
        string workRoot,
        string? legacyExePath = null)
    {
        static string EscapePs(string s) => s.Replace("'", "''", StringComparison.Ordinal);

        var removeLegacyLine = !string.IsNullOrWhiteSpace(legacyExePath)
            ? $"Remove-Item -Path '{EscapePs(legacyExePath)}' -Force -ErrorAction SilentlyContinue\n"
            : string.Empty;

        return $$"""
            $ErrorActionPreference = 'Stop'
            try {
                Wait-Process -Id {{targetPid}} -Timeout 15 -ErrorAction SilentlyContinue
            } catch { }
            Start-Sleep -Milliseconds 400
            Copy-Item -Path '{{EscapePs(sourceDir)}}\*' -Destination '{{EscapePs(installDir)}}' -Recurse -Force
            {{removeLegacyLine}}Start-Process -FilePath '{{EscapePs(exePath)}}'
            try {
                Remove-Item -Path '{{EscapePs(workRoot)}}' -Recurse -Force -ErrorAction SilentlyContinue
            } catch { }
            """;
    }

    private static string EscapeBashSingleQuoted(string value)
        => value.Replace("'", "'\"'\"'", StringComparison.Ordinal);

    internal static string BuildMacAppUpdaterScript(
        int targetPid,
        string sourceApp,
        string targetApp,
        string workRoot,
        string? legacyApp = null)
    {
        var sApp = EscapeBashSingleQuoted(sourceApp);
        var tApp = EscapeBashSingleQuoted(targetApp);
        var wRoot = EscapeBashSingleQuoted(workRoot);
        var removeLegacyLine = !string.IsNullOrWhiteSpace(legacyApp)
            ? $"rm -rf '{EscapeBashSingleQuoted(legacyApp)}'\n"
            : string.Empty;

        return $$"""
            #!/usr/bin/env bash
            set -e
            for _ in $(seq 1 30); do
                if ! kill -0 {{targetPid}} 2>/dev/null; then
                    break
                fi
                sleep 0.5
            done
            sleep 0.4
            rm -rf '{{tApp}}'
            /usr/bin/ditto '{{sApp}}' '{{tApp}}'
            {{removeLegacyLine}}/usr/bin/xattr -dr com.apple.quarantine '{{tApp}}' >/dev/null 2>&1 || true
            /usr/bin/open -n '{{tApp}}'
            rm -rf '{{wRoot}}' >/dev/null 2>&1 || true
            """;
    }

    internal static string BuildMacBinaryUpdaterScript(
        int targetPid,
        string sourceBinary,
        string targetBinary,
        string? targetAppBundle,
        string workRoot)
    {
        var sBin = EscapeBashSingleQuoted(sourceBinary);
        var tBin = EscapeBashSingleQuoted(targetBinary);
        var wRoot = EscapeBashSingleQuoted(workRoot);
        var launchTarget = !string.IsNullOrWhiteSpace(targetAppBundle)
            ? $"/usr/bin/open -n '{EscapeBashSingleQuoted(targetAppBundle)}'"
            : $"'{tBin}' >/dev/null 2>&1 &";

        return $$"""
            #!/usr/bin/env bash
            set -e
            for _ in $(seq 1 30); do
                if ! kill -0 {{targetPid}} 2>/dev/null; then
                    break
                fi
                sleep 0.5
            done
            sleep 0.4
            cp -f '{{sBin}}' '{{tBin}}'
            chmod +x '{{tBin}}'
            {{launchTarget}}
            rm -rf '{{wRoot}}' >/dev/null 2>&1 || true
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
