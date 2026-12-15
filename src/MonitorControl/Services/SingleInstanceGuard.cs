namespace MonitorControl.Services;

/// <summary>
/// 名前付き Mutex と EventWaitHandle を用いてアプリケーションの二重起動を防止し、
/// 2 つ目の起動時に既存インスタンスのウィンドウを前面表示するクラスです。
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\MonitorControl_SingleInstance_Mutex";
    private const string ActivateEventName = @"Local\MonitorControl_ActivateWindow_Event";
    private const string ActivateAtCursorEventName = @"Local\MonitorControl_ActivateWindowAtCursor_Event";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private EventWaitHandle? _activateAtCursorEvent;
    private RegisteredWaitHandle? _waitHandle;
    private RegisteredWaitHandle? _cursorWaitHandle;
    private bool _ownsMutex;
    private bool _disposed;

    /// <summary>
    /// 単一インスタンスのロック取得を試みます。
    /// すでに別インスタンスが起動中の場合は、既存側へ再表示シグナルを送り false を返します。
    /// </summary>
    public bool TryAcquire(
        Action onActivateRequested,
        Action? onActivateAtCursorRequested = null,
        bool activateAtCursor = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;

            var targetEventName = activateAtCursor ? ActivateAtCursorEventName : ActivateEventName;
            if (EventWaitHandle.TryOpenExisting(targetEventName, out var targetEvent))
            {
                using (targetEvent)
                {
                    targetEvent.Set();
                }

                return false;
            }

            // 既存インスタンスへ通常のウィンドウ再表示を通知する
            if (activateAtCursor && EventWaitHandle.TryOpenExisting(ActivateEventName, out var existingEvent))
            {
                using (existingEvent)
                {
                    existingEvent.Set();
                }
            }

            return false;
        }

        _ownsMutex = true;
        _activateEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ActivateEventName);

        _waitHandle = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            (_, timedOut) =>
            {
                if (!timedOut && !_disposed)
                {
                    onActivateRequested();
                }
            },
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        _activateAtCursorEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ActivateAtCursorEventName);

        _cursorWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _activateAtCursorEvent,
            (_, timedOut) =>
            {
                if (!timedOut && !_disposed)
                {
                    (onActivateAtCursorRequested ?? onActivateRequested)();
                }
            },
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _waitHandle?.Unregister(null);
        _waitHandle = null;

        _cursorWaitHandle?.Unregister(null);
        _cursorWaitHandle = null;

        _activateEvent?.Dispose();
        _activateEvent = null;

        _activateAtCursorEvent?.Dispose();
        _activateAtCursorEvent = null;

        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // すでに別スレッド状態等で解放済みの場合は無視する
                }
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
