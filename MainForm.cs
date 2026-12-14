using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZoneSync
{
    // Evaluates mismatch between VPN (IpInfo) and current Windows settings.
    public static class MismatchEvaluator
    {
        public class Result
        {
            public bool ZoneMismatch;
            public bool RegionMismatch;
            public bool AnyMismatch;
            public string TargetWindowsZoneId;
        }

        public static Result Evaluate(IpInfo info, string currentZoneId, string currentRegionIso2, AppSettings s)
        {
            Result r = new Result();
            try
            {
                if (info == null) return r;

                string target = null;
                try { target = ZoneMapper.ToWindowsId(info.IanaTimeZone, info); } catch { }
                r.TargetWindowsZoneId = target;

                r.ZoneMismatch = !string.IsNullOrEmpty(target)
                    && !string.Equals(target ?? "", currentZoneId ?? "", StringComparison.OrdinalIgnoreCase);

                bool checkRegion = true;
                try { if (s != null) checkRegion = s.CheckRegion; } catch { }
                r.RegionMismatch = checkRegion
                    && !string.IsNullOrEmpty(info.CountryCode)
                    && !string.Equals(info.CountryCode ?? "", currentRegionIso2 ?? "", StringComparison.OrdinalIgnoreCase);

                r.AnyMismatch = r.ZoneMismatch || r.RegionMismatch;
                return r;
            }
            catch { return r; }
        }
    }

    public class MainForm : Form
    {
        private Label _lblStatus;
        private Label _lblVpnCountry;
        private Label _lblSysCountry;
        private Label _lblVpnZone;
        private Label _lblSysZone;
        private Label _lblVpnOffset;
        private Label _lblSysOffset;
        private Label _lblZoneStatus;
        private Label _lblRegionStatus;
        private Label _lblIp;
        private Label _lblCity;
        private Label _lblClock;

        private CheckBox _chkAutoDetect;
        private CheckBox _chkAutoApply;
        private CheckBox _chkAutoFixRegion;
        private CheckBox _chkCheckRegion;
        private CheckBox _chkWarnMismatch;
        private CheckBox _chkNotifications;
        private CheckBox _chkRunOnStartup;

        private Button _btnSyncNow;
        private Button _btnStart;
        private Button _btnStop;
        private Button _btnExit;
        private Button _btnManageBlacklist;

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayStartItem;
        private ToolStripMenuItem _trayStopItem;
        private ToolStripMenuItem _trayManageBlacklistItem;
        private ToolStripMenuItem _trayReviewBlacklistItem;
        private System.Windows.Forms.Timer _clockTimer;
        private System.Windows.Forms.Timer _vpnTimer;
        private System.Windows.Forms.Timer _pollTimer;

        private Icon _trayIconCurrent;

        private bool _forceExit;
        private bool _closePrompt;
        private bool _loadingSettings;
        private volatile bool _stopped;
        private int _cycleRunningInt;
        private int _forceFetchInt;

        private string _prevIp;
        private IpInfo _info;
        private readonly System.Collections.Generic.List<BlacklistEntry> _blacklist = new System.Collections.Generic.List<BlacklistEntry>();
        private string _tempAllowKey;
        private BlacklistMatcher.Result _lastBlock;
        private volatile bool _warnShowing;
        private DateTime _lastPollUtc = DateTime.MinValue;
        private string _lastWarnKey;
        private string _lastSuccessKey;
        private bool _wasMismatch;

        // Stability tracking (same IP across consecutive observations).
        private string _stableIp;
        private DateTime _stableSinceUtc = DateTime.MinValue;
        private int _stableCount;

        private static readonly Color ColorDisconnected = Color.Gray;
        private static readonly Color ColorConnectedOk = Color.Green;
        private static readonly Color ColorMismatch = Color.Red;
        private static readonly Color ColorChecking = Color.Gold;
        private static readonly Color ColorUncertain = Color.Orange;
        private static readonly Color ColorUpdating = Color.DodgerBlue;

        public MainForm()
        {
            try { InitializeComponent(); } catch { }
            try { SetupTray(); } catch { }
            try { StartTimers(); } catch { }
            try { LoadSettingsIntoUi(); } catch { }
            try
            {
                System.Collections.Generic.List<BlacklistEntry> loaded = null;
                try { loaded = BlacklistStore.LoadDefault(); } catch { }
                try
                {
                    _blacklist.Clear();
                    if (loaded != null) _blacklist.AddRange(loaded);
                }
                catch { }
            }
            catch { }
            try { RequestCycle(true); } catch { }
        }

        // ---------------- UI construction ----------------

        private void InitializeComponent()
        {
            Text = "ZoneSync v3.0.1";
            ClientSize = new Size(560, 560);
            MinimumSize = new Size(560, 560);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            int x = 16;
            int w = 528;
            int y = 12;

            _lblStatus = MakeLabel(x, ref y, w, "Status: -");
            _lblStatus.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);

            _lblClock = MakeLabel(x, ref y, w, "--:--:--");
            _lblClock.Font = new Font(Font.FontFamily, 20F, FontStyle.Bold);
            _lblClock.Height = 34;
            y += 4;

            _lblVpnCountry = MakeLabel(x, ref y, w, "VPN country: -");
            _lblSysCountry = MakeLabel(x, ref y, w, "System country: -");
            _lblVpnZone = MakeLabel(x, ref y, w, "VPN zone (target): -");
            _lblSysZone = MakeLabel(x, ref y, w, "System zone: -");
            _lblVpnOffset = MakeLabel(x, ref y, w, "VPN UTC offset: -");
            _lblSysOffset = MakeLabel(x, ref y, w, "System UTC offset: -");
            _lblZoneStatus = MakeLabel(x, ref y, w, "Time zone: -");
            _lblRegionStatus = MakeLabel(x, ref y, w, "Region: -");
            _lblIp = MakeLabel(x, ref y, w, "IP: -");
            _lblCity = MakeLabel(x, ref y, w, "City: -");

            y += 4;
            _btnSyncNow = new Button();
            _btnSyncNow.Text = "Sync now";
            _btnSyncNow.Location = new Point(x, y);
            _btnSyncNow.Size = new Size(140, 32);
            _btnSyncNow.Click += delegate { if (_stopped) return; try { RequestCycle(true); } catch { } };
            Controls.Add(_btnSyncNow);

            // Start/Stop/Exit (v2.1): Stop/Start toggle monitoring; Exit quits fully.
            _btnStart = new Button();
            _btnStart.Text = "Start";
            _btnStart.Location = new Point(x + 148, y);
            _btnStart.Size = new Size(120, 32);
            _btnStart.Enabled = false;
            _btnStart.Click += delegate { try { StartMonitoring(); } catch { } };
            Controls.Add(_btnStart);

            _btnStop = new Button();
            _btnStop.Text = "Stop";
            _btnStop.Location = new Point(x + 276, y);
            _btnStop.Size = new Size(120, 32);
            _btnStop.Enabled = true;
            _btnStop.Click += delegate { try { StopMonitoring(); } catch { } };
            Controls.Add(_btnStop);

            _btnExit = new Button();
            _btnExit.Text = "Exit";
            _btnExit.Location = new Point(x + 404, y);
            _btnExit.Size = new Size(124, 32);
            _btnExit.Enabled = true;
            _btnExit.Click += delegate { try { ExitApp(); } catch { } };
            Controls.Add(_btnExit);

            y += 44;

            _btnManageBlacklist = new Button();
            _btnManageBlacklist.Text = "Manage Blacklist";
            _btnManageBlacklist.Location = new Point(x, y);
            _btnManageBlacklist.Size = new Size(180, 32);
            _btnManageBlacklist.Click += delegate { try { OpenBlacklistManage(); } catch { } };
            Controls.Add(_btnManageBlacklist);

            y += 44;

            _chkAutoDetect = MakeCheckBox(x, ref y, w, "تشخیص خودکار VPN (Auto-detect VPN)", delegate { OnSettingChanged(); });
            _chkAutoApply = MakeCheckBox(x, ref y, w, "تغییر خودکار منطقه زمانی (Auto-apply time zone)", delegate { OnSettingChanged(); });
            _chkAutoFixRegion = MakeCheckBox(x, ref y, w, "اصلاح خودکار منطقه جغرافیایی (Auto-fix region)", delegate { OnSettingChanged(); });
            _chkCheckRegion = MakeCheckBox(x, ref y, w, "بررسی منطقه جغرافیایی ویندوز (Check region)", delegate { OnSettingChanged(); });
            _chkWarnMismatch = MakeCheckBox(x, ref y, w, "هشدار هنگام عدم هماهنگی (Warn on mismatch)", delegate { OnSettingChanged(); });
            _chkNotifications = MakeCheckBox(x, ref y, w, "اعلان‌ها (Notifications)", delegate { OnSettingChanged(); });
            _chkRunOnStartup = MakeCheckBox(x, ref y, w, "اجرا با ویندوز (Run on startup)", delegate { OnSettingChanged(); });
        }

        private Label MakeLabel(int x, ref int y, int width, string text)
        {
            Label lbl = new Label();
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(width, 22);
            lbl.Text = text;
            Controls.Add(lbl);
            y += 26;
            return lbl;
        }

        private CheckBox MakeCheckBox(int x, ref int y, int width, string text, EventHandler handler)
        {
            CheckBox chk = new CheckBox();
            chk.Location = new Point(x, y);
            chk.Size = new Size(width, 24);
            chk.Text = text;
            chk.CheckedChanged += handler;
            Controls.Add(chk);
            y += 30;
            return chk;
        }

        // ---------------- Tray ----------------

        private void SetupTray()
        {
            _trayMenu = new ContextMenuStrip();

            ToolStripMenuItem openItem = new ToolStripMenuItem("Open");
            openItem.Click += delegate { try { ShowForm(); } catch { } };

            ToolStripMenuItem syncItem = new ToolStripMenuItem("Sync now");
            syncItem.Click += delegate { if (_stopped) return; try { RequestCycle(true); } catch { } };

            _trayStartItem = new ToolStripMenuItem("Start");
            _trayStartItem.Enabled = false;
            _trayStartItem.Click += delegate { try { StartMonitoring(); } catch { } };

            _trayStopItem = new ToolStripMenuItem("Stop");
            _trayStopItem.Enabled = true;
            _trayStopItem.Click += delegate { try { StopMonitoring(); } catch { } };

            _trayManageBlacklistItem = new ToolStripMenuItem("Manage Blacklist");
            _trayManageBlacklistItem.Click += delegate { try { OpenBlacklistManage(); } catch { } };

            _trayReviewBlacklistItem = new ToolStripMenuItem("Review Blacklist Warning");
            _trayReviewBlacklistItem.Enabled = false;
            _trayReviewBlacklistItem.Click += delegate { try { ReviewBlacklistWarning(); } catch { } };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate { try { ExitApp(); } catch { } };

            _trayMenu.Items.Add(openItem);
            _trayMenu.Items.Add(syncItem);
            _trayMenu.Items.Add(_trayStartItem);
            _trayMenu.Items.Add(_trayStopItem);
            _trayMenu.Items.Add(_trayManageBlacklistItem);
            _trayMenu.Items.Add(_trayReviewBlacklistItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);
            try { _trayMenu.Opening += delegate { try { UpdateReviewTrayItem(); } catch { } }; } catch { }

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "ZoneSync v3.0.1";
            try { SetTrayIcon(ColorDisconnected); } catch { }
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { try { ShowForm(); } catch { } };
        }

        private void SetTrayIcon(Color color)
        {
            try
            {
                if (_trayIcon == null) return;
                Icon icon = null;
                try { icon = MakeCircleIcon(color); } catch { }
                if (icon == null) return;
                Icon old = _trayIconCurrent;
                try { _trayIcon.Icon = icon; } catch { }
                _trayIconCurrent = icon;
                try { if (old != null) old.Dispose(); } catch { }
            }
            catch { }
        }

        private static Icon MakeCircleIcon(Color color)
        {
            Bitmap bmp = new Bitmap(16, 16);
            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    using (SolidBrush brush = new SolidBrush(color))
                    {
                        g.FillEllipse(brush, 1, 1, 14, 14);
                    }
                }
                IntPtr h = bmp.GetHicon();
                Icon ico = Icon.FromHandle(h);
                return (Icon)ico.Clone();
            }
            finally
            {
                try { bmp.Dispose(); } catch { }
            }
        }

        private void ShowForm()
        {
            try
            {
                if (InvokeRequired)
                {
                    Invoke(new Action(ShowForm));
                    return;
                }
                Visible = true;
                ShowInTaskbar = true;
                WindowState = FormWindowState.Normal;
                BringToFront();
                Activate();
            }
            catch { }
        }

        // ---------------- Timers ----------------

        private void StartTimers()
        {
            AppSettings settings = null;
            try { settings = AppSettings.Load(); } catch { }
            if (settings == null) settings = new AppSettings();

            _clockTimer = new System.Windows.Forms.Timer();
            _clockTimer.Interval = 1000;
            _clockTimer.Tick += delegate
            {
                try { if (_lblClock != null) _lblClock.Text = DateTime.Now.ToString("HH:mm:ss"); } catch { }
            };
            _clockTimer.Start();

            int vpnSeconds = settings.VpnCheckSeconds > 0 ? settings.VpnCheckSeconds : 3;
            _vpnTimer = new System.Windows.Forms.Timer();
            _vpnTimer.Interval = vpnSeconds * 1000;
            _vpnTimer.Tick += delegate { if (_stopped) return; try { RequestCycle(false); } catch { } };
            _vpnTimer.Start();

            int pollSeconds = settings.PollSeconds > 0 ? settings.PollSeconds : 30;
            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = pollSeconds * 1000;
            _pollTimer.Tick += delegate { if (_stopped) return; try { RequestCycle(false); } catch { } };
            _pollTimer.Start();
        }

        // ---------------- Start / Stop / Exit (v2.1) ----------------

        private void UpdateStartStopEnabled()
        {
            try
            {
                bool running = !_stopped;
                if (_btnStart != null) _btnStart.Enabled = !running;
                if (_btnStop != null) _btnStop.Enabled = running;
                if (_trayStartItem != null) _trayStartItem.Enabled = !running;
                if (_trayStopItem != null) _trayStopItem.Enabled = running;
            }
            catch { }
        }

        private void StartMonitoring()
        {
            _stopped = false;
            try { if (_vpnTimer != null) _vpnTimer.Start(); } catch { }
            try { if (_pollTimer != null) _pollTimer.Start(); } catch { }
            UpdateStartStopEnabled();
            try { RequestCycle(true); } catch { }
        }

        private void StopMonitoring()
        {
            _stopped = true;
            try { if (_vpnTimer != null) _vpnTimer.Stop(); } catch { }
            try { if (_pollTimer != null) _pollTimer.Stop(); } catch { }
            try { if (_lblStatus != null) _lblStatus.Text = "Stopped — monitoring paused. No settings will be changed."; } catch { }
            try { SetTrayIcon(ColorDisconnected); } catch { }
            UpdateStartStopEnabled();
        }

        private void ExitApp()
        {
            _forceExit = true;
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
            }
            catch { }
            try { Close(); } catch { }
            try { Application.Exit(); } catch { }
        }

        private void RequestCycle(bool forceFetch)
        {
            try
            {
                if (forceFetch) Interlocked.Exchange(ref _forceFetchInt, 1);
                if (Interlocked.CompareExchange(ref _cycleRunningInt, 1, 0) != 0) return;
                try
                {
                    bool ok = false;
                    try
                    {
                        Task.Run(delegate
                        {
                            try { RunCycle(); }
                            catch { }
                            finally { Interlocked.Exchange(ref _cycleRunningInt, 0); }
                        });
                        ok = true;
                    }
                    catch { }
                    if (!ok)
                    {
                        Thread t = new Thread(new ThreadStart(delegate
                        {
                            try { RunCycle(); }
                            catch { }
                            finally { Interlocked.Exchange(ref _cycleRunningInt, 0); }
                        }));
                        t.IsBackground = true;
                        t.Start();
                    }
                }
                catch
                {
                    Interlocked.Exchange(ref _cycleRunningInt, 0);
                    Interlocked.Exchange(ref _forceFetchInt, 0);
                }
            }
            catch { Interlocked.Exchange(ref _cycleRunningInt, 0); }
        }

        // Runs off the UI thread. Only ever calls setters when State == Connected.
        private void RunCycle()
        {
            bool force = Interlocked.Exchange(ref _forceFetchInt, 0) == 1;
            try
            {
                AppSettings settings = null;
                try { settings = AppSettings.Load(); } catch { }
                if (settings == null) settings = new AppSettings();
                if (settings.VpnCheckSeconds <= 0) settings.VpnCheckSeconds = 3;
                if (settings.PollSeconds <= 0) settings.PollSeconds = 30;
                if (settings.StableSeconds < 0) settings.StableSeconds = 5;

                if (!settings.AutoDetect)
                {
                    _tempAllowKey = null;
                    string prevIpCopy = _prevIp;
                    IpInfo infoCopy = _info;
                    InvokeUi(delegate
                    {
                        try { SetTrayIcon(ColorDisconnected); } catch { }
                        try { if (_lblStatus != null) _lblStatus.Text = "Status: waiting (Auto-detect off)"; } catch { }
                        try { UpdateComparisonLabels(infoCopy, null, null, null, false, false); } catch { }
                    });
                    return;
                }

                VpnStatus st = null;
                try { st = VpnDetector.Detect(_prevIp); } catch { }
                if (st == null) st = new VpnStatus();
                if (st.State != VpnState.Connected)
                {
                    _tempAllowKey = null;
                    VpnState stateCopy = st.State;
                    string appCopy = st.AppName;
                    string methodCopy = st.Method;
                    IpInfo infoCopy = _info;
                    InvokeUi(delegate
                    {
                        try
                        {
                            if (stateCopy == VpnState.Disconnected)
                            {
                                SetTrayIcon(ColorDisconnected);
                                if (_lblStatus != null)
                                    _lblStatus.Text = "VPN: off - waiting" + AppSuffix(appCopy, methodCopy);
                            }
                            else if (stateCopy == VpnState.Uncertain)
                            {
                                SetTrayIcon(ColorUncertain);
                                if (_lblStatus != null)
                                    _lblStatus.Text = "VPN: uncertain - no changes applied" + AppSuffix(appCopy, methodCopy);
                            }
                            else // Connecting
                            {
                                SetTrayIcon(ColorUncertain);
                                if (_lblStatus != null)
                                    _lblStatus.Text = "VPN: connecting..." + AppSuffix(appCopy, methodCopy);
                            }
                        }
                        catch { }
                        try { UpdateComparisonLabels(infoCopy, null, null, null, false, false); } catch { }
                    });
                    return;
                }

                // Connected.
                IpInfo info = _info;
                bool needFetch = force || info == null
                    || _lastPollUtc == DateTime.MinValue
                    || (DateTime.UtcNow - _lastPollUtc).TotalSeconds >= settings.PollSeconds;

                if (needFetch)
                {
                    InvokeUi(delegate { try { SetTrayIcon(ColorUpdating); } catch { } });
                    IpInfo fresh = null;
                    try { fresh = IpLocator.GetCurrent(); } catch { }
                    if (fresh == null)
                    {
                        InvokeUi(delegate
                        {
                            try { SetTrayIcon(ColorChecking); } catch { }
                            try { if (_lblStatus != null) _lblStatus.Text = "VPN: connected - network error"; } catch { }
                        });
                        return;
                    }
                    info = fresh;
                    _lastPollUtc = DateTime.UtcNow;
                }
                if (info == null) return;
                _info = info;
                if (!string.IsNullOrWhiteSpace(info.Ip)) _prevIp = info.Ip.Trim();

                // Blacklist gate: before MismatchEvaluator and any SetZone/SetRegion.
                // VPN connection itself is never touched; only Windows sync is paused.
                try
                {
                    bool blacklistEnabled = false;
                    try { blacklistEnabled = settings.BlacklistEnabled; } catch { }
                    if (blacklistEnabled)
                    {
                        System.Collections.Generic.List<BlacklistEntry> freshList = null;
                        try { freshList = BlacklistStore.LoadDefault(); } catch { }
                        try { _blacklist.Clear(); if (freshList != null) _blacklist.AddRange(freshList); } catch { }

                        BlacklistMatcher.Result bm = null;
                        try { bm = BlacklistMatcher.Evaluate(info, _blacklist); } catch { }
                        if (bm != null && bm.IsBlocked)
                        {
                            bool tempAllowed = !string.IsNullOrEmpty(_tempAllowKey)
                                && string.Equals(bm.ConnectionKey ?? "", _tempAllowKey, StringComparison.OrdinalIgnoreCase);
                            if (!tempAllowed)
                            {
                                _lastBlock = bm;
                                InvokeUi(delegate
                                {
                                    try { SetTrayIcon(ColorMismatch); } catch { }
                                    try { if (_lblStatus != null) _lblStatus.Text = "Blacklisted location — synchronization paused"; } catch { }
                                    try { UpdateReviewTrayItem(); } catch { }
                                });

                                BlacklistWarningForm.Decision dec = null;
                                if (!_warnShowing)
                                {
                                    IpInfo infoForWarn = info;
                                    BlacklistMatcher.Result matchForWarn = bm;
                                    string vpnAppForWarn = null;
                                    try { vpnAppForWarn = st != null ? st.AppName : null; } catch { }
                                    try
                                    {
                                        InvokeUi(delegate
                                        {
                                            if (_warnShowing) return;
                                            _warnShowing = true;
                                            try
                                            {
                                                using (BlacklistWarningForm warn = new BlacklistWarningForm(infoForWarn, matchForWarn, vpnAppForWarn))
                                                {
                                                    try { warn.ShowDialog(this); } catch { }
                                                    try { dec = warn.Result; } catch { }
                                                }
                                            }
                                            catch { }
                                            finally { _warnShowing = false; }
                                        });
                                    }
                                    catch { _warnShowing = false; }
                                }

                                if (dec == null || !dec.Allowed)
                                {
                                    _lastBlock = bm;
                                    InvokeUi(delegate { try { UpdateReviewTrayItem(); } catch { } });
                                    return;
                                }

                                // Re-validate current connection before applying anything.
                                IpInfo rechecked = null;
                                try { rechecked = IpLocator.GetCurrent(); } catch { }
                                if (rechecked == null) return;
                                string freshKey = null;
                                try { freshKey = BlacklistMatcher.BuildConnectionKey(rechecked); } catch { }
                                if (!string.Equals(freshKey ?? "", bm.ConnectionKey ?? "", StringComparison.OrdinalIgnoreCase))
                                    return;

                                try
                                {
                                    if (dec.RemoveOnAllow != null && dec.RemoveOnAllow.Count > 0)
                                    {
                                        foreach (BlacklistEntry rem in dec.RemoveOnAllow)
                                        {
                                            if (rem == null) continue;
                                            for (int i = _blacklist.Count - 1; i >= 0; i--)
                                            {
                                                try
                                                {
                                                    if (SameEntry(_blacklist[i], rem)) _blacklist.RemoveAt(i);
                                                }
                                                catch { }
                                            }
                                        }
                                        try { BlacklistStore.SaveDefault(_blacklist); } catch { }
                                    }
                                }
                                catch { }

                                _tempAllowKey = bm.ConnectionKey;
                                _lastBlock = null;
                                InvokeUi(delegate { try { UpdateReviewTrayItem(); } catch { } });
                            }
                        }
                        else
                        {
                            _tempAllowKey = null;
                            _lastBlock = null;
                            InvokeUi(delegate { try { UpdateReviewTrayItem(); } catch { } });
                        }
                    }
                }
                catch { return; }

                // Stability: same IP twice in a row, or StableSeconds elapsed.
                bool stable = false;
                try
                {
                    string curIp = (info.Ip ?? "").Trim();
                    if (!string.IsNullOrEmpty(curIp)
                        && string.Equals(_stableIp ?? "", curIp, StringComparison.OrdinalIgnoreCase))
                    {
                        _stableCount++;
                        double elapsedSec = (DateTime.UtcNow - _stableSinceUtc).TotalSeconds;
                        stable = _stableCount >= 2 || elapsedSec >= settings.StableSeconds;
                    }
                    else
                    {
                        _stableIp = curIp;
                        _stableSinceUtc = DateTime.UtcNow;
                        _stableCount = 1;
                        stable = false;
                    }
                }
                catch { stable = true; }

                string targetZone = null;
                try { targetZone = ZoneMapper.ToWindowsId(info.IanaTimeZone, info); } catch { }
                string currentZone = null;
                try { currentZone = WindowsTime.GetCurrentZoneId(); } catch { }
                string currentRegion = null;
                try { currentRegion = WindowsRegion.Get(); } catch { }

                MismatchEvaluator.Result ev = null;
                try { ev = MismatchEvaluator.Evaluate(info, currentZone, currentRegion, settings); } catch { }
                if (ev == null) ev = new MismatchEvaluator.Result();
                if (!string.IsNullOrEmpty(targetZone)) ev.TargetWindowsZoneId = targetZone;

                bool hadMismatch = _wasMismatch;
                string warnKey = (ev.TargetWindowsZoneId ?? "") + "|" + (info.CountryCode ?? "") + "|" + (info.Ip ?? "");

                if (ev.AnyMismatch && settings.WarnMismatch
                    && !string.Equals(_lastWarnKey ?? "", warnKey, StringComparison.OrdinalIgnoreCase))
                {
                    string msg = BuildMismatchText(info, currentZone, currentRegion, ev);
                    ShowBalloon("ZoneSync - mismatch", msg);
                    _lastWarnKey = warnKey;
                    InvokeUi(delegate { try { SetTrayIcon(ColorMismatch); } catch { } });
                }

                bool applied = false;
                if (ev.AnyMismatch && stable)
                {
                    if (ev.ZoneMismatch && settings.AutoApply && !string.IsNullOrEmpty(ev.TargetWindowsZoneId))
                    {
                        bool ok = false;
                        try { ok = WindowsTime.SetZone(ev.TargetWindowsZoneId); } catch { }
                        if (ok)
                        {
                            applied = true;
                            try { WindowsTime.SyncClock(); } catch { }
                        }
                    }
                    if (ev.RegionMismatch && settings.AutoFixRegion && !string.IsNullOrEmpty(info.CountryCode))
                    {
                        bool ok = false;
                        try { ok = WindowsRegion.Set(info.CountryCode); } catch { }
                        if (ok) applied = true;
                    }
                }

                // Re-evaluate after applying.
                string zoneAfter = currentZone;
                string regionAfter = currentRegion;
                if (applied)
                {
                    try { zoneAfter = WindowsTime.GetCurrentZoneId(); } catch { }
                    try { regionAfter = WindowsRegion.Get(); } catch { }
                }
                MismatchEvaluator.Result ev2 = null;
                try { ev2 = MismatchEvaluator.Evaluate(info, zoneAfter, regionAfter, settings); } catch { }
                if (ev2 == null) ev2 = ev;
                if (!string.IsNullOrEmpty(targetZone)) ev2.TargetWindowsZoneId = targetZone;

                bool stillMismatch = ev2.AnyMismatch;
                _wasMismatch = stillMismatch;

                Color iconColor;
                if (stillMismatch)
                {
                    iconColor = ColorMismatch;
                }
                else
                {
                    iconColor = ColorConnectedOk;
                    if (hadMismatch || !string.IsNullOrEmpty(_lastWarnKey))
                    {
                        if (!string.Equals(_lastSuccessKey ?? "", warnKey, StringComparison.OrdinalIgnoreCase))
                        {
                            ShowBalloon("ZoneSync", "Settings are now in sync with VPN: "
                                + (info.Country ?? "") + " / " + (ev2.TargetWindowsZoneId ?? info.IanaTimeZone ?? ""));
                            _lastSuccessKey = warnKey;
                        }
                    }
                    _lastWarnKey = null;
                }

                string appNameCopy = st.AppName;
                string methodCopy2 = st.Method;
                IpInfo infoCopy2 = info;
                string targetCopy = ev2.TargetWindowsZoneId;
                string zoneCopy = zoneAfter;
                string regionCopy = regionAfter;
                bool zoneMismatchCopy = ev2.ZoneMismatch;
                bool regionMismatchCopy = ev2.RegionMismatch;
                bool anyMismatchCopy = stillMismatch;
                Color iconCopy = iconColor;
                InvokeUi(delegate
                {
                    try { SetTrayIcon(iconCopy); } catch { }
                    try
                    {
                        if (_lblStatus != null)
                        {
                            _lblStatus.Text = "VPN: connected"
                                + (anyMismatchCopy ? " - mismatch" : " - in sync")
                                + AppSuffix(appNameCopy, methodCopy2);
                        }
                    }
                    catch { }
                    try { UpdateComparisonLabels(infoCopy2, targetCopy, zoneCopy, regionCopy, zoneMismatchCopy, regionMismatchCopy); } catch { }
                });
            }
            catch { }
        }

        private static string AppSuffix(string appName, string method)
        {
            try
            {
                string s = "";
                if (!string.IsNullOrWhiteSpace(appName)) s += " (" + appName.Trim() + ")";
                if (!string.IsNullOrWhiteSpace(method)) s += " [" + method.Trim() + "]";
                return s;
            }
            catch { return ""; }
        }

        private static string BuildMismatchText(IpInfo info, string currentZone, string currentRegion, MismatchEvaluator.Result ev)
        {
            try
            {
                string vpnCountry = ((info.Country ?? "") + (!string.IsNullOrWhiteSpace(info.CountryCode) ? " [" + info.CountryCode + "]" : "")).Trim();
                string sysCountry = string.IsNullOrWhiteSpace(currentRegion) ? "-" : currentRegion;
                string target = ev != null && !string.IsNullOrEmpty(ev.TargetWindowsZoneId) ? ev.TargetWindowsZoneId : (info.IanaTimeZone ?? "-");
                string cur = string.IsNullOrWhiteSpace(currentZone) ? "-" : currentZone;
                return "VPN and system settings are not in sync.\n"
                    + "VPN country: " + vpnCountry + " | System country: " + sysCountry + "\n"
                    + "VPN zone: " + target + " | System zone: " + cur;
            }
            catch { return "VPN and system settings are not in sync."; }
        }

        private void UpdateComparisonLabels(IpInfo info, string targetZone, string currentZone, string currentRegion, bool zoneMismatch, bool regionMismatch)
        {
            try
            {
                if (info != null)
                {
                    string code = !string.IsNullOrWhiteSpace(info.CountryCode) ? " [" + info.CountryCode + "]" : "";
                    if (_lblVpnCountry != null) _lblVpnCountry.Text = "VPN country: " + (info.Country ?? "") + code;
                    if (_lblVpnZone != null) _lblVpnZone.Text = "VPN zone (target): " + (string.IsNullOrEmpty(targetZone)
                        ? (string.IsNullOrWhiteSpace(info.IanaTimeZone) ? "-" : info.IanaTimeZone) : targetZone);
                    if (_lblVpnOffset != null) _lblVpnOffset.Text = "VPN UTC offset: " + FormatOffset(info.OffsetSeconds);
                    if (_lblIp != null) _lblIp.Text = "IP: " + (info.Ip ?? "");
                    if (_lblCity != null)
                    {
                        string city = info.City ?? "";
                        string country = info.Country ?? "";
                        _lblCity.Text = "City: " + (city.Length > 0 && country.Length > 0 ? city + ", " + country : (city.Length > 0 ? city : country));
                    }
                }
                else
                {
                    if (_lblVpnCountry != null) _lblVpnCountry.Text = "VPN country: -";
                    if (_lblVpnZone != null) _lblVpnZone.Text = "VPN zone (target): -";
                    if (_lblVpnOffset != null) _lblVpnOffset.Text = "VPN UTC offset: -";
                    if (_lblIp != null) _lblIp.Text = "IP: -";
                    if (_lblCity != null) _lblCity.Text = "City: -";
                }

                if (currentRegion != null || info != null)
                {
                    string reg = null;
                    if (currentRegion == null) { try { reg = WindowsRegion.Get(); } catch { } }
                    else reg = currentRegion;
                    if (_lblSysCountry != null) _lblSysCountry.Text = "System country: " + (string.IsNullOrWhiteSpace(reg) ? "-" : reg);
                }
                else
                {
                    if (_lblSysCountry != null) _lblSysCountry.Text = "System country: -";
                }

                string curZone = currentZone;
                if (curZone == null && info != null) { try { curZone = WindowsTime.GetCurrentZoneId(); } catch { } }
                if (_lblSysZone != null) _lblSysZone.Text = "System zone: " + (curZone ?? "-");

                try
                {
                    int sysOffset = (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalSeconds;
                    if (_lblSysOffset != null) _lblSysOffset.Text = "System UTC offset: " + FormatOffset(sysOffset);
                }
                catch { }

                if (info != null)
                {
                    if (_lblZoneStatus != null) _lblZoneStatus.Text = "Time zone: " + (zoneMismatch ? "ناهماهنگ" : "هماهنگ");
                    if (_lblRegionStatus != null) _lblRegionStatus.Text = "Region: " + (regionMismatch ? "ناهماهنگ" : "هماهنگ");
                }
                else
                {
                    if (_lblZoneStatus != null) _lblZoneStatus.Text = "Time zone: -";
                    if (_lblRegionStatus != null) _lblRegionStatus.Text = "Region: -";
                }
            }
            catch { }
        }

        private static string FormatOffset(int seconds)
        {
            try
            {
                int sign = seconds < 0 ? -1 : 1;
                int abs = Math.Abs(seconds);
                int h = abs / 3600;
                int m = (abs % 3600) / 60;
                string s = (sign < 0 ? "-" : "+") + h.ToString("00") + ":" + m.ToString("00");
                return "UTC" + s;
            }
            catch { return "-"; }
        }

        private void InvokeUi(Action action)
        {
            try
            {
                if (action == null) return;
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    try { Invoke(action); } catch { }
                    return;
                }
                try { action(); } catch { }
            }
            catch { }
        }

        // ---------------- Settings / startup registry ----------------

        private void LoadSettingsIntoUi()
        {
            AppSettings settings = null;
            try { settings = AppSettings.Load(); } catch { }
            if (settings == null) settings = new AppSettings();

            _loadingSettings = true;
            try
            {
                if (_chkAutoDetect != null) _chkAutoDetect.Checked = settings.AutoDetect;
                if (_chkAutoApply != null) _chkAutoApply.Checked = settings.AutoApply;
                if (_chkAutoFixRegion != null) _chkAutoFixRegion.Checked = settings.AutoFixRegion;
                if (_chkCheckRegion != null) _chkCheckRegion.Checked = settings.CheckRegion;
                if (_chkWarnMismatch != null) _chkWarnMismatch.Checked = settings.WarnMismatch;
                if (_chkNotifications != null) _chkNotifications.Checked = settings.Notifications;
                if (_chkRunOnStartup != null) _chkRunOnStartup.Checked = settings.RunOnStartup;
            }
            catch { }
            finally { _loadingSettings = false; }
        }

        private void OnSettingChanged()
        {
            if (_loadingSettings) return;
            try
            {
                AppSettings settings = null;
                try { settings = AppSettings.Load(); } catch { }
                if (settings == null) settings = new AppSettings();

                if (_chkAutoDetect != null) settings.AutoDetect = _chkAutoDetect.Checked;
                if (_chkAutoApply != null) settings.AutoApply = _chkAutoApply.Checked;
                if (_chkAutoFixRegion != null) settings.AutoFixRegion = _chkAutoFixRegion.Checked;
                if (_chkCheckRegion != null) settings.CheckRegion = _chkCheckRegion.Checked;
                if (_chkWarnMismatch != null) settings.WarnMismatch = _chkWarnMismatch.Checked;
                if (_chkNotifications != null) settings.Notifications = _chkNotifications.Checked;

                bool wantStartup = _chkRunOnStartup != null && _chkRunOnStartup.Checked;
                settings.RunOnStartup = wantStartup;
                try { ApplyRunOnStartup(wantStartup); } catch { }

                try { settings.Save(AppSettings.DefaultPath()); } catch { }

                try
                {
                    if (_vpnTimer != null && settings.VpnCheckSeconds > 0)
                        _vpnTimer.Interval = settings.VpnCheckSeconds * 1000;
                }
                catch { }
                try
                {
                    if (_pollTimer != null && settings.PollSeconds > 0)
                        _pollTimer.Interval = settings.PollSeconds * 1000;
                }
                catch { }
            }
            catch { }
        }

        private void ApplyRunOnStartup(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = "";
                        try { exe = System.Reflection.Assembly.GetExecutingAssembly().Location; } catch { }
                        if (string.IsNullOrEmpty(exe)) return;
                        key.SetValue("ZoneSync", "\"" + exe + "\"");
                    }
                    else
                    {
                        try { key.DeleteValue("ZoneSync", false); } catch { }
                    }
                }
            }
            catch { }
        }

        // Entry equality on (Kind, CountryCode, City, Iana), OrdinalIgnoreCase.
        private static bool SameEntry(BlacklistEntry a, BlacklistEntry b)
        {
            try
            {
                if (a == null || b == null) return false;
                return string.Equals(a.Kind ?? "", b.Kind ?? "", StringComparison.OrdinalIgnoreCase)
                    && string.Equals((a.CountryCode ?? "").Trim(), (b.CountryCode ?? "").Trim(), StringComparison.OrdinalIgnoreCase)
                    && string.Equals((a.City ?? "").Trim(), (b.City ?? "").Trim(), StringComparison.OrdinalIgnoreCase)
                    && string.Equals((a.Iana ?? "").Trim(), (b.Iana ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private void UpdateReviewTrayItem()
        {
            try
            {
                if (_trayReviewBlacklistItem == null) return;
                bool enabled = false;
                try
                {
                    if (_lastBlock != null && _info != null)
                    {
                        BlacklistMatcher.Result bm = null;
                        try { bm = BlacklistMatcher.Evaluate(_info, _blacklist); } catch { }
                        enabled = bm != null && bm.IsBlocked;
                    }
                }
                catch { enabled = false; }
                _trayReviewBlacklistItem.Enabled = enabled;
            }
            catch { }
        }

        private void OpenBlacklistManage()
        {
            try
            {
                if (InvokeRequired) { InvokeUi(delegate { OpenBlacklistManage(); }); return; }
                System.Collections.Generic.List<BlacklistEntry> copy = new System.Collections.Generic.List<BlacklistEntry>();
                try { copy.AddRange(_blacklist); } catch { }
                using (BlacklistManageForm form = new BlacklistManageForm(copy, _info))
                {
                    try { form.ShowDialog(this); } catch { }
                    try
                    {
                        if (form.ResultEntries != null)
                        {
                            _blacklist.Clear();
                            _blacklist.AddRange(form.ResultEntries);
                        }
                    }
                    catch { }
                }
                try { BlacklistStore.SaveDefault(_blacklist); } catch { }
                _tempAllowKey = null;
                try { UpdateReviewTrayItem(); } catch { }
            }
            catch { }
        }

        private void ReviewBlacklistWarning()
        {
            try
            {
                if (InvokeRequired) { InvokeUi(delegate { ReviewBlacklistWarning(); }); return; }
                if (_warnShowing) return;
                if (_lastBlock == null || _info == null) return;
                try
                {
                    System.Collections.Generic.List<BlacklistEntry> freshList = null;
                    try { freshList = BlacklistStore.LoadDefault(); } catch { }
                    try { _blacklist.Clear(); if (freshList != null) _blacklist.AddRange(freshList); } catch { }
                    BlacklistMatcher.Result bm = null;
                    try { bm = BlacklistMatcher.Evaluate(_info, _blacklist); } catch { }
                    if (bm == null || !bm.IsBlocked) { _lastBlock = null; UpdateReviewTrayItem(); return; }
                    _lastBlock = bm;
                }
                catch { }

                string vpnApp = null;
                try { VpnStatus st = VpnDetector.Detect(_prevIp); if (st != null) vpnApp = st.AppName; } catch { }

                BlacklistWarningForm.Decision dec = null;
                _warnShowing = true;
                try
                {
                    using (BlacklistWarningForm warn = new BlacklistWarningForm(_info, _lastBlock, vpnApp))
                    {
                        try { warn.ShowDialog(this); } catch { }
                        try { dec = warn.Result; } catch { }
                    }
                }
                catch { }
                finally { _warnShowing = false; }

                if (dec == null || !dec.Allowed) { UpdateReviewTrayItem(); return; }

                IpInfo rechecked = null;
                try { rechecked = IpLocator.GetCurrent(); } catch { }
                if (rechecked == null) return;
                string freshKey = null;
                try { freshKey = BlacklistMatcher.BuildConnectionKey(rechecked); } catch { }
                string expectedKey = null;
                try { expectedKey = _lastBlock != null ? _lastBlock.ConnectionKey : null; } catch { }
                if (!string.Equals(freshKey ?? "", expectedKey ?? "", StringComparison.OrdinalIgnoreCase)) return;

                try
                {
                    if (dec.RemoveOnAllow != null && dec.RemoveOnAllow.Count > 0)
                    {
                        foreach (BlacklistEntry rem in dec.RemoveOnAllow)
                        {
                            if (rem == null) continue;
                            for (int i = _blacklist.Count - 1; i >= 0; i--)
                            {
                                try { if (SameEntry(_blacklist[i], rem)) _blacklist.RemoveAt(i); } catch { }
                            }
                        }
                        try { BlacklistStore.SaveDefault(_blacklist); } catch { }
                    }
                }
                catch { }
                _tempAllowKey = expectedKey;
                _lastBlock = null;
                UpdateReviewTrayItem();
                try { RequestCycle(true); } catch { }
            }
            catch { }
        }

        private void ShowBalloon(string title, string message)
        {
            try
            {
                InvokeUi(delegate
                {
                    try
                    {
                        AppSettings settings = null;
                        try { settings = AppSettings.Load(); } catch { }
                        if (settings != null && !settings.Notifications) return;
                        if (_trayIcon == null) return;
                        _trayIcon.ShowBalloonTip(4000, title, message, ToolTipIcon.Info);
                    }
                    catch { }
                });
            }
            catch { }
        }

        // ---------------- Form lifecycle ----------------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (!_forceExit)
                {
                    e.Cancel = true;
                    if (_closePrompt) return; // avoid nested prompt
                    _closePrompt = true;
                    DialogResult answer;
                    try
                    {
                        answer = MessageBox.Show(this,
                            "What do you want to do?\n"
                            + "Yes = Minimize to tray (keep running in background)\n"
                            + "No = Exit completely\n"
                            + "Cancel = Stay in the app",
                            "ZoneSync", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    }
                    finally { _closePrompt = false; }

                    if (answer == DialogResult.Yes)
                    {
                        Hide();
                        ShowInTaskbar = false;
                        ShowBalloon("ZoneSync", "ZoneSync is running in background.");
                    }
                    else if (answer == DialogResult.No)
                    {
                        ExitApp();
                    }
                    return;
                }
            }
            catch { }

            try { if (_clockTimer != null) { _clockTimer.Stop(); _clockTimer.Dispose(); } } catch { }
            try { if (_vpnTimer != null) { _vpnTimer.Stop(); _vpnTimer.Dispose(); } } catch { }
            try { if (_pollTimer != null) { _pollTimer.Stop(); _pollTimer.Dispose(); } } catch { }
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
            }
            catch { }
            try { if (_trayIconCurrent != null) _trayIconCurrent.Dispose(); } catch { }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    try { if (_clockTimer != null) _clockTimer.Dispose(); } catch { }
                    try { if (_vpnTimer != null) _vpnTimer.Dispose(); } catch { }
                    try { if (_pollTimer != null) _pollTimer.Dispose(); } catch { }
                    try { if (_trayIcon != null) _trayIcon.Dispose(); } catch { }
                    try { if (_trayMenu != null) _trayMenu.Dispose(); } catch { }
                    try { if (_trayIconCurrent != null) _trayIconCurrent.Dispose(); } catch { }
                }
            }
            catch { }
            base.Dispose(disposing);
        }
    }
}
