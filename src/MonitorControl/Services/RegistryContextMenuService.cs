using System.IO;
using Microsoft.Win32;

namespace MonitorControl.Services;

/// <summary>
/// レジストリ（HKCU\Software\Classes\Directory\Background\shell\MonitorControl）を用いて
/// デスクトップ・フォルダ背景の右クリックメニューに「MoniCon を開く」を登録・解除するサービスです。
/// </summary>
public sealed class RegistryContextMenuService : IContextMenuService
{
    private const string ShellKeyPath = @"Software\Classes\Directory\Background\shell\MonitorControl";
    private const string CommandSubKeyName = "command";
    private const string AtCursorArg = "--at-cursor";

    /// <inheritdoc />
    public bool IsSupported => true;

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            using var commandKey = Registry.CurrentUser.OpenSubKey($@"{ShellKeyPath}\{CommandSubKeyName}", writable: false);
            var commandLine = commandKey?.GetValue(null) as string;
            var registeredPath = ExtractExecutablePath(commandLine);
            return !string.IsNullOrWhiteSpace(registeredPath) && File.Exists(registeredPath);
        }
    }

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            Registry.CurrentUser.DeleteSubKeyTree(ShellKeyPath, throwOnMissingSubKey: false);
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            throw new InvalidOperationException("実行ファイルのパスを取得できませんでした。");
        }

        using var shellKey = Registry.CurrentUser.CreateSubKey(ShellKeyPath, writable: true);
        shellKey.SetValue(null, LocalizationService.Current["ContextMenuOpenTitle"], RegistryValueKind.String);
        shellKey.SetValue("Icon", $"\"{exePath}\",0", RegistryValueKind.String);

        using var commandKey = shellKey.CreateSubKey(CommandSubKeyName, writable: true);
        commandKey.SetValue(null, $"\"{exePath}\" {AtCursorArg}", RegistryValueKind.String);
    }

    /// <summary>
    /// 起動時や言語変更時に右クリックメニューが有効な場合、最新の実行ファイルパスおよび表示名へ同期します。
    /// </summary>
    public void SyncRegisteredEntryIfEnabled()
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

        using var shellKey = Registry.CurrentUser.OpenSubKey(ShellKeyPath, writable: false);
        var currentTitle = shellKey?.GetValue(null) as string;
        var currentIcon = shellKey?.GetValue("Icon") as string;

        using var commandKey = Registry.CurrentUser.OpenSubKey($@"{ShellKeyPath}\{CommandSubKeyName}", writable: false);
        var registeredPath = ExtractExecutablePath(commandKey?.GetValue(null) as string);

        var expectedTitle = LocalizationService.Current["ContextMenuOpenTitle"];
        var expectedIcon = $"\"{exePath}\",0";

        if (!string.Equals(registeredPath, exePath, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(currentTitle, expectedTitle, StringComparison.Ordinal)
            || !string.Equals(currentIcon, expectedIcon, StringComparison.OrdinalIgnoreCase))
        {
            SetEnabled(true);
        }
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

        var firstSpace = trimmed.IndexOf(' ');
        return firstSpace > 0 ? trimmed[..firstSpace] : trimmed;
    }
}
