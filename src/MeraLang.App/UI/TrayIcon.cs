using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using MeraLang.App.Platform;

namespace MeraLang.App.UI;

/// <summary>Notification-area icon with a themed WPF context menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const int NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const int NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
    private const int CallbackMessage = 0x8000 + 20;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID, uFlags, uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(int message, ref NOTIFYICONDATA data);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr LoadImageW(IntPtr module, IntPtr name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    private readonly HwndSource _window;
    private readonly uint _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    private readonly IntPtr _icon;
    private string _tip = AppEnvironment.Name;

    public event Action? Open;
    public Func<ContextMenu>? BuildMenu;

    public TrayIcon()
    {
        _window = new HwndSource(new HwndSourceParameters("MeraLangTray") { Width = 0, Height = 0, WindowStyle = 0 });
        _window.AddHook(OnMessage);
        // 32512 is the application icon that the compiler embeds in the executable.
        _icon = LoadImageW(Native.GetModuleHandleW(null), 32512, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
        Send(NIM_ADD);
    }

    public void SetTip(string tip)
    {
        _tip = tip.Length > 127 ? tip[..127] : tip;
        Send(NIM_MODIFY);
    }

    private void Send(int message)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _window.Handle,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
            szTip = _tip,
            szInfo = "",
            szInfoTitle = "",
        };
        Shell_NotifyIconW(message, ref data);
    }

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == (int)_taskbarCreated) Send(NIM_ADD);
        if (message != CallbackMessage) return IntPtr.Zero;
        switch ((int)lParam & 0xFFFF)
        {
            case Native.WM_LBUTTONUP:
                Open?.Invoke();
                break;
            case 0x205: // right button up
                if (BuildMenu?.Invoke() is { } menu)
                {
                    // Without this the menu would not close on an outside click.
                    SetForegroundWindow(_window.Handle);
                    menu.Placement = PlacementMode.MousePoint;
                    menu.IsOpen = true;
                }
                break;
        }
        handled = true;
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Send(NIM_DELETE);
        _window.Dispose();
    }
}
