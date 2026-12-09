using System.Collections.Concurrent;
using System.Globalization;
using MonitorControl.Mac.Native;

namespace MonitorControl.Services;

/// <summary>
/// macOS DisplayServices フレームワークを用いて内蔵ディスプレイ等の輝度を制御するサービスです。
/// </summary>
public sealed class MacDisplayBrightnessService : IWmiBrightnessService
{
    private static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(40);
    private readonly ConcurrentDictionary<string, DebounceState> _debounceStates = new();
    private bool _disposed;

    /// <inheritdoc />
    public Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return Task.Run<IReadOnlyList<WmiBrightnessMonitorInfo>>(() =>
        {
            var results = new List<WmiBrightnessMonitorInfo>();
            var displayIds = GetActiveDisplayIds();
            foreach (var displayId in displayIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!TryGetBrightnessPercent(displayId, out var percent))
                {
                    continue;
                }

                results.Add(new WmiBrightnessMonitorInfo(
                    displayId.ToString(CultureInfo.InvariantCulture),
                    percent));
            }

            return results;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SetBrightnessDebouncedAsync(
        string monitorId,
        string instanceName,
        byte brightness,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!uint.TryParse(instanceName, NumberStyles.Integer, CultureInfo.InvariantCulture, out var displayId))
        {
            return false;
        }

        var state = _debounceStates.GetOrAdd(monitorId, _ => new DebounceState());
        var linkedCts = state.ResetAndCreateTokenSource(cancellationToken);

        try
        {
            await Task.Delay(delay ?? DefaultDebounceDelay, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return true;
        }

        await state.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => TrySetBrightnessPercent(displayId, brightness), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            state.Gate.Release();
        }
    }

    /// <summary>
    /// 指定されたディスプレイの現在輝度（0〜100%）を取得します。
    /// </summary>
    internal static bool TryGetBrightnessPercent(uint displayId, out byte percent)
    {
        percent = 0;
        try
        {
            if (!DisplayServicesNative.DisplayServicesCanChangeBrightness(displayId))
            {
                return false;
            }

            if (DisplayServicesNative.DisplayServicesGetBrightness(displayId, out var rawBrightness) != 0)
            {
                return false;
            }

            percent = (byte)Math.Round(Math.Clamp(rawBrightness, 0f, 1f) * 100f);
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// 指定されたディスプレイに輝度（0〜100%）を設定します。
    /// </summary>
    internal static bool TrySetBrightnessPercent(uint displayId, byte brightness)
    {
        try
        {
            var normalized = Math.Clamp(brightness / 100f, 0f, 1f);
            return DisplayServicesNative.DisplayServicesSetBrightness(displayId, normalized) == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static uint[] GetActiveDisplayIds()
    {
        if (CoreGraphicsNative.CGGetActiveDisplayList(0, null, out var count) != 0 || count == 0)
        {
            return [];
        }

        var ids = new uint[count];
        if (CoreGraphicsNative.CGGetActiveDisplayList(count, ids, out var actualCount) != 0)
        {
            return [];
        }

        return actualCount == ids.Length ? ids : ids[..(int)actualCount];
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var state in _debounceStates.Values)
        {
            state.Dispose();
        }

        _debounceStates.Clear();
    }

    private sealed class DebounceState : IDisposable
    {
        private readonly Lock _sync = new();
        private CancellationTokenSource? _pendingCts;

        public SemaphoreSlim Gate { get; } = new(1, 1);

        public CancellationTokenSource ResetAndCreateTokenSource(CancellationToken externalToken)
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                return _pendingCts;
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = null;
            }

            Gate.Dispose();
        }
    }
}
