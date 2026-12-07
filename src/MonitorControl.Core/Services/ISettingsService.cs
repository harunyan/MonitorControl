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

    /// <summary>旧 ID 形式（\\.\DISPLAYx#0）の設定が残っている場合、新しい EDID ID へ引き継ぎます。</summary>
    void MigrateMonitorSettingsIfNeeded(string legacyMonitorId, string newMonitorId);

    /// <summary>設定をストレージへ非同期保存します。</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);

    /// <summary>設定をストレージへ同期保存します（ウィンドウ終了時用）。</summary>
    void Save();
}
