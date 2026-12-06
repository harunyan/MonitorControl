namespace MonitorControl.Models;

/// <summary>
/// 仮想デスクトップ座標系におけるモニターの位置およびサイズを表します。
/// </summary>
/// <param name="Left">左端の X 座標（物理ピクセル）。</param>
/// <param name="Top">上端の Y 座標（物理ピクセル）。</param>
/// <param name="Width">幅（物理ピクセル）。</param>
/// <param name="Height">高さ（物理ピクセル）。</param>
public readonly record struct MonitorBounds(int Left, int Top, int Width, int Height)
{
    /// <summary>右端の X 座標。</summary>
    public int Right => Left + Width;

    /// <summary>下端の Y 座標。</summary>
    public int Bottom => Top + Height;
}
