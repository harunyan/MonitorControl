using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// 配置図キャンバス上でのモニター描画位置とサイズを表します。
/// </summary>
/// <param name="Left">キャンバス内の左端 X 座標。</param>
/// <param name="Top">キャンバス内の上端 Y 座標。</param>
/// <param name="Width">キャンバス内の描画幅。</param>
/// <param name="Height">キャンバス内の描画高さ。</param>
public readonly record struct CanvasRect(double Left, double Top, double Width, double Height);

/// <summary>
/// 仮想デスクトップ上のモニター配置をキャンバスサイズへ比例スケーリングする計算クラスです。
/// </summary>
public static class MonitorLayoutCalculator
{
    private const double DefaultPadding = 16.0;
    private const double TileGap = 4.0;

    /// <summary>
    /// すべてのモニター座標を指定されたキャンバス領域に収まるようにスケーリングして返します。
    /// </summary>
    public static IReadOnlyDictionary<string, CanvasRect> CalculateLayout(
        IReadOnlyList<DisplayMonitorInfo> monitors,
        double canvasWidth,
        double canvasHeight,
        double padding = DefaultPadding)
    {
        var result = new Dictionary<string, CanvasRect>(monitors.Count);
        if (monitors.Count == 0)
        {
            return result;
        }

        var availableWidth = Math.Max(1.0, canvasWidth - padding * 2);
        var availableHeight = Math.Max(1.0, canvasHeight - padding * 2);

        // 全モニターを包含する外接矩形（バウンディングボックス）を求める
        var minLeft = monitors.Min(m => m.Bounds.Left);
        var minTop = monitors.Min(m => m.Bounds.Top);
        var maxRight = monitors.Max(m => m.Bounds.Right);
        var maxBottom = monitors.Max(m => m.Bounds.Bottom);

        var totalWidth = Math.Max(1.0, maxRight - minLeft);
        var totalHeight = Math.Max(1.0, maxBottom - minTop);

        // 縦横比を維持してキャンバス内に収める縮尺を計算
        var scale = Math.Min(availableWidth / totalWidth, availableHeight / totalHeight);

        var scaledTotalWidth = totalWidth * scale;
        var scaledTotalHeight = totalHeight * scale;

        // キャンバス中央に配置するためのオフセット
        var offsetX = (canvasWidth - scaledTotalWidth) / 2.0;
        var offsetY = (canvasHeight - scaledTotalHeight) / 2.0;

        foreach (var monitor in monitors)
        {
            var rawLeft = offsetX + (monitor.Bounds.Left - minLeft) * scale;
            var rawTop = offsetY + (monitor.Bounds.Top - minTop) * scale;
            var rawWidth = monitor.Bounds.Width * scale;
            var rawHeight = monitor.Bounds.Height * scale;

            // 隣接モニター同士の境界が視認しやすいよう内側にわずかな隙間を設ける
            var width = Math.Max(24.0, rawWidth - TileGap);
            var height = Math.Max(24.0, rawHeight - TileGap);
            var left = rawLeft + TileGap / 2.0;
            var top = rawTop + TileGap / 2.0;

            result[monitor.Id] = new CanvasRect(left, top, width, height);
        }

        return result;
    }
}
