using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using MonitorControl.Mac.Native;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Carbon Event Manager (RegisterEventHotKey) を用いた macOS グローバルホットキー実装です。
/// </summary>
public sealed class MacHotkeyService : IHotkeyService
{
    private const uint HotkeySignature = 0x4D434F4E; // 'MCON'
    private const int EventNotHandledErr = -9874;

    private readonly Dictionary<uint, HotkeyBinding> _registeredBindings = new();
    private readonly List<nint> _hotKeyRefs = [];
    private readonly Lock _sync = new();
    private GCHandle _selfHandle;
    private nint _eventHandlerRef;
    private uint _nextHotKeyId = 1;
    private bool _disposed;

    /// <inheritdoc />
    public event EventHandler<HotkeyBinding>? HotkeyTriggered;

    /// <inheritdoc />
    public HotkeyRegistrationResult RegisterAll(IEnumerable<HotkeyBinding> bindings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var bindingList = bindings.ToList();
        if (!Dispatcher.UIThread.CheckAccess())
        {
            return Dispatcher.UIThread.Invoke(() => RegisterAllCore(bindingList));
        }

        return RegisterAllCore(bindingList);
    }

    /// <inheritdoc />
    public void UnregisterAll()
    {
        if (_disposed)
        {
            return;
        }

        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(UnregisterAllCore);
            return;
        }

        UnregisterAllCore();
    }

    private HotkeyRegistrationResult RegisterAllCore(List<HotkeyBinding> bindings)
    {
        UnregisterAllCore();

        if (bindings.Count == 0)
        {
            return new HotkeyRegistrationResult(0, []);
        }

        if (!EnsureEventHandlerInstalled())
        {
            return new HotkeyRegistrationResult(0, bindings);
        }

        var target = CarbonHotkeyNative.GetApplicationEventTarget();
        var registeredCount = 0;
        var failed = new List<HotkeyBinding>();

        foreach (var binding in bindings)
        {
            if (!MacKeyCodeMapper.TryGetMacKeyCode(binding.VirtualKey, out var macKeyCode))
            {
                failed.Add(binding);
                continue;
            }

            var carbonModifiers = ConvertModifiers(binding.Modifiers);
            var id = _nextHotKeyId++;
            var hotKeyId = new CarbonHotkeyNative.EventHotKeyID
            {
                Signature = HotkeySignature,
                Id = id
            };

            var status = CarbonHotkeyNative.RegisterEventHotKey(
                macKeyCode,
                carbonModifiers,
                hotKeyId,
                target,
                0,
                out var hotKeyRef);

            if (status == 0 && hotKeyRef != 0)
            {
                lock (_sync)
                {
                    _hotKeyRefs.Add(hotKeyRef);
                    _registeredBindings[id] = binding;
                }

                registeredCount++;
            }
            else
            {
                failed.Add(binding);
            }
        }

        return new HotkeyRegistrationResult(registeredCount, failed);
    }

    private void UnregisterAllCore()
    {
        List<nint> refsToRelease;
        lock (_sync)
        {
            refsToRelease = [.. _hotKeyRefs];
            _hotKeyRefs.Clear();
            _registeredBindings.Clear();
        }

        foreach (var hotKeyRef in refsToRelease)
        {
            if (hotKeyRef != 0)
            {
                _ = CarbonHotkeyNative.UnregisterEventHotKey(hotKeyRef);
            }
        }
    }

    private unsafe bool EnsureEventHandlerInstalled()
    {
        if (_eventHandlerRef != 0)
        {
            return true;
        }

        if (!_selfHandle.IsAllocated)
        {
            _selfHandle = GCHandle.Alloc(this);
        }

        CarbonHotkeyNative.EventTypeSpec[] eventTypes =
        [
            new CarbonHotkeyNative.EventTypeSpec
            {
                EventClass = CarbonHotkeyNative.KEventClassKeyboard,
                EventKind = CarbonHotkeyNative.KEventHotKeyPressed
            }
        ];

        delegate* unmanaged[Cdecl]<nint, nint, nint, int> handlerPtr = &OnCarbonHotKeyEvent;
        var status = CarbonHotkeyNative.InstallEventHandler(
            CarbonHotkeyNative.GetApplicationEventTarget(),
            (nint)handlerPtr,
            (uint)eventTypes.Length,
            eventTypes,
            GCHandle.ToIntPtr(_selfHandle),
            out _eventHandlerRef);

        return status == 0 && _eventHandlerRef != 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnCarbonHotKeyEvent(nint nextHandler, nint theEvent, nint userData)
    {
        if (userData == 0 || theEvent == 0)
        {
            return EventNotHandledErr;
        }

        var handle = GCHandle.FromIntPtr(userData);
        if (handle.Target is not MacHotkeyService service || service._disposed)
        {
            return EventNotHandledErr;
        }

        var status = CarbonHotkeyNative.GetEventParameter(
            theEvent,
            CarbonHotkeyNative.KEventParamDirectObject,
            CarbonHotkeyNative.TypeEventHotKeyID,
            0,
            (uint)Marshal.SizeOf<CarbonHotkeyNative.EventHotKeyID>(),
            0,
            out var hotKeyId);

        if (status != 0 || hotKeyId.Signature != HotkeySignature)
        {
            return EventNotHandledErr;
        }

        HotkeyBinding? matched;
        lock (service._sync)
        {
            service._registeredBindings.TryGetValue(hotKeyId.Id, out matched);
        }

        if (matched is null)
        {
            return EventNotHandledErr;
        }

        Dispatcher.UIThread.Post(() => service.HotkeyTriggered?.Invoke(service, matched));
        return 0;
    }

    private static uint ConvertModifiers(uint modifiers)
    {
        uint result = 0;
        if ((modifiers & 0x0001) != 0) result |= CarbonHotkeyNative.OptionKey;
        if ((modifiers & 0x0002) != 0) result |= CarbonHotkeyNative.ControlKey;
        if ((modifiers & 0x0004) != 0) result |= CarbonHotkeyNative.ShiftKey;
        if ((modifiers & 0x0008) != 0) result |= CarbonHotkeyNative.CmdKey;
        return result;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnregisterAllCore();

        if (_eventHandlerRef != 0)
        {
            _ = CarbonHotkeyNative.RemoveEventHandler(_eventHandlerRef);
            _eventHandlerRef = 0;
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }
}
