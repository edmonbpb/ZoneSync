using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ZoneSync
{
    public class BlacklistWarningForm : Form
    {
        public class Decision
        {
            public bool Allowed;
            public List<BlacklistEntry> RemoveOnAllow = new List<BlacklistEntry>();
            public string ConnectionKey = "";
        }

        public Decision Result { get; private set; }

        private readonly List<CheckBox> _entryChecks = new List<CheckBox>();
        private readonly List<BlacklistEntry> _entryList = new List<BlacklistEntry>();

        public BlacklistWarningForm(IpInfo info, BlacklistMatcher.Result match, string vpnAppName)
        {
            // Default decision is No; only the Yes button flips it.
            Result = new Decision();
            Result.Allowed = false;
            try { Result.ConnectionKey = match != null ? (match.ConnectionKey ?? "") : ""; } catch { }
            try { if (Result.RemoveOnAllow == null) Result.RemoveOnAllow = new List<BlacklistEntry>(); } catch { }

            Text = "ZoneSync - Blacklisted location";
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true;
            ClientSize = new Size(520, 360);
            MinimumSize = new Size(520, 360);
            MaximumSize = new Size(520, 360);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;

            try
            {
                int x = 16;
                int w = 488;
                int y = 12;

                Label title = MakeLabel(x, ref y, w, "This VPN location is on your blacklist.", true);
                title.Height = 22;

                string countryText = "-";
                string cityText = "-";
                string ianaText = "-";
                try
                {
                    if (info != null)
                    {
                        string countryName = Safe(info.Country);
                        string code = Safe(info.CountryCode);
                        countryText = countryName.Length > 0
                            ? (code.Length > 0 ? countryName + " [" + code + "]" : countryName)
                            : (code.Length > 0 ? code : "-");
                        cityText = Safe(info.City).Length > 0 ? Safe(info.City) : "-";
                        ianaText = Safe(info.IanaTimeZone).Length > 0 ? Safe(info.IanaTimeZone) : "-";
                    }
                }
                catch { }

                MakeLabel(x, ref y, w, "Country: " + countryText, false);
                MakeLabel(x, ref y, w, "City: " + cityText, false);
                MakeLabel(x, ref y, w, "Time zone (IANA): " + ianaText, false);

                if (!string.IsNullOrWhiteSpace(vpnAppName))
                    MakeLabel(x, ref y, w, "VPN app: " + vpnAppName.Trim(), false);

                y += 4;
                MakeLabel(x, ref y, w, "ZoneSync will not change your Windows time zone or region for this location.", false).Height = 36;

                try
                {
                    List<BlacklistEntry> matches = match != null ? match.Matches : null;
                    if (matches != null)
                    {
                        foreach (BlacklistEntry e in matches)
                        {
                            if (e == null) continue;
                            string text = "";
                            try { text = e.DisplayText(); } catch { }
                            if (string.IsNullOrWhiteSpace(text)) text = Safe(e.Kind);
                            _entryList.Add(e);
                            CheckBox chk = new CheckBox();
                            chk.Location = new Point(x, y);
                            chk.Size = new Size(w, 24);
                            chk.Text = "Remove this entry (" + text + ")";
                            chk.Checked = false;
                            Controls.Add(chk);
                            _entryChecks.Add(chk);
                            y += 28;
                        }
                    }
                }
                catch { }

                y += 6;
                MakeLabel(x, ref y, w, "Continue anyway? ZoneSync will keep syncing for this connection.", false);

                Button btnYes = new Button();
                btnYes.Text = "Yes, Continue";
                btnYes.Location = new Point(x, ClientSize.Height - 48);
                btnYes.Size = new Size(180, 34);
                btnYes.DialogResult = DialogResult.Yes;
                btnYes.Click += delegate
                {
                    try
                    {
                        Result.Allowed = true;
                        if (Result.RemoveOnAllow == null) Result.RemoveOnAllow = new List<BlacklistEntry>();
                        Result.RemoveOnAllow.Clear();
                        for (int i = 0; i < _entryChecks.Count && i < _entryList.Count; i++)
                        {
                            try { if (_entryChecks[i].Checked) Result.RemoveOnAllow.Add(_entryList[i]); } catch { }
                        }
                        try { Result.ConnectionKey = match != null ? (match.ConnectionKey ?? "") : ""; } catch { }
                    }
                    catch { }
                };
                Controls.Add(btnYes);
                AcceptButton = btnYes;

                Button btnNo = new Button();
                btnNo.Text = "No, Don't Sync";
                btnNo.Location = new Point(x + 196, ClientSize.Height - 48);
                btnNo.Size = new Size(180, 34);
                btnNo.DialogResult = DialogResult.No;
                btnNo.Click += delegate
                {
                    try { Result.Allowed = false; } catch { }
                    try { if (Result.RemoveOnAllow != null) Result.RemoveOnAllow.Clear(); } catch { }
                };
                Controls.Add(btnNo);
                CancelButton = btnNo;
            }
            catch { }
        }

        private Label MakeLabel(int x, ref int y, int width, string text, bool bold)
        {
            Label lbl = new Label();
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(width, 22);
            lbl.Text = text;
            try { if (bold) lbl.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold); } catch { }
            Controls.Add(lbl);
            y += 26;
            return lbl;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            try
            {
                if (e != null && e.KeyCode == Keys.Escape)
                {
                    try { Result.Allowed = false; } catch { }
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
            }
            catch { }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                // X / Escape / any non-Yes close means No (default decision).
                if (Result != null && DialogResult != DialogResult.Yes)
                {
                    Result.Allowed = false;
                    try { if (Result.RemoveOnAllow != null) Result.RemoveOnAllow.Clear(); } catch { }
                }
            }
            catch { }
            base.OnFormClosing(e);
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }
}
