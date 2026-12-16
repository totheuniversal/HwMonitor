using System.Windows;

namespace HwMonitor;

public partial class App : Application
{
    private Mutex? _singleInstance;

    /// <summary>Set by a second launch (e.g. clicking the pinned icon) to bring the dashboard back.</summary>
    public static EventWaitHandle? ShowSignal { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\HwMonitor.SingleInstance", out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting(@"Local\HwMonitor.Show").Set(); } catch { }
            Shutdown();
            return;
        }

        ShowSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HwMonitor.Show");
        // Started by "Start with Windows": only the taskbar readout, no dashboard window
        bool startup = e.Args.Any(a => a.Equals(Services.AutoStart.StartupArg, StringComparison.OrdinalIgnoreCase));

        var main = new MainWindow { StartHidden = startup };
        MainWindow = main;
        if (startup)
        {
            main.ShowActivated = false;
            main.WindowState = WindowState.Minimized;
        }
        main.Show();
    }
}
