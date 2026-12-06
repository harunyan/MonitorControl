using System.Windows.Interop;
using MonitorControl.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace MonitorControl.Services;

/// <summary>
/// 非表示の HwndSource メッセージシンクを用いてグローバルホットキーを監視するサービス実装です。
/// メインウィンドウがトレイに格納されていても動作します。
/// </summary>
public sealed class HotkeyService : IHotkeyService
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;

    private readonly Dictionary<int, HotkeyBinding> _registeredBindings = new();
    private HwndSource? _hwndSource;
    private int _nextHotkeyId = 1000;
    private bool _disposed;

    /// <inheritdoc />
    public event EventHandler<HotkeyBinding>? HotkeyTriggered;

    /// <inheritdoc />
    public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        EnsureMessageSink();
        UnregisterAll();

        var hwnd = new HWND(_hwndSource!.Handle);
        var failed = new List<HotkeyBinding>();
        var successCount = 0;

        foreach (var binding in bindings)
        {
            if (!binding.IsEnabled || binding.VirtualKey == 0)
            {
                continue;
            }

            var id = _nextHotkeyId++;
            var modifiers = (HOT_KEY_MODIFIERS)(binding.Modifiers | ModNoRepeat);

            if (PInvoke.RegisterHotKey(hwnd, id, modifiers, binding.VirtualKey))
            {
                _registeredBindings[id] = binding;
                successCount++;
            }
            else
            {
                failed.Add(binding);
            }
        }

        return new HotkeyRegistrationResult(successCount, failed);
    }

    /// <inheritdoc />
    public void UnregisterAll()
    {
        if (_hwndSource is null || _registeredBindings.Count == 0)
        {
            _registeredBindings.Clear();
            return;
        }

        var hwnd = new HWND(_hwndSource.Handle);
        foreach (var id in _registeredBindings.Keys)
        {
            PInvoke.UnregisterHotKey(hwnd, id);
        }

        _registeredBindings.Clear();
    }

    private void EnsureMessageSink()
    {
        if (_hwndSource is not null)
        {
            return;
        }

        var parameters = new HwndSourceParameters("MonitorControl_HotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            var id = wParam.ToInt32();
            if (_registeredBindings.TryGetValue(id, out var binding))
            {
                HotkeyTriggered?.Invoke(this, binding);
                handled = true;
            }
        }

        return nint.Zero;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnregisterAll();

        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
        }
    }
}
