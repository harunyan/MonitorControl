using System.Security;
using System.Text;

namespace MonitorControl.Services;

/// <summary>
/// macOS の LaunchAgents (~/Library/LaunchAgents) を用いてログイン時の自動起動を管理するサービスです。
/// </summary>
public sealed class MacStartupService : IStartupService
{
    private const string LaunchAgentLabel = "com.monitorcontrol.mac";
    private const string PlistFileName = $"{LaunchAgentLabel}.plist";

    private static string LaunchAgentsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library",
        "LaunchAgents");

    private static string PlistPath => Path.Combine(LaunchAgentsDirectory, PlistFileName);

    /// <inheritdoc />
    public bool IsEnabled => File.Exists(PlistPath);

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            if (File.Exists(PlistPath))
            {
                File.Delete(PlistPath);
            }

            return;
        }

        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException("実行ファイルのパスを取得できませんでした。");
        }

        Directory.CreateDirectory(LaunchAgentsDirectory);
        var escapedPath = SecurityElement.Escape(processPath) ?? processPath;
        var plistContent = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Label</key>
                <string>{LaunchAgentLabel}</string>
                <key>ProgramArguments</key>
                <array>
                    <string>{escapedPath}</string>
                    <string>--minimized</string>
                </array>
                <key>RunAtLoad</key>
                <true/>
                <key>KeepAlive</key>
                <false/>
            </dict>
            </plist>
            """;

        File.WriteAllText(PlistPath, plistContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>
    /// ログイン時自動起動が有効な場合、登録済みの実行ファイルパスが現在のパスと異なれば最新パスへ同期します。
    /// </summary>
    public void SyncRegisteredPathIfEnabled()
    {
        if (!IsEnabled)
        {
            return;
        }

        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            return;
        }

        try
        {
            var currentContent = File.ReadAllText(PlistPath);
            var escapedPath = SecurityElement.Escape(processPath) ?? processPath;
            if (!currentContent.Contains($"<string>{escapedPath}</string>", StringComparison.Ordinal))
            {
                SetEnabled(true);
            }
        }
        catch
        {
            // 読み込み失敗時は起動処理を妨げない
        }
    }
}
