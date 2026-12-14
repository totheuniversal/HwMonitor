using System.Globalization;
using System.Windows;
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
    private bool _ready, _exiting;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        // Taskbar button: CPU temp as an overlay badge + CPU load as progress
        TaskbarItemInfo = new TaskbarItemInfo();
        TaskbarSwitch.IsChecked = _settings.TaskbarWidget;
        Application.Current.SessionEnding += (_, _) => _exiting = true; // don't block Windows shutdown

        Loaded += async (_, _) =>
        {
            Wpf.Ui.Appearance.ApplicationThemeManager.ApplySystemTheme();
            Wpf.Ui.Appearance.SystemThemeWatcher.Watch(this);
            _ready = true;
            EnsureTaskbarWidget();
            ListenForSecondLaunch();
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
                    var (snapshot, net) = await Task.Run(() => (_hw!.Read(), _net.Read()), ct);
                    _vm.Update(snapshot, net);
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

        if (_settings.TaskbarWidget && _taskbarWidget is null)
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

        tb.Description = $"CPU {_vm.CpuTemp} {_vm.CpuLoadText} · GPU {_vm.GpuTemp} {_vm.GpuLoadText} · ↓{_vm.NetDown} ↑{_vm.NetUp} MB/s";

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
