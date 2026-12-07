using CommunityToolkit.Mvvm.ComponentModel;
using MonitorControl.Models;

namespace MonitorControl.ViewModels;

/// <summary>
/// 登録済みグローバルショートカット 1 件分の表示および有効状態管理用 ViewModel です。
/// </summary>
public sealed partial class HotkeyItemViewModel : ObservableObject
{
    private readonly Action _onToggleChanged;

    [ObservableProperty]
    private bool _isEnabled;

    /// <summary>
    /// HotkeyBinding から HotkeyItemViewModel を生成します。
    /// </summary>
    public HotkeyItemViewModel(
        HotkeyBinding model,
        string targetDisplayName,
        string actionDisplayText,
        Action onToggleChanged)
    {
        Model = model;
        TargetDisplayName = targetDisplayName;
        ActionDisplayText = actionDisplayText;
        _isEnabled = model.IsEnabled;
        _onToggleChanged = onToggleChanged;
    }

    /// <summary>元の設定モデル。</summary>
    public HotkeyBinding Model { get; }

    /// <summary>ショートカットキー表記（例: Ctrl + Alt + Up）。</summary>
    public string KeyDisplayText => Model.KeyDisplayText;

    /// <summary>対象モニター名（または全モニター一括）。</summary>
    public string TargetDisplayName { get; }

    /// <summary>割り当てられたアクションの説明。</summary>
    public string ActionDisplayText { get; }

    partial void OnIsEnabledChanged(bool value)
    {
        Model.IsEnabled = value;
        _onToggleChanged();
    }
}
