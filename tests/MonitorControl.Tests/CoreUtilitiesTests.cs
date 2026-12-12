using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// DebouncedExecutor / DdcRetryHelper / VcpCapabilitiesParser.ResolveSupportedInputSources の単体テストです。
/// </summary>
public sealed class CoreUtilitiesTests
{
    [Fact]
    public async Task DebouncedExecutor_CancelsEarlierCallsAndRunsLatestOnly()
    {
        using var executor = new DebouncedExecutor();
        var executed = new List<int>();

        var t1 = executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(80), _ =>
        {
            executed.Add(1);
            return Task.FromResult(true);
        });

        await Task.Delay(15);

        var t2 = executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(40), _ =>
        {
            executed.Add(2);
            return Task.FromResult(true);
        });

        Assert.True(await t1);
        Assert.True(await t2);
        Assert.Equal([2], executed);
    }

    [Fact]
    public async Task DebouncedExecutor_SerializedMode_ExecutesSequentially()
    {
        using var executor = new DebouncedExecutor(serializePerKey: true);
        var active = 0;
        var maxConcurrent = 0;

        async Task<bool> RunAction()
        {
            var cur = Interlocked.Increment(ref active);
            if (cur > maxConcurrent)
            {
                maxConcurrent = cur;
            }

            await Task.Delay(25);
            Interlocked.Decrement(ref active);
            return true;
        }

        var r1 = await executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(10), _ => RunAction());
        var r2 = await executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(10), _ => RunAction());

        Assert.True(r1);
        Assert.True(r2);
        Assert.Equal(1, maxConcurrent);
    }

    [Fact]
    public async Task DebouncedExecutor_ThrowsWhenExternallyCancelledOrDisposed()
    {
        var executor = new DebouncedExecutor();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(50), _ => Task.FromResult(true), cts.Token));

        executor.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            executor.ExecuteAsync("MON-1", TimeSpan.FromMilliseconds(10), _ => Task.FromResult(true)));
    }

    [Fact]
    public void DdcRetryHelper_RetriesUntilSuccessOrMaxAttempts()
    {
        var attemptsRef = 0;
        var value = DdcRetryHelper.Execute(
            () => ++attemptsRef < 3 ? null : "OK",
            CancellationToken.None,
            maxRetryCount: 2,
            retryDelay: TimeSpan.FromMilliseconds(1));

        Assert.Equal("OK", value);
        Assert.Equal(3, attemptsRef);

        var alwaysNull = DdcRetryHelper.Execute<string>(
            () => null,
            CancellationToken.None,
            maxRetryCount: 1,
            retryDelay: TimeSpan.FromMilliseconds(1));
        Assert.Null(alwaysNull);

        var attemptsBool = 0;
        var ok = DdcRetryHelper.Execute(
            () => ++attemptsBool >= 2,
            CancellationToken.None,
            maxRetryCount: 2,
            retryDelay: TimeSpan.FromMilliseconds(1));
        Assert.True(ok);

        var fail = DdcRetryHelper.Execute(
            () => false,
            CancellationToken.None,
            maxRetryCount: 1,
            retryDelay: TimeSpan.FromMilliseconds(1));
        Assert.False(fail);
    }

    [Fact]
    public void ResolveSupportedInputSources_InsertsCurrentInputWhenMissingFromCapabilities()
    {
        var info = new DisplayMonitorInfo
        {
            Index = 1,
            Id = "BNQ-7953-1",
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "BenQ EW2780U",
            PhysicalDescription = "BenQ",
            MonitorHandle = 1,
            PhysicalMonitorIndex = 0,
            Bounds = new MonitorBounds(0, 0, 3840, 2160),
            IsPrimary = true,
            InputSource = new VcpFeatureValue(VcpCode.InputSource, 0x1B, 100, false)
        };

        var resolved = VcpCapabilitiesParser.ResolveSupportedInputSources(info, "(vcp(10 60(0F 11 12)))");

        Assert.Equal([0x1Bu, 0x0Fu, 0x11u, 0x12u], resolved.Select(x => x.Code));
    }

    [Fact]
    public void ModelsAndOptions_ExposeExpectedStringsAndDefaults()
    {
        var snapshot = new MonitorDdcSnapshot(
            new VcpFeatureValue(VcpCode.Brightness, 50, 0, true),
            null,
            null,
            "cap");
        Assert.Equal(0, snapshot.Brightness!.Percentage);
        Assert.Equal("cap", snapshot.Capabilities);

        var wmiInfo = new WmiBrightnessMonitorInfo("INST", 80);
        Assert.Equal("INST", wmiInfo.InstanceName);

        var inputOpt = new InputSourceOption(0x11, "HDMI-1");
        Assert.Contains("HDMI-1", inputOpt.ToString());
        Assert.Contains("0x11", inputOpt.ToString());

        Assert.False(string.IsNullOrEmpty(new MonitorControl.ViewModels.LanguageOption(AppLanguage.Japanese, "LangJa").ToString()));
        Assert.False(string.IsNullOrEmpty(new MonitorControl.ViewModels.ThemeOption(AppThemeMode.Dark, "ThemeDark").ToString()));
        Assert.False(string.IsNullOrEmpty(new MonitorControl.ViewModels.HotkeyActionOption(HotkeyActionType.ToggleHdr, "ActionToggleHdr").ToString()));
        Assert.False(string.IsNullOrEmpty(new MonitorControl.ViewModels.BrightnessScaleOption("Scale100", 1.0, 1).ToString()));
    }
}
