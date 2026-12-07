namespace MonitorControl.Services;

/// <summary>
/// 利用可能なアプリケーション更新情報を表します。
/// </summary>
/// <param name="LatestVersion">最新バージョン。</param>
/// <param name="TagName">リリースタグ名（例: 0.4.0）。</param>
/// <param name="DownloadUrl">win-x64 ZIP アセットのダウンロード URL。</param>
/// <param name="ReleaseUrl">GitHub Release ページの URL。</param>
public sealed record UpdateInfo(
    Version LatestVersion,
    string TagName,
    string DownloadUrl,
    string ReleaseUrl);

/// <summary>
/// アプリケーションの更新確認および自己更新を行うサービスインターフェースです。
/// </summary>
public interface IUpdateService
{
    /// <summary>
    /// GitHub Releases を確認し、現在より新しいバージョンが存在する場合は更新情報を返します。
    /// </summary>
    Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定された更新パッケージをダウンロード・展開し、アプリ終了後に差し替え＆再起動するスクリプトを開始します。
    /// </summary>
    Task ApplyUpdateAndRestartAsync(
        UpdateInfo updateInfo,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
}
