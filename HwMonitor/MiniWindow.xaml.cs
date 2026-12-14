using System.Windows;
using System.Windows.Input;

namespace HwMonitor;

/// <summary>Small always-on-top widget that sits just above the taskbar (bottom-right).</summary>
public partial class MiniWindow : Window
{
    private readonly MainWindow _main;

    public MiniWindow(MonitorViewModel vm, MainWindow main)
    {
        InitializeComponent();
        DataContext = vm;
        _main = main;

        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea; // screen minus taskbar
            Left = area.Right - ActualWidth - 4;
            Top = area.Bottom - ActualHeight - 4;
        };
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { _main.ShowDashboard(); return; }
        DragMove();
    }

    private void OpenDashboard_Click(object sender, RoutedEventArgs e) => _main.ShowDashboard();
    private void CloseWidget_Click(object sender, RoutedEventArgs e) => Close();
    private void Exit_Click(object sender, RoutedEventArgs e) => _main.ExitApp();
}
