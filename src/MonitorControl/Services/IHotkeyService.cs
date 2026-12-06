using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// ホットキー一括登録の結果を表します。
/// </summary>
/// <param name="RegisteredCount">登録に成功した件数。</param>
/// <param name="FailedBindings">他アプリとの衝突などで登録に失敗したバインディング一覧。</param>
public sealed record HotkeyRegistrationResult(
    int RegisteredCount,
    IReadOnlyList<HotkeyBinding> FailedBindings);

/// <summary>
/// Win32 RegisterHotKey を用いたグローバルキーボードショートカット管理サービスです。
/// </summary>
public interface IHotkeyService : IDisposable
{
    /// <summary>
    /// 登録済みホットキーが押下された際に発生します。
    /// </summary>
    event EventHandler<HotkeyBinding>? HotkeyTriggered;

    /// <summary>
    /// 既存の登録を解除したうえで、指定されたバインディング一覧をシステムへ登録します。
    /// </summary>
    HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings);

    /// <summary>
    /// すべてのホットキー登録を解除します。
    /// </summary>
    void UnregisterAll();
}
