using Microsoft.Win32;

namespace MonitorControl.Services;

/// <summary>
/// レジストリ（HKCU\Software\Microsoft\Windows\CurrentVersion\Run）を用いて
/// Windows サインイン時の自動起動（--minimized トレイ常駐起動）を管理するサービスです。
/// </summary>
public sealed class RegistryStartupService : IStartupService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "MonitorControl";

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            var value = key?.GetValue(AppValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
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
    }
}
