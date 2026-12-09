using System.IO;
using Microsoft.Win32;

namespace MonitorControl.Services;

/// <summary>
/// レジストリ（HKCU\Software\Microsoft\Windows\CurrentVersion\Run および StartupApproved）を用いて
/// Windows サインイン時の自動起動（--minimized トレイ常駐起動）を管理するサービスです。
/// </summary>
public sealed class RegistryStartupService : IStartupService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedRunPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string AppValueName = "MonitorControl";

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            var value = key?.GetValue(AppValueName) as string;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            // 登録された実行ファイルが実在しない場合（移動・削除後）は無効とみなす
            var registeredPath = ExtractExecutablePath(value);
            if (string.IsNullOrWhiteSpace(registeredPath) || !File.Exists(registeredPath))
            {
                return false;
            }

            // タスクマネージャーや Windows 設定で無効化（StartupApproved 先頭バイト != 0x02/0x06 等、0x03=無効）されていないか確認する
            using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunPath, writable: false);
            if (approvedKey?.GetValue(AppValueName) is byte[] statusBytes
                && statusBytes.Length > 0
                && IsStartupDisabledFlag(statusBytes[0]))
            {
                return false;
            }

            return true;
        }
    }

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunRegistryPath, writable: true);

        if (!enabled)
        {
            key.DeleteValue(AppValueName, throwOnMissingValue: false);
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            throw new InvalidOperationException("実行ファイルのパスを取得できませんでした。");
        }

        // 自動起動時はメインウィンドウを開かず直接タスクトレイに常駐させる
        key.SetValue(AppValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);

        // Windows 側のスタートアップ無効化フラグが残っている場合は有効状態へ戻す
        using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunPath, writable: true);
        if (approvedKey is not null)
        {
            approvedKey.DeleteValue(AppValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>
    /// 起動時に自動起動が有効な場合、登録パスが現在の実行ファイルと異なれば最新パスへ同期します。
    /// </summary>
    public void SyncRegisteredPathIfEnabled()
    {
        if (!IsEnabled)
        {
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
        var value = key?.GetValue(AppValueName) as string;
        var registeredPath = ExtractExecutablePath(value);
        if (!string.Equals(registeredPath, exePath, StringComparison.OrdinalIgnoreCase))
        {
            SetEnabled(true);
        }
    }

    private static bool IsStartupDisabledFlag(byte firstByte)
    {
        // Windows の StartupApproved では 0x02 / 0x06（偶数）が有効、0x03 / 0x07（奇数）が無効を表す
        return (firstByte & 0x01) != 0;
    }

    private static string? ExtractExecutablePath(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var trimmed = commandLine.Trim();
        if (trimmed.StartsWith('"'))
        {
            var endQuote = trimmed.IndexOf('"', 1);
            return endQuote > 1 ? trimmed[1..endQuote] : null;
        }

        var spaceIndex = trimmed.IndexOf(' ');
        return spaceIndex > 0 ? trimmed[..spaceIndex] : trimmed;
    }
}
