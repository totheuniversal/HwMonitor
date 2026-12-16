using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace HwMonitor.Services;

/// <summary>
/// "Start with Windows" via Task Scheduler.
/// The app needs administrator rights, and Windows skips elevated apps in the normal
/// Run / Startup list. A scheduled task with "Run with highest privileges" starts it
/// elevated at sign-in without a UAC prompt.
/// </summary>
internal static class AutoStart
{
    private const string TaskName = "HwMonitor";
    public const string StartupArg = "--startup";

    public static bool IsEnabled() => Schtasks($"/Query /TN \"{TaskName}\"", out _) == 0;

    /// <summary>Path the existing task points to, or null.</summary>
    public static string? RegisteredPath()
    {
        if (Schtasks($"/Query /TN \"{TaskName}\" /XML", out var xml) != 0) return null;
        int a = xml.IndexOf("<Command>", StringComparison.Ordinal);
        int b = xml.IndexOf("</Command>", StringComparison.Ordinal);
        return a >= 0 && b > a ? SecurityElement.FromString(xml[a..(b + 10)])?.Text : null;
    }

    public static bool Enable(out string error)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Unknown exe path");
        string dir = Path.GetDirectoryName(exe) ?? "";
        string user = WindowsIdentity.GetCurrent().Name;

        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts Hardware Monitor (taskbar CPU/GPU/network readout) when you sign in.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{Esc(user)}</UserId>
                  <Delay>PT10S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{Esc(user)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{Esc(exe)}</Command>
                  <Arguments>{StartupArg}</Arguments>
                  <WorkingDirectory>{Esc(dir)}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;

        string tmp = Path.Combine(Path.GetTempPath(), "HwMonitor-autostart.xml");
        try
        {
            File.WriteAllText(tmp, xml, Encoding.Unicode); // schtasks expects UTF-16
            return Schtasks($"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F", out error) == 0;
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
        }
    }

    public static bool Disable(out string error) =>
        Schtasks($"/Delete /TN \"{TaskName}\" /F", out error) == 0;

    private static string Esc(string s) => SecurityElement.Escape(s) ?? s;

    private static int Schtasks(string args, out string output)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        try
        {
            using var p = Process.Start(psi)!;
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            output = string.IsNullOrWhiteSpace(stderr) ? stdout.Trim() : stderr.Trim();
            return p.ExitCode;
        }
        catch (Exception ex)
        {
            output = ex.Message;
            return -1;
        }
    }
}
