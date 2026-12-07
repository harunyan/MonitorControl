namespace MonitorControl.Models;

/// <summary>
/// DDC/CI で使用する代表的な VCP (Virtual Control Panel) コード定数です。
/// </summary>
public static class VcpCode
{
    /// <summary>輝度 (Luminance / Brightness)</summary>
    public const byte Brightness = 0x10;

    /// <summary>コントラスト (Contrast)</summary>
    public const byte Contrast = 0x12;

    /// <summary>入力ソース選択 (Input Source)</summary>
    public const byte InputSource = 0x60;

    /// <summary>スピーカー音量 (Audio Speaker Volume)</summary>
    public const byte AudioVolume = 0x62;

    /// <summary>音声ミュート (Audio Mute)</summary>
    public const byte AudioMute = 0x8D;

    /// <summary>電源モード (Power Mode)</summary>
    public const byte PowerMode = 0xD6;
}
