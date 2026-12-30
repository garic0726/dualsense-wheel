using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DualSenseWheel;

internal static unsafe class Native
{
    public delegate nint WndProc(nint h, uint m, nint w, nint l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public int cbSize, style; public nint lpfnWndProc; public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszMenuName; [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public nint hIconSm;
    }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public readonly int W => R - L; public readonly int H => B - T; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint h; public uint m; public nint w, l; public uint t; public POINT p; }

    public const int WS_POPUP = unchecked((int)0x80000000);
    public const int EX_TOPMOST = 8, EX_TRANSPARENT = 0x20, EX_TOOLWINDOW = 0x80, EX_LAYERED = 0x80000, EX_NOREDIRECTIONBITMAP = 0x200000, EX_NOACTIVATE = 0x8000000;
    public const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    [DllImport("user32")] public static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint remove);
    [DllImport("user32")] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32")] public static extern uint MsgWaitForMultipleObjectsEx(uint n, nint* handles, uint ms, uint mask, uint flags);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool IsIconic(nint h);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32")] public static extern nint WindowFromPoint(POINT p);
    [DllImport("user32")] public static extern nint GetAncestor(nint h, uint flags);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h, int attr, out RECT r, int size);
    [DllImport("winmm")] public static extern uint timeBeginPeriod(uint ms);

    // Controller
    [StructLayout(LayoutKind.Sequential)] public struct DEVIFACE { public int cbSize; public Guid Class; public int Flags; public nint Reserved; }
    [StructLayout(LayoutKind.Sequential)] public struct HIDATTR { public int Size; public ushort Vid, Pid, Version; }
    [DllImport("hid")] public static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid")] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDATTR a);
    [DllImport("setupapi", CharSet = CharSet.Unicode)] public static extern nint SetupDiGetClassDevs(ref Guid g, string? e, nint parent, int flags);
    [DllImport("setupapi")] public static extern bool SetupDiEnumDeviceInterfaces(nint set, nint info, ref Guid g, int i, ref DEVIFACE d);
    [DllImport("setupapi", CharSet = CharSet.Unicode)] public static extern bool SetupDiGetDeviceInterfaceDetail(nint set, ref DEVIFACE d, byte* detail, int size, out int needed, nint info);
    [DllImport("setupapi")] public static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint sec, uint disp, uint flags, nint t);
}
