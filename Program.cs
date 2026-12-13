using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZoneSync
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // --dryrun argument (in addition to env var).
            bool dryRunArg = false;
            bool selftest = false;
            try
            {
                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (a == null) continue;
                        string t = a.Trim();
                        if (t.Equals("--dryrun", StringComparison.OrdinalIgnoreCase))
                            dryRunArg = true;
                        else if (t.Equals("--selftest", StringComparison.OrdinalIgnoreCase))
                            selftest = true;
                    }
                }
            }
            catch { }

            try
            {
                if (dryRunArg || Environment.GetEnvironmentVariable("ZONESYNC_DRYRUN") == "1")
                    WindowsTime.IsDryRun = true;
            }
            catch { }

            if (selftest)
            {
                string json = "{}";
                try
                {
                    IpInfo info = null;
                    try { info = IpLocator.GetCurrent(); } catch { }

                    string windowsZone = null;
                    string currentZone = null;
                    string region = null;
                    string vpnState = "";
                    try { currentZone = ZoneMapper.CurrentWindowsZoneId(); } catch { }
                    if (info != null)
                    {
                        try { windowsZone = ZoneMapper.ToWindowsId(info.IanaTimeZone, info); } catch { }
                    }
                    try { region = WindowsRegion.Get(); } catch { }
                    try
                    {
                        VpnStatus st = null;
                        try { st = VpnDetector.Detect(null); } catch { }
                        if (st != null) vpnState = st.State.ToString();
                    }
                    catch { }

                    StringBuilder sb = new StringBuilder();
                    sb.Append("{");
                    sb.Append("\"ip\":\"").Append(EscapeJson(info != null ? info.Ip : "")).Append("\",");
                    sb.Append("\"country\":\"").Append(EscapeJson(info != null ? info.Country : "")).Append("\",");
                    sb.Append("\"city\":\"").Append(EscapeJson(info != null ? info.City : "")).Append("\",");
                    sb.Append("\"iana\":\"").Append(EscapeJson(info != null ? info.IanaTimeZone : "")).Append("\",");
                    sb.Append("\"windowsZone\":\"").Append(EscapeJson(windowsZone ?? "")).Append("\",");
                    sb.Append("\"currentZone\":\"").Append(EscapeJson(currentZone ?? "")).Append("\",");
                    sb.Append("\"region\":\"").Append(EscapeJson(region ?? "")).Append("\",");
                    sb.Append("\"vpnState\":\"").Append(EscapeJson(vpnState ?? "")).Append("\",");
                    int blacklistCount = 0;
                    try
                    {
                        List<BlacklistEntry> bl = BlacklistStore.LoadDefault();
                        blacklistCount = bl != null ? bl.Count : 0;
                    }
                    catch { }
                    sb.Append("\"blacklistCount\":").Append(blacklistCount);
                    sb.Append("}");
                    json = sb.ToString();
                }
                catch { }

                try { Console.WriteLine(json); } catch { }
                Environment.Exit(0);
                return;
            }

            bool createdNew = false;
            Mutex mutex = null;
            try
            {
                mutex = new Mutex(true, "ZoneSync-SingleInstance", out createdNew);
                if (!createdNew)
                {
                    Environment.Exit(0);
                    return;
                }
            }
            catch { }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch { }
            finally
            {
                try { if (mutex != null) mutex.Dispose(); } catch { }
            }
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"")
                    .Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        }
    }
}
