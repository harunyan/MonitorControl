namespace MonitorControl.Models;

/// <summary>
/// DDC/CI の入力ソース (VCP 0x60) の選択肢を表します。
/// </summary>
/// <param name="Code">VCP 0x60 に設定する数値コード。</param>
/// <param name="Name">ユーザー向けの入力端子名。</param>
public sealed record InputSourceOption(uint Code, string Name)
{
    /// <summary>コード値を含めた表示用ラベル。</summary>
    public string DisplayLabel => $"{Name} (0x{Code:X2})";
}
