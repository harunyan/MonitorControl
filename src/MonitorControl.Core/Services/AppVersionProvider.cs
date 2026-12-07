using System.Reflection;

namespace MonitorControl.Services;

/// <summary>
/// アプリケーションのバージョン情報を取得するプロバイダーです。
/// バージョン番号はリポジトリルートの Directory.Build.props で一元管理されます。
/// </summary>
public static class AppVersionProvider
{
    /// <summary>
    /// 現在のアプリケーションバージョン文字列を取得します。
    /// </summary>
    public static string GetVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informationalVersion))
        {
            // SourceLink 等で "+commitHash" が付与された場合は表示用に切り詰める
            var plusIndex = informationalVersion.IndexOf('+', StringComparison.Ordinal);
            return plusIndex >= 0 ? informationalVersion[..plusIndex] : informationalVersion;
        }

        return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }
}
