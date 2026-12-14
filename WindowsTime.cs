using System;
using System.Diagnostics;
using System.Threading;

namespace ZoneSync
{
    public static class WindowsTime
    {
        public static bool IsDryRun;

        public static string GetCurrentZoneId()
        {
            try { return TimeZoneInfo.Local.Id; }
            catch { return null; }
        }

        public static bool SetZone(string windowsId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(windowsId)) return false;

                if (IsDryRun)
                {
                    Debug.WriteLine("[ZoneSync DryRun] tzutil /s \"" + windowsId + "\"");
                    return true;
                }

                return RunTool("tzutil.exe", "/s \"" + windowsId + "\"");
            }
            catch { return false; }
        }

        public static bool SyncClock()
        {
            try
            {
                if (IsDryRun)
                {
                    Debug.WriteLine("[ZoneSync DryRun] w32tm /resync /force");
                    return true;
                }

                return RunTool("w32tm.exe", "/resync /force");
            }
            catch { return false; }
        }

        private static bool RunTool(string fileName, string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = Process.Start(psi))
                {
                    if (p == null) return false;
                    // Drain stderr concurrently BEFORE the blocking stdout read, so
                    // neither pipe can fill while this thread blocks on the other.
                    Thread stderrPump = new Thread(new ThreadStart(delegate { try { p.StandardError.ReadToEnd(); } catch { } }));
                    try { stderrPump.Start(); } catch { }
                    try { p.StandardOutput.ReadToEnd(); } catch { }
                    p.WaitForExit();
                    try { stderrPump.Join(); } catch { }
                    return p.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                try { DiagLog.Write("WindowsTime.RunTool " + fileName + " " + arguments, ex); } catch { }
                return false;
            }
        }
    }
}
