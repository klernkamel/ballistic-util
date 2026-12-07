using System.Runtime.InteropServices;

namespace SquadOverlay.App;

internal static class OverlayNative
{
    public const int WmHotkey = 0x0312;
    public const int HotkeyToggle = 1;
    public const int HotkeyCollapse = 2;
    public const int HotkeyOcrTarget = 3;
    public const int HotkeyOcrShooter = 4;
    public const int HotkeyOcrRange = 5;

    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const uint WdaExcludeFromCapture = 0x00000011;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    public static void ExcludeFromCapture(IntPtr hwnd) =>
        SetWindowDisplayAffinity(hwnd, WdaExcludeFromCapture);

    public static void SetClickThrough(IntPtr hwnd, bool enabled)
    {
        long style = GetExStyle(hwnd).ToInt64();
        style |= WsExLayered;
        if (enabled)
            style |= WsExTransparent;
        else
            style &= ~WsExTransparent;
        SetExStyle(hwnd, new IntPtr(style));
        SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate | SwpFrameChanged);
    }

    public static bool Register(IntPtr hwnd, int id, uint modifiers, uint virtualKey) =>
        RegisterHotKey(hwnd, id, modifiers, virtualKey);

    public static void UnregisterAll(IntPtr hwnd)
    {
        for (int id = HotkeyToggle; id <= HotkeyOcrRange; id++)
            UnregisterHotKey(hwnd, id);
    }

    private static IntPtr GetExStyle(IntPtr hwnd) =>
        IntPtr.Size == 8 ? GetWindowLongPtr(hwnd, GwlExStyle) : (IntPtr)GetWindowLong(hwnd, GwlExStyle);

    private static void SetExStyle(IntPtr hwnd, IntPtr style)
    {
        if (IntPtr.Size == 8)
            SetWindowLongPtr(hwnd, GwlExStyle, style);
        else
            SetWindowLong(hwnd, GwlExStyle, style.ToInt32());
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
