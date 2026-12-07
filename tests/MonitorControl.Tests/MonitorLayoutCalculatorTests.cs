using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// MonitorLayoutCalculator の配置スケーリングおよびギャップ圧縮の単体テストです。
/// </summary>
public sealed class MonitorLayoutCalculatorTests
{
    private static DisplayMonitorInfo CreateMonitor(string id, int left, int top, int width, int height) => new()
    {
        Index = 1,
        Id = id,
        DeviceName = @"\\.\DISPLAY1",
        FriendlyName = id,
        PhysicalDescription = "Test Monitor",
        MonitorHandle = 1,
        PhysicalMonitorIndex = 0,
        Bounds = new MonitorBounds(left, top, width, height),
        IsPrimary = left == 0 && top == 0
    };

    [Fact]
    public void CalculateLayout_ReturnsEmpty_WhenNoMonitors()
    {
        var result = MonitorLayoutCalculator.CalculateLayout([], 800, 200);
        Assert.Empty(result);
    }

    [Fact]
    public void CalculateLayout_CentersSingleMonitorWithinCanvas()
    {
        var monitors = new[] { CreateMonitor("M1", 0, 0, 3840, 2160) };

        var result = MonitorLayoutCalculator.CalculateLayout(monitors, 800, 200);

        var rect = result["M1"];
        Assert.True(rect.Width > 0 && rect.Height > 0);
        Assert.True(rect.Left > 0);
        Assert.True(rect.Top > 0);
        // キャンバス中央付近に配置されていること
        var centerX = rect.Left + rect.Width / 2.0;
        Assert.InRange(centerX, 395.0, 405.0);
    }

    [Fact]
    public void CalculateLayout_CompactsHorizontalGapBetweenMonitors()
    {
        // 左モニター右端 (-960) と右モニター左端 (0) の間に 960px の空白があるケース
        var leftMonitor = CreateMonitor("LEFT", -4800, 31, 3840, 2160);
        var rightMonitor = CreateMonitor("RIGHT", 0, 0, 3840, 2160);

        var result = MonitorLayoutCalculator.CalculateLayout([leftMonitor, rightMonitor], 800, 240);

        var leftRect = result["LEFT"];
        var rightRect = result["RIGHT"];

        // ギャップ圧縮後は左右がほぼ同じ幅になり、右モニター左端が左モニター右端のすぐ隣 (TileGap=4) になる
        Assert.Equal(leftRect.Width, rightRect.Width, precision: 1);
        var gap = rightRect.Left - (leftRect.Left + leftRect.Width);
        Assert.InRange(gap, 2.0, 6.0);
        // 縦方向の微小段差 (Top=31 vs 0) は維持されること
        Assert.True(leftRect.Top > rightRect.Top);
    }

    [Fact]
    public void CalculateLayout_CompactsVerticalGapBetweenMonitors()
    {
        var topMonitor = CreateMonitor("TOP", 0, -2000, 1920, 1080);
        var bottomMonitor = CreateMonitor("BOTTOM", 0, 0, 1920, 1080);

        var result = MonitorLayoutCalculator.CalculateLayout([topMonitor, bottomMonitor], 400, 400);

        var topRect = result["TOP"];
        var bottomRect = result["BOTTOM"];

        var gap = bottomRect.Top - (topRect.Top + topRect.Height);
        Assert.InRange(gap, 2.0, 6.0);
    }
}
