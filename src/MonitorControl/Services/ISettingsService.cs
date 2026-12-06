using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// アプリケーション設定の読み込みおよび保存を行うサービスインターフェースです。
/// </summary>
public interface ISettingsService
{
    /// <summary>現在の設定を取得します。</summary>
    AppSettings Current { get; }

    /// <summary>指定モニターの設定を取得します（未登録の場合は新規作成して登録します）。</summary>
    MonitorSettings GetOrCreateMonitorSettings(string monitorId);

    /// <summary>設定をストレージへ非同期保存します。</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);
}
