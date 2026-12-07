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
/// DPI スケーリング差等によるモニター間の空白ギャップは自動的に詰めて表示します。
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

        // DPI 差などで生じるモニター間の不要な空白を詰めた座標を計算する
        var compacted = CompactMonitorGaps(monitors);

        var availableWidth = Math.Max(1.0, canvasWidth - padding * 2);
        var availableHeight = Math.Max(1.0, canvasHeight - padding * 2);

        // 全モニターを包含する外接矩形（バウンディングボックス）を求める
        var minLeft = compacted.Min(m => m.Bounds.Left);
        var minTop = compacted.Min(m => m.Bounds.Top);
        var maxRight = compacted.Max(m => m.Bounds.Right);
        var maxBottom = compacted.Max(m => m.Bounds.Bottom);

        var totalWidth = Math.Max(1.0, maxRight - minLeft);
        var totalHeight = Math.Max(1.0, maxBottom - minTop);

        // 縦横比を維持してキャンバス内に収める縮尺を計算
        var scale = Math.Min(availableWidth / totalWidth, availableHeight / totalHeight);

        var scaledTotalWidth = totalWidth * scale;
        var scaledTotalHeight = totalHeight * scale;

        // キャンバス中央に配置するためのオフセット
        var offsetX = (canvasWidth - scaledTotalWidth) / 2.0;
        var offsetY = (canvasHeight - scaledTotalHeight) / 2.0;

        foreach (var entry in compacted)
        {
            var rawLeft = offsetX + (entry.Bounds.Left - minLeft) * scale;
            var rawTop = offsetY + (entry.Bounds.Top - minTop) * scale;
            var rawWidth = entry.Bounds.Width * scale;
            var rawHeight = entry.Bounds.Height * scale;

            // 隣接モニター同士の境界が視認しやすいよう内側にわずかな隙間を設ける
            var width = Math.Max(24.0, rawWidth - TileGap);
            var height = Math.Max(24.0, rawHeight - TileGap);
            var left = rawLeft + TileGap / 2.0;
            var top = rawTop + TileGap / 2.0;

            result[entry.Id] = new CanvasRect(left, top, width, height);
        }

        return result;
    }

    private static List<CompactedMonitor> CompactMonitorGaps(IReadOnlyList<DisplayMonitorInfo> monitors)
    {
        var items = monitors
            .Select(m => new CompactedMonitor(m.Id, m.Bounds))
            .ToList();

        if (items.Count <= 1)
        {
            return items;
        }

        // X 軸方向の空白ギャップを詰める（重なりのない水平分離のみ圧縮）
        items.Sort((a, b) => a.Bounds.Left.CompareTo(b.Bounds.Left));
        var maxRight = items[0].Bounds.Right;
        var cumulativeShiftX = 0;

        for (var i = 1; i < items.Count; i++)
        {
            var current = items[i];
            var shiftedLeft = current.Bounds.Left - cumulativeShiftX;
            if (shiftedLeft > maxRight)
            {
                var gap = shiftedLeft - maxRight;
                cumulativeShiftX += gap;
                shiftedLeft = maxRight;
            }

            items[i] = current with
            {
                Bounds = current.Bounds with { Left = shiftedLeft }
            };
            maxRight = Math.Max(maxRight, items[i].Bounds.Right);
        }

        // Y 軸方向の空白ギャップを詰める（重なりのない垂直分離のみ圧縮）
        items.Sort((a, b) => a.Bounds.Top.CompareTo(b.Bounds.Top));
        var maxBottom = items[0].Bounds.Bottom;
        var cumulativeShiftY = 0;

        for (var i = 1; i < items.Count; i++)
        {
            var current = items[i];
            var shiftedTop = current.Bounds.Top - cumulativeShiftY;
            if (shiftedTop > maxBottom)
            {
                var gap = shiftedTop - maxBottom;
                cumulativeShiftY += gap;
                shiftedTop = maxBottom;
            }

            items[i] = current with
            {
                Bounds = current.Bounds with { Top = shiftedTop }
            };
            maxBottom = Math.Max(maxBottom, items[i].Bounds.Bottom);
        }

        return items;
    }

    private sealed record CompactedMonitor(string Id, MonitorBounds Bounds);
}
