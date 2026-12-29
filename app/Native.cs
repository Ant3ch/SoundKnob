using System.Runtime.InteropServices;

namespace SoundKnob;

static class Native
{
    public const uint WM_INPUT = 0x00FF;
    public static readonly IntPtr Tag = 0x4B4E4F42; // « KNOB » : ordres émis par nous

    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] public struct BLURBEHIND { public uint Flags; public int Enable; public IntPtr Region; public int Transition; }

    [DllImport("user32", SetLastError = true)] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32")] public static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint header);
    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")] public static extern uint GetRawInputDeviceInfo(IntPtr h, uint cmd, [Out] char[]? data, ref uint size);
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICELIST { public IntPtr Device; public uint Type; }
    [DllImport("user32")] public static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[]? list, ref uint count, uint size);
    [DllImport("user32", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32")] public static extern short GetKeyState(int vk);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string? n);
    [DllImport("dwmapi")] public static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLURBEHIND b);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("gdi32")] public static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr h);

    public static void Press(int vk, bool up)
    {
        var tag = (UIntPtr)(nuint)(nint)Tag;
        keybd_event((byte)vk, 0, 0, tag);
        if (up) keybd_event((byte)vk, 0, 2, tag);
    }
}
