using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace HwMonitor;

/// <summary>
/// Readout that lives inside the Windows taskbar, just left of the clock / tray.
/// It is re-parented into the taskbar window (Shell_TrayWnd), so it moves and hides with
/// the taskbar (auto-hide, full-screen games). If that is refused it falls back to a
/// top-most window placed over the same spot.
/// </summary>
public partial class TaskbarWidget : Window
{
    private const double WidthDip = 340;

    private readonly MainWindow _main;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private IntPtr _hwnd, _tray;
    private bool _embedded;
    private int _tick, _lastX = int.MinValue, _lastW, _lastH;

    public TaskbarWidget(MonitorViewModel vm, MainWindow main, AppSettings settings)
    {
        InitializeComponent();
        DataContext = vm;
        _main = main;
        _settings = settings;

        SourceInitialized += (_, _) => Embed();
        _timer.Tick += (_, _) => OnTick();
        Closed += (_, _) => _timer.Stop();
    }

    /// <summary>True once Explorer's taskbar exists (it may not yet right after sign-in).</summary>
    public static bool TaskbarReady() => FindWindow("Shell_TrayWnd", null) != IntPtr.Zero;

    // ---------------- Embedding ----------------
    private void Embed()
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _tray = FindWindow("Shell_TrayWnd", null);
        if (_tray == IntPtr.Zero) return;

        long oldStyle = GetWindowLongPtr(_hwnd, GWL_STYLE).ToInt64();
        long oldEx = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();

        long ex = (oldEx | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex));

        long style = (oldStyle & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME)) | WS_CHILD;
        SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(style));
        SetParent(_hwnd, _tray);

        _embedded = GetParent(_hwnd) == _tray;
        if (!_embedded)
        {
            // Fallback: normal top-most popup over the taskbar
            SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(oldStyle & ~(WS_CAPTION | WS_THICKFRAME)));
            Topmost = true;
        }

        Reposition();
        MatchTaskbarColor();
        _timer.Start();
    }

    private void OnTick()
    {
        if (!IsWindow(_tray)) { Close(); return; } // Explorer restarted -> MainWindow re-creates us
        Reposition();
        if (_tick++ % 3 == 0) MatchTaskbarColor();
    }

    public void ForceReposition()
    {
        _lastX = int.MinValue;
        Reposition();
        MatchTaskbarColor();
    }

    private void Reposition()
    {
        if (!GetWindowRect(_tray, out var tb)) return;
        int tbW = tb.Right - tb.Left, tbH = tb.Bottom - tb.Top;
        if (tbW <= tbH) { Visibility = Visibility.Hidden; return; } // vertical taskbar: not supported
        if (Visibility != Visibility.Visible) Visibility = Visibility.Visible;

        double scale = GetDpiForWindow(_tray) / 96.0;
        if (scale <= 0) scale = 1;
        int w = (int)Math.Round(WidthDip * scale);

        // Right edge = left edge of the notification area (tray icons + clock)
        int right = tbW - (int)(150 * scale);
        var notify = FindWindowEx(_tray, IntPtr.Zero, "TrayNotifyWnd", null);
        if (notify != IntPtr.Zero && GetWindowRect(notify, out var nr) && nr.Right > nr.Left && nr.Left > tb.Left)
            right = nr.Left - tb.Left;

        // Step further left past anything sitting next to the tray (Weather / News, toolbars…)
        right = ObstacleEdge(tb, right, notify);

        int x = Math.Max(0, right - w - (int)(8 * scale) + (int)(_settings.TaskbarOffset * scale));

        if (_embedded)
        {
            // Child coordinates are relative to the taskbar; keep us above the taskbar's own children
            uint flags = SWP_NOACTIVATE | SWP_SHOWWINDOW;
            if (x == _lastX && w == _lastW && tbH == _lastH) flags |= SWP_NOMOVE | SWP_NOSIZE;
            SetWindowPos(_hwnd, HWND_TOP, x, 0, w, tbH, flags);
        }
        else
        {
            // Hide over full-screen apps (games, videos)
            bool fullscreen = IsForegroundFullscreen(tb);
            if (fullscreen) { Visibility = Visibility.Hidden; return; }
            SetWindowPos(_hwnd, HWND_TOPMOST, tb.Left + x, tb.Top, w, tbH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
        _lastX = x; _lastW = w; _lastH = tbH;
    }

    /// <summary>
    /// Finds the left edge of small taskbar elements (e.g. the Weather button) that sit
    /// between the middle of the taskbar and the tray, so we can be placed left of them.
    /// Returns a coordinate relative to the taskbar.
    /// </summary>
    private int ObstacleEdge(RECT tb, int right, IntPtr notify)
    {
        int tbW = tb.Right - tb.Left;
        int mid = tb.Left + tbW / 2;
        int edge = right;

        EnumChildWindows(_tray, (h, _) =>
        {
            if (h == _hwnd || h == notify || IsChild(_hwnd, h) ||
                (notify != IntPtr.Zero && IsChild(notify, h)) || !IsWindowVisible(h))
                return true;
            if (!GetWindowRect(h, out var r)) return true;

            int w = r.Right - r.Left;
            if (w <= 0 || w > tbW * 0.3 || r.Left < mid) return true; // skip big containers / left side

            int relLeft = r.Left - tb.Left, relRight = r.Right - tb.Left;
            if (relRight <= right + 2 && relLeft < edge) edge = relLeft;
            return true;
        }, IntPtr.Zero);

        return edge;
    }

    /// <summary>Paints our background with the taskbar's own colour so we blend in.</summary>
    private void MatchTaskbarColor()
    {
        if (!GetWindowRect(_tray, out var tb) || !GetWindowRect(_hwnd, out var me)) return;
        int sx = me.Left - 4 > tb.Left ? me.Left - 4 : me.Right + 4;
        int sy = tb.Top + (tb.Bottom - tb.Top) / 2;

        IntPtr dc = GetDC(IntPtr.Zero);
        uint px = GetPixel(dc, sx, sy);
        ReleaseDC(IntPtr.Zero, dc);
        if (px == 0xFFFFFFFF) return;

        var c = Color.FromRgb((byte)(px & 0xFF), (byte)((px >> 8) & 0xFF), (byte)((px >> 16) & 0xFF));
        if (Background is SolidColorBrush cur && cur.Color == c) return;

        Background = new SolidColorBrush(c);
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        Foreground = lum > 0.55 ? new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)) : Brushes.White;
    }

    private static bool IsForegroundFullscreen(RECT taskbar)
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !GetWindowRect(fg, out var r)) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        var mon = MonitorFromWindow(fg, 2);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(mon, ref mi)) return false;
        return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
               r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
    }

    // ---------------- Mouse / menu ----------------
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) _main.ShowDashboard();
    }

    private void OpenDashboard_Click(object sender, RoutedEventArgs e) => _main.ShowDashboard();
    private void MoveLeft_Click(object sender, RoutedEventArgs e) => Nudge(-20);
    private void MoveRight_Click(object sender, RoutedEventArgs e) => Nudge(+20);
    private void ResetPosition_Click(object sender, RoutedEventArgs e) => Nudge(-_settings.TaskbarOffset);
    private void HideWidget_Click(object sender, RoutedEventArgs e) => _main.SetTaskbarWidget(false);
    private void Exit_Click(object sender, RoutedEventArgs e) => _main.ExitApp();

    private void Menu_Opened(object sender, RoutedEventArgs e) => AutoStartItem.IsChecked = _main.AutoStartOn;
    private void AutoStart_Click(object sender, RoutedEventArgs e) => _main.SetAutoStart(AutoStartItem.IsChecked);

    private void Nudge(int dip)
    {
        _settings.TaskbarOffset += dip;
        _settings.Save();
        ForceReposition();
    }

    // ---------------- Win32 ----------------
    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    private const long WS_CHILD = 0x40000000L, WS_POPUP = 0x80000000L, WS_CAPTION = 0x00C00000L, WS_THICKFRAME = 0x00040000L;
    private const long WS_EX_TOOLWINDOW = 0x80L, WS_EX_APPWINDOW = 0x40000L, WS_EX_NOACTIVATE = 0x08000000L;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    private static readonly IntPtr HWND_TOP = IntPtr.Zero, HWND_TOPMOST = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsChild(IntPtr parent, IntPtr hWnd);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder sb, int max);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
}
