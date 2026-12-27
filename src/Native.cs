using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Dofleche;

/// <summary>
/// Raccourcis globaux Windows. L'application n'envoie jamais de touche ni de clic.
/// Les touches passent par RegisterHotKey. Les boutons de souris, et les touches que Windows refuse (F12),
/// sont seulement observés (Raw Input) : ils arrivent donc aussi à l'application active.
/// Clavier et souris ne sont observés que si un raccourci choisi l'exige, et rien n'est conservé.
/// </summary>
public sealed class Hotkeys : IDisposable
{
    private const int WmInput = 0x00FF, WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const ushort MouseUsage = 2, KeyboardUsage = 6;
    private const uint RidevRemove = 0x1, RidevInputSink = 0x100, RidInput = 0x10000003;
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _keys = [];
    private readonly Dictionary<HotkeySpec, Action> _observed = [];
    private readonly HashSet<HotkeySpec> _used = [];
    private readonly HashSet<int> _held = [];

    public Hotkeys(IntPtr hwnd)
    {
        _source = HwndSource.FromHwnd(hwnd);
        _source.AddHook(Hook);
    }

    public bool Register(HotkeySpec spec, Action action)
    {
        if (!_used.Add(spec)) return false;
        if (spec.Mouse is not null) return Observe(spec, action);
        var id = _keys.Count + 1;
        // Les valeurs de ModifierKeys sont celles des constantes MOD_* de Windows.
        if (!RegisterHotKey(_source.Handle, id, (uint)spec.Modifiers | ModNoRepeat,
                (uint)KeyInterop.VirtualKeyFromKey(spec.Key))) return Observe(spec, action);
        _keys[id] = action;
        return true;
    }

    public void Clear()
    {
        foreach (var id in _keys.Keys) UnregisterHotKey(_source.Handle, id);
        _keys.Clear();
        if (_observed.Keys.Any(s => s.Mouse is not null)) Listen(MouseUsage, false);
        if (_observed.Keys.Any(s => s.Mouse is null)) Listen(KeyboardUsage, false);
        _observed.Clear();
        _used.Clear();
        _held.Clear();
    }

    private bool Observe(HotkeySpec spec, Action action)
    {
        if (!Listen(spec.Mouse is null ? KeyboardUsage : MouseUsage, true)) return false;
        _observed[spec] = action;
        return true;
    }

    private bool Listen(ushort usage, bool enabled)
    {
        var device = new RawInputDevice
        {
            UsagePage = 1, Usage = usage,
            Flags = enabled ? RidevInputSink : RidevRemove,
            Target = enabled ? _source.Handle : IntPtr.Zero
        };
        return RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _keys.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            action();
        }
        else if (msg == WmInput && _observed.Count > 0 && Pressed(lParam) is { } pressed
                 && _observed.TryGetValue(pressed, out action))
        {
            action();
        }
        return IntPtr.Zero;
    }

    private HotkeySpec? Pressed(IntPtr input)
    {
        var headerSize = 8 + 2 * IntPtr.Size;
        var data = new byte[headerSize + 24];
        var size = (uint)data.Length;
        if (GetRawInputData(input, RidInput, data, ref size, (uint)headerSize) == uint.MaxValue) return null;
        if (BitConverter.ToUInt32(data, 0) == 1) // clavier
        {
            var vk = BitConverter.ToUInt16(data, headerSize + 6);
            if ((BitConverter.ToUInt16(data, headerSize + 2) & 1) != 0) { _held.Remove(vk); return null; }
            // Add renvoie faux pour les répétitions d'une touche maintenue.
            return _held.Add(vk) ? new HotkeySpec(HeldModifiers(), KeyInterop.KeyFromVirtualKey(vk)) : null;
        }
        return PressedButton(BitConverter.ToUInt16(data, headerSize + 4)) is { } button
            ? new HotkeySpec(HeldModifiers(), Key.None, button) : null;
    }

    private static MouseButton? PressedButton(ushort flags)
    {
        var swapped = GetSystemMetrics(23) != 0;
        if ((flags & 0x001) != 0) return swapped ? MouseButton.Right : MouseButton.Left;
        if ((flags & 0x004) != 0) return swapped ? MouseButton.Left : MouseButton.Right;
        if ((flags & 0x010) != 0) return MouseButton.Middle;
        if ((flags & 0x040) != 0) return MouseButton.XButton1;
        if ((flags & 0x100) != 0) return MouseButton.XButton2;
        return null;
    }

    // État réel du clavier : Keyboard.Modifiers n'est pas à jour quand une autre application est active.
    private static ModifierKeys HeldModifiers()
    {
        static bool Down(int vk) => GetAsyncKeyState(vk) < 0;
        var held = ModifierKeys.None;
        if (Down(0x11)) held |= ModifierKeys.Control;
        if (Down(0x12)) held |= ModifierKeys.Alt;
        if (Down(0x10)) held |= ModifierKeys.Shift;
        if (Down(0x5B) || Down(0x5C)) held |= ModifierKeys.Windows;
        return held;
    }

    public void Dispose()
    {
        Clear();
        _source.RemoveHook(Hook);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr input, uint command, byte[] data, ref uint size, uint headerSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vk);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}

public static class WindowStyles
{
    /// <summary>Barre de titre sombre ; sans effet sur les versions de Windows qui ne la gèrent pas.</summary>
    public static void UseDarkTitleBar(IntPtr hwnd)
    {
        const int useImmersiveDarkMode = 20;
        var enabled = 1;
        _ = DwmSetWindowAttribute(hwnd, useImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private const int GwlExStyle = -20;
    private const long Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;

    /// <summary>Quand clickThrough est vrai, les clics passent à la fenêtre située dessous.</summary>
    public static void Apply(IntPtr hwnd, bool clickThrough)
    {
        var style = (long)GetWindowLongPtr(hwnd, GwlExStyle) | ToolWindow | NoActivate;
        style = clickThrough ? style | Transparent : style & ~Transparent;
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)style) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
}
