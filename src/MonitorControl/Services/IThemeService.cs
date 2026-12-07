using System.Windows;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// アプリケーションの表示テーマ（System / Light / Dark）を管理・適用するサービスインターフェースです。
/// </summary>
public interface IThemeService
{
    /// <summary>
    /// OS テーマ監視対象となるメインウィンドウを登録します。
    /// </summary>
    void AttachWindow(Window window);

    /// <summary>
    /// 指定されたテーマモードをアプリケーション全体へ即座に適用します。
    /// </summary>
    void ApplyTheme(AppThemeMode mode);
}
