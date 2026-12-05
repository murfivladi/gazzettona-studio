using System.Runtime.InteropServices;

namespace GazzettonaStudio.Services;

/// <summary>
/// Иконка в трее и глобальная горячая клавиша на чистом Win32: скрытое окно сообщений
/// принимает щелчки по иконке и WM_HOTKEY. Создаётся в потоке интерфейса — события приходят туда же.
/// </summary>
public sealed class TrayService : IDisposable
{
    public event Action? OpenRequested;
    public event Action? QuickNoteRequested;
    public event Action? ExitRequested;

    /// <summary>Какое сочетание удалось занять (пусто — ни одно).</summary>
    public string HotkeyText { get; private set; } = "";

    private const int WM_APP_TRAY = 0x8000 + 1;
    private const int WM_HOTKEY = 0x0312;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_CONTEXTMENU = 0x007B;
    private const int HOTKEY_ID = 0x4747;

    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;
    private const uint VK_G = 0x47;

    private readonly WndProc _wndProc; // держим ссылку, иначе сборщик мусора уберёт делегат
    private readonly IntPtr _hwnd;
    private readonly uint _taskbarCreated;
    private IntPtr _icon;
    private bool _iconAdded;
    private bool _disposed;

    private readonly string _tooltip;
    private readonly string _openText, _noteText, _exitText;

    public TrayService(string iconPath, string tooltip, string openText, string noteText, string exitText)
    {
        _tooltip = tooltip;
        _openText = openText;
        _noteText = noteText;
        _exitText = exitText;
        _wndProc = WindowProc;

        var hInstance = GetModuleHandle(null);
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = "GazzettonaStudioTray_" + Environment.ProcessId
        };
        RegisterClassEx(ref wc);
        // обычное (невидимое) окно, а не message-only: только такие получают TaskbarCreated после перезапуска Проводника
        _hwnd = CreateWindowEx(0, wc.lpszClassName, "Gazzettona Studio tray", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");

        _icon = LoadImage(IntPtr.Zero, iconPath, 1 /* IMAGE_ICON */, 16, 16, 0x10 /* LR_LOADFROMFILE */);
        AddIcon();
        RegisterHotkey();
    }

    private void AddIcon()
    {
        var data = NewData();
        data.uFlags = 0x1 | 0x2 | 0x4; // NIF_MESSAGE | NIF_ICON | NIF_TIP
        data.uCallbackMessage = WM_APP_TRAY;
        data.hIcon = _icon;
        data.szTip = _tooltip;
        _iconAdded = Shell_NotifyIcon(0 /* NIM_ADD */, ref data);
        if (!_iconAdded) AppServices.Log("Tray icon was not added");
    }

    private void RegisterHotkey()
    {
        // Win+Shift+G; если занято другой программой — Ctrl+Alt+G
        if (RegisterHotKey(_hwnd, HOTKEY_ID, MOD_WIN | MOD_SHIFT | MOD_NOREPEAT, VK_G)) HotkeyText = "Win + Shift + G";
        else if (RegisterHotKey(_hwnd, HOTKEY_ID, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_G)) HotkeyText = "Ctrl + Alt + G";
        else AppServices.Log("Hotkey registration failed: " + Marshal.GetLastWin32Error());
    }

    private NOTIFYICONDATA NewData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        szTip = "",
        szInfo = "",
        szInfoTitle = ""
    };

    private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == WM_APP_TRAY)
            {
                var ev = (int)(lParam.ToInt64() & 0xFFFF);
                if (ev is WM_LBUTTONUP or WM_LBUTTONDBLCLK) OpenRequested?.Invoke();
                else if (ev is WM_RBUTTONUP or WM_CONTEXTMENU) ShowMenu();
                return IntPtr.Zero;
            }
            if (msg == WM_HOTKEY && wParam.ToInt64() == HOTKEY_ID)
            {
                QuickNoteRequested?.Invoke();
                return IntPtr.Zero;
            }
            if (msg == _taskbarCreated && _taskbarCreated != 0)
            {
                AddIcon(); // Проводник перезапустился — иконку нужно вернуть
                return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            AppServices.Log("Tray message failed: " + ex);
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AddMenuItem(menu, 0, 1, _openText);
        AddMenuItem(menu, 0, 2, string.IsNullOrEmpty(HotkeyText) ? _noteText : $"{_noteText}\t{HotkeyText}");
        AddMenuItem(menu, 0x800 /* MF_SEPARATOR */, 0, null);
        AddMenuItem(menu, 0, 3, _exitText);
        GetCursorPos(out var pt);
        SetForegroundWindow(_hwnd); // иначе меню не закроется щелчком мимо
        var cmd = TrackPopupMenu(menu, 0x0100 | 0x0002 /* TPM_RETURNCMD | TPM_RIGHTBUTTON */, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        DestroyMenu(menu);
        switch (cmd)
        {
            case 1: OpenRequested?.Invoke(); break;
            case 2: QuickNoteRequested?.Invoke(); break;
            case 3: ExitRequested?.Invoke(); break;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterHotKey(_hwnd, HOTKEY_ID);
        if (_iconAdded)
        {
            var data = NewData();
            Shell_NotifyIcon(2 /* NIM_DELETE */, ref data);
        }
        if (_icon != IntPtr.Zero) DestroyIcon(_icon);
        if (_hwnd != IntPtr.Zero) DestroyWindow(_hwnd);
    }

    // ───────────── Win32 ─────────────

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX wc);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr hinst, string name, uint type, int cx, int cy, uint load);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string? text);

    private static void AddMenuItem(IntPtr menu, uint flags, uint id, string? text) => AppendMenu(menu, flags, (UIntPtr)id, text);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT pt);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
