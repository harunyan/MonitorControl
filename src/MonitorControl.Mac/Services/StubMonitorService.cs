using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Step 1 用のモニター検出スタブです（Mac 実機対応前はサンプルディスプレイを返します）。
/// </summary>
public sealed class StubMonitorService : IMonitorService
{
    /// <inheritdoc />
    public event EventHandler? MonitorsChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler? PowerResumed
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DisplayMonitorInfo> monitors =
        [
            new DisplayMonitorInfo
            {
                Index = 1,
                Id = "MAC-BUILTIN-1",
                DeviceName = "BuiltInDisplay",
                FriendlyName = "Built-in Liquid Retina XDR (Demo)",
                PhysicalDescription = "Apple Silicon Built-in Display",
                MonitorHandle = 1,
                PhysicalMonitorIndex = 0,
                Bounds = new MonitorBounds(0, 0, 1512, 982),
                IsPrimary = true,
                IsDdcSupported = false,
                IsWmiBrightnessSupported = true,
                WmiInstanceName = "MAC-BUILTIN-1",
                Brightness = new VcpFeatureValue(VcpCode.Brightness, 70, 100, true)
            },
            new DisplayMonitorInfo
            {
                Index = 2,
                Id = "MAC-EXT-2",
                DeviceName = "ExternalDisplay1",
                FriendlyName = "External 4K Display (Demo)",
                PhysicalDescription = "DDC/CI Stub Monitor",
                MonitorHandle = 2,
                PhysicalMonitorIndex = 0,
                Bounds = new MonitorBounds(1512, -200, 3840, 2160),
                IsPrimary = false,
                IsDdcSupported = true,
                IsWmiBrightnessSupported = false,
                Brightness = new VcpFeatureValue(VcpCode.Brightness, 65, 100, true),
                Contrast = new VcpFeatureValue(VcpCode.Contrast, 50, 100, true),
                InputSource = new VcpFeatureValue(VcpCode.InputSource, 15, 100, false),
                SupportedInputSources =
                [
                    new InputSourceOption(15, "DisplayPort 1"),
                    new InputSourceOption(17, "HDMI 1"),
                    new InputSourceOption(27, "USB-C")
                ]
            }
        ];

        return Task.FromResult(monitors);
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
