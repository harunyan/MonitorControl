using CommunityToolkit.Mvvm.ComponentModel;
using MonitorControl.Models;

namespace MonitorControl.ViewModels;

/// <summary>
/// 個別の入力ソース (VCP 0x60) の表示名編集および選択状態を扱う ViewModel です。
/// </summary>
public sealed partial class InputSourceItemViewModel : ObservableObject
{
    private readonly Action _onDisplayChanged;

    [ObservableProperty]
    private string _customName;

    [ObservableProperty]
    private bool _isCurrent;

    [ObservableProperty]
    private bool _isDragging;

    /// <summary>
    /// InputSourceOption から InputSourceItemViewModel を生成します。
    /// </summary>
    public InputSourceItemViewModel(InputSourceOption option, bool isCurrent, Action onDisplayChanged)
    {
        Code = option.Code;
        DefaultName = option.Name;
        _customName = option.Name;
        _isCurrent = isCurrent;
        _onDisplayChanged = onDisplayChanged;
    }

    /// <summary>VCP 0x60 のコード値。</summary>
    public uint Code { get; }

    /// <summary>VESA 標準規格に基づく既定の入力名。</summary>
    public string DefaultName { get; }

    /// <summary>16 進数コード表記（例: 0x0F）。</summary>
    public string CodeHex => $"0x{Code:X2}";

    /// <summary>空文字の場合は既定名へフォールバックする有効表示名。</summary>
    public string EffectiveName => string.IsNullOrWhiteSpace(CustomName) ? DefaultName : CustomName.Trim();

    /// <summary>コード付きの完全表示ラベル。</summary>
    public string DisplayLabel => $"{EffectiveName} ({CodeHex})";

    partial void OnCustomNameChanged(string value)
    {
        OnPropertyChanged(nameof(EffectiveName));
        OnPropertyChanged(nameof(DisplayLabel));
        _onDisplayChanged();
    }
}
