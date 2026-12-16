using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using HwMonitor.Services;

namespace HwMonitor;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly MonitorViewModel _vm = new();
    private readonly NetworkService _net = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private HardwareService? _hw;
    private MiniWindow? _mini;
    private TaskbarWidget? _taskbarWidget;
    private int _lastOverlayTemp = int.MinValue;
    private bool _ready, _exiting, _autoStartBusy;

    /// <summary>True when launched at sign-in: keep the dashboard hidden, show only the taskbar readout.</summary>
    public bool StartHidden { get; init; }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        // Taskbar button: CPU temp as an overlay badge + CPU load as progress
        TaskbarItemInfo = new TaskbarItemInfo();
        TaskbarSwitch.IsChecked = _settings.TaskbarWidget;
        GlassSlider.Value = _settings.GlassLevel;
        ApplyPalette();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Application.Current.SessionEnding += (_, _) => _exiting = true; // don't block Windows shutdown

        Loaded += async (_, _) =>
        {
            Wpf.Ui.Appearance.ApplicationThemeManager.ApplySystemTheme();
            Wpf.Ui.Appearance.SystemThemeWatcher.Watch(this);
            ApplyPalette();
            _ready = true;
            EnsureTaskbarWidget();
            ListenForSecondLaunch();
            _ = InitAutoStartAsync();
            if (StartHidden && _settings.TaskbarWidget)
            {
                Hide();
                WindowState = WindowState.Normal; // restore size for when the dashboard is opened
            }
            await RunLoopAsync(_cts.Token);
        };

        // With the taskbar widget on, the X button just hides the dashboard
        Closing += (_, e) =>
        {
            if (!_exiting && _settings.TaskbarWidget && _taskbarWidget is not null)
            {
                e.Cancel = true;
                Hide();
            }
        };

        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _cts.Cancel();
            _mini?.Close();
            _taskbarWidget?.Close();
            _hw?.Dispose();
            Application.Current.Shutdown();
        };
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            _hw = await Task.Run(() => new HardwareService(), ct);
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            do
            {
                try
                {
                    var (snapshot, net, mem) = await Task.Run(() => (_hw!.Read(), _net.Read(), MemoryService.Read()), ct);
                    _vm.Update(snapshot, net, mem);
                    UpdateTaskbarButton(snapshot);
                    EnsureTaskbarWidget(); // re-creates it if Explorer restarted
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _vm.Status = "Sensor read failed: " + ex.Message;
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _vm.Status = "Could not start hardware monitor: " + ex.Message;
        }
    }

    // ---------------- Widget in the taskbar ----------------
    private void EnsureTaskbarWidget()
    {
        if (!_ready || _exiting) return;

        if (_settings.TaskbarWidget && _taskbarWidget is null && TaskbarWidget.TaskbarReady())
        {
            try
            {
                var w = new TaskbarWidget(_vm, this, _settings);
                w.Closed += (_, _) => { if (ReferenceEquals(_taskbarWidget, w)) _taskbarWidget = null; };
                _taskbarWidget = w;
                w.Show();
            }
            catch (Exception ex)
            {
                _taskbarWidget = null;
                _vm.Status = "Taskbar widget failed: " + ex.Message;
            }
        }
        else if (!_settings.TaskbarWidget && _taskbarWidget is not null)
        {
            var w = _taskbarWidget;
            _taskbarWidget = null;
            w.Close();
        }
    }

    public void SetTaskbarWidget(bool on)
    {
        _settings.TaskbarWidget = on;
        _settings.Save();
        if (TaskbarSwitch.IsChecked != on) TaskbarSwitch.IsChecked = on;
        EnsureTaskbarWidget();
    }

    private void TaskbarSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        SetTaskbarWidget(TaskbarSwitch.IsChecked == true);
    }

    // ---------------- Taskbar button (badge + progress) ----------------
    private void UpdateTaskbarButton(HardwareSnapshot s)
    {
        var tb = TaskbarItemInfo;
        double load = s.CpuLoad ?? 0;

        tb.ProgressValue = Math.Clamp(load / 100.0, 0.01, 1.0);
        tb.ProgressState = load >= 90 ? TaskbarItemProgressState.Error
                         : load >= 70 ? TaskbarItemProgressState.Paused
                         : TaskbarItemProgressState.Normal;

        tb.Description = $"CPU {_vm.CpuTemp} {_vm.CpuLoadText} · GPU {_vm.GpuTemp} {_vm.GpuLoadText} · RAM {_vm.RamLoadText} ({_vm.RamUsed}) · ↓{_vm.NetDown} ↑{_vm.NetUp} MB/s";

        int temp = (int)Math.Round(s.CpuTemp ?? 0);
        if (temp != _lastOverlayTemp)
        {
            _lastOverlayTemp = temp;
            tb.Overlay = temp > 0 ? MakeOverlay(temp.ToString(CultureInfo.InvariantCulture), TempToBrushConverter.For(temp)) : null;
        }

        Title = s.CpuTemp is null
            ? $"CPU {_vm.CpuLoadText} — Hardware Monitor"
            : $"CPU {_vm.CpuTemp} {_vm.CpuLoadText} — Hardware Monitor";
    }

    private static ImageSource MakeOverlay(string text, Brush background)
    {
        const int size = 32;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(background, null, new Rect(0, 0, size, size), 8, 8);
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                text.Length > 2 ? 15 : 20, Brushes.Black, 1.0);
            dc.DrawText(ft, new Point((size - ft.Width) / 2, (size - ft.Height) / 2));
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    // ---------------- Start with Windows ----------------
    /// <summary>Current state of the "Start with Windows" switch (used by the taskbar menu).</summary>
    public bool AutoStartOn => AutoStartSwitch.IsChecked == true;

    /// <summary>Turns "Start with Windows" on/off; same as flipping the sidebar switch.</summary>
    public void SetAutoStart(bool on) => AutoStartSwitch.IsChecked = on;

    private async Task InitAutoStartAsync()
    {
        var (enabled, path) = await Task.Run(() => (AutoStart.IsEnabled(), AutoStart.RegisteredPath()));
        _autoStartBusy = true;
        AutoStartSwitch.IsChecked = enabled;
        _autoStartBusy = false;

        // The exe was moved or rebuilt elsewhere: point the task at this copy
        if (enabled && path is not null && Environment.ProcessPath is string me &&
            !string.Equals(path, me, StringComparison.OrdinalIgnoreCase))
        {
            await Task.Run(() => AutoStart.Enable(out _));
        }
    }

    private async void AutoStartSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready || _autoStartBusy) return;
        bool want = AutoStartSwitch.IsChecked == true;

        _autoStartBusy = true;
        AutoStartSwitch.IsEnabled = false;
        var (ok, error) = await Task.Run(() =>
        {
            string err;
            bool r = want ? AutoStart.Enable(out err) : AutoStart.Disable(out err);
            return (r, err);
        });
        AutoStartSwitch.IsEnabled = true;

        if (!ok)
        {
            AutoStartSwitch.IsChecked = !want;
            _vm.Status = "Start with Windows failed: " + error;
        }
        else if (want && Environment.ProcessPath?.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) == true)
        {
            _vm.Status = "Start with Windows points to this Debug build. Turn it on from the installed copy instead.";
        }
        _autoStartBusy = false;
    }

    // ---------------- macOS-style window chrome ----------------
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { Maximize_Click(sender, e); return; }
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    // ---------------- Liquid Glass palette ----------------
    private void GlassSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_settings is null) return; // fires during InitializeComponent
        _settings.GlassLevel = e.NewValue;
        ApplyPalette();
        if (_ready) _settings.Save();
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Dispatcher.BeginInvoke(new Action(ApplyPalette));
    }

    private static bool SystemUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return true; }
    }

    /// <summary>
    /// Sets the glass brushes for light/dark mode. The slider goes from Clear (more of the
    /// blurred desktop shows through) to Tinted (more opaque, best readability).
    /// </summary>
    private void ApplyPalette()
    {
        bool dark = SystemUsesDarkTheme();
        double g = Math.Clamp(_settings?.GlassLevel ?? 0.45, 0, 1);
        static byte A(double from, double to, double k) => (byte)Math.Round(255 * (from + (to - from) * k));

        Color tint, sidebar, card, text, text2, track, hair, edgeTop, edgeBottom;
        if (dark)
        {
            tint = Color.FromArgb(A(0.30, 0.90, g), 0x16, 0x16, 0x18);
            sidebar = Color.FromArgb(A(0.18, 0.70, g), 0x2A, 0x2A, 0x2E);
            card = Color.FromArgb(A(0.10, 0.75, g), 0x2C, 0x2C, 0x30);
            text = Color.FromRgb(0xF5, 0xF5, 0xF7);
            text2 = Color.FromArgb(0xA6, 0xEB, 0xEB, 0xF5);
            track = Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF);
            hair = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            edgeTop = Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF);
            edgeBottom = Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF);
        }
        else
        {
            tint = Color.FromArgb(A(0.35, 0.92, g), 0xF5, 0xF5, 0xF7);
            sidebar = Color.FromArgb(A(0.25, 0.75, g), 0xEC, 0xEC, 0xEF);
            card = Color.FromArgb(A(0.40, 0.95, g), 0xFF, 0xFF, 0xFF);
            text = Color.FromRgb(0x1D, 0x1D, 0x1F);
            text2 = Color.FromArgb(0x99, 0x3C, 0x3C, 0x43);
            track = Color.FromArgb(0x1A, 0x00, 0x00, 0x00);
            hair = Color.FromArgb(0x1A, 0x00, 0x00, 0x00);
            edgeTop = Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF);
            edgeBottom = Color.FromArgb(0x14, 0x00, 0x00, 0x00);
        }

        Resources["WindowTint"] = Solid(tint);
        Resources["SidebarFill"] = Solid(sidebar);
        Resources["GlassFill"] = Solid(card);
        Resources["TextPrimary"] = Solid(text);
        Resources["TextSecondary"] = Solid(text2);
        Resources["TrackBrush"] = Solid(track);
        Resources["Hairline"] = Solid(hair);

        // Specular "liquid glass" edge: bright on top, fading toward the bottom
        var edge = new LinearGradientBrush(edgeTop, edgeBottom, 90);
        edge.Freeze();
        Resources["GlassStroke"] = edge;
    }

    private static SolidColorBrush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    // ---------------- Buttons ----------------
    private void MiniWidget_Click(object sender, RoutedEventArgs e)
    {
        if (_mini is null)
        {
            _mini = new MiniWindow(_vm, this);
            _mini.Closed += (_, _) => _mini = null;
            _mini.Show();
        }
        else
        {
            _mini.Activate();
        }
        WindowState = WindowState.Minimized;
    }

    private void TopmostSwitch_Changed(object sender, RoutedEventArgs e) =>
        Topmost = TopmostSwitch.IsChecked == true;

    public void ShowDashboard()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public void ExitApp()
    {
        _exiting = true;
        Close();
    }

    /// <summary>Clicking the pinned icon again brings this window back instead of a second copy.</summary>
    private void ListenForSecondLaunch()
    {
        var signal = App.ShowSignal;
        if (signal is null) return;
        var t = new Thread(() =>
        {
            while (signal.WaitOne())
                Dispatcher.BeginInvoke(new Action(ShowDashboard));
        }) { IsBackground = true, Name = "SecondLaunchListener" };
        t.Start();
    }
}
