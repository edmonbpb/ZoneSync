using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ZoneSync
{
    public class BlacklistManageForm : Form
    {
        public List<BlacklistEntry> ResultEntries { get; private set; }

        private ListBox _lstEntries;
        private ComboBox _cmbKind;
        private TextBox _txtCountryCode;
        private TextBox _txtCity;
        private TextBox _txtIana;
        private CheckBox _chkCurCountry;
        private CheckBox _chkCurCity;
        private CheckBox _chkCurTimeZone;
        private Button _btnAddCurrent;
        private readonly IpInfo _currentInfo;

        public BlacklistManageForm(List<BlacklistEntry> entries, IpInfo currentInfo)
        {
            _currentInfo = currentInfo != null ? currentInfo : new IpInfo();
            ResultEntries = new List<BlacklistEntry>();
            try
            {
                if (entries != null)
                {
                    foreach (BlacklistEntry e in entries)
                    {
                        if (e != null) ResultEntries.Add(CloneEntry(e));
                    }
                }
            }
            catch { }

            Text = "ZoneSync - Manage Blacklist";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 480);
            MinimumSize = new Size(520, 480);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            try { BuildUi(); } catch { }
            try { UpdateManualHint(); } catch { }
            try { RefreshList(); } catch { }
        }

        private void BuildUi()
        {
            int x = 16;
            int w = 488;
            int y = 12;

            Label lblTitle = MakeLabel(x, ref y, w, "Blacklisted locations (ZoneSync will not auto-sync these):");
            lblTitle.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);
            y += 4;

            _lstEntries = new ListBox();
            _lstEntries.Location = new Point(x, y);
            _lstEntries.Size = new Size(w, 130);
            Controls.Add(_lstEntries);
            y += _lstEntries.Height + 8;

            Button btnRemove = new Button();
            btnRemove.Text = "Remove Selected";
            btnRemove.Location = new Point(x, y);
            btnRemove.Size = new Size(160, 30);
            btnRemove.Click += delegate
            {
                try
                {
                    int idx = _lstEntries.SelectedIndex;
                    if (idx < 0 || idx >= ResultEntries.Count) return;
                    ResultEntries.RemoveAt(idx);
                    RefreshList();
                }
                catch { }
            };
            Controls.Add(btnRemove);

            Button btnClear = new Button();
            btnClear.Text = "Clear All";
            btnClear.Location = new Point(x + 168, y);
            btnClear.Size = new Size(120, 30);
            btnClear.Click += delegate
            {
                try
                {
                    if (ResultEntries.Count == 0) return;
                    DialogResult r = MessageBox.Show(this, "Remove all blacklist entries?", "ZoneSync",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (r != DialogResult.Yes) return;
                    ResultEntries.Clear();
                    RefreshList();
                }
                catch { }
            };
            Controls.Add(btnClear);
            y += 42;

            MakeLabel(x, ref y, w, "Add manually:");
            y -= 4;

            _cmbKind = new ComboBox();
            _cmbKind.Location = new Point(x, y);
            _cmbKind.Size = new Size(150, 24);
            _cmbKind.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbKind.Items.Add("Country");
            _cmbKind.Items.Add("City");
            _cmbKind.Items.Add("TimeZone");
            _cmbKind.SelectedIndex = 0;
            _cmbKind.SelectedIndexChanged += delegate { try { UpdateManualHint(); } catch { } };
            Controls.Add(_cmbKind);

            MakeSmallLabel(x + 158, y + 3, 110, "Country code:");
            _txtCountryCode = new TextBox();
            _txtCountryCode.Location = new Point(x + 272, y);
            _txtCountryCode.Size = new Size(70, 22);
            _txtCountryCode.MaxLength = 2;
            Controls.Add(_txtCountryCode);
            y += 30;

            MakeSmallLabel(x, y + 3, 110, "City:");
            _txtCity = new TextBox();
            _txtCity.Location = new Point(x + 114, y);
            _txtCity.Size = new Size(220, 22);
            Controls.Add(_txtCity);
            y += 30;

            MakeSmallLabel(x, y + 3, 110, "IANA time zone:");
            _txtIana = new TextBox();
            _txtIana.Location = new Point(x + 114, y);
            _txtIana.Size = new Size(220, 22);
            Controls.Add(_txtIana);

            Button btnAdd = new Button();
            btnAdd.Text = "Add";
            btnAdd.Location = new Point(x + 350, y);
            btnAdd.Size = new Size(100, 30);
            btnAdd.Click += delegate { try { AddManual(); } catch { } };
            Controls.Add(btnAdd);
            y += 38;

            MakeLabel(x, ref y, w, "Current VPN location:");
            y -= 4;

            bool hasCountry = _currentInfo != null && !string.IsNullOrWhiteSpace(_currentInfo.CountryCode);
            bool hasCity = _currentInfo != null && !string.IsNullOrWhiteSpace(_currentInfo.City);
            bool hasIana = _currentInfo != null && !string.IsNullOrWhiteSpace(_currentInfo.IanaTimeZone);

            _chkCurCountry = MakeCheck(x, ref y, w, "Country (" + Safe(_currentInfo != null ? _currentInfo.CountryCode : "") + ")", hasCountry);
            _chkCurCity = MakeCheck(x, ref y, w, "City (" + Safe(_currentInfo != null ? _currentInfo.City : "") + ")", hasCity && hasCountry);
            _chkCurTimeZone = MakeCheck(x, ref y, w, "Time Zone (" + Safe(_currentInfo != null ? _currentInfo.IanaTimeZone : "") + ")", hasIana);
            if (!hasCountry) _chkCurCountry.Enabled = false;
            if (!hasCity || !hasCountry) _chkCurCity.Enabled = false;
            if (!hasIana) _chkCurTimeZone.Enabled = false;

            _btnAddCurrent = new Button();
            _btnAddCurrent.Text = "Add Current VPN Location";
            _btnAddCurrent.Location = new Point(x, y);
            _btnAddCurrent.Size = new Size(220, 32);
            _btnAddCurrent.Enabled = hasCountry || hasCity || hasIana;
            _btnAddCurrent.Click += delegate { try { AddCurrentLocation(); } catch { } };
            Controls.Add(_btnAddCurrent);
            y += 42;

            Button btnClose = new Button();
            btnClose.Text = "Close";
            btnClose.Location = new Point(x, ClientSize.Height - 48);
            btnClose.Size = new Size(140, 34);
            btnClose.DialogResult = DialogResult.OK;
            btnClose.Click += delegate { try { Close(); } catch { } };
            Controls.Add(btnClose);
            CancelButton = btnClose;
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

        private void MakeSmallLabel(int x, int y, int width, string text)
        {
            Label lbl = new Label();
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(width, 20);
            lbl.Text = text;
            Controls.Add(lbl);
        }

        private CheckBox MakeCheck(int x, ref int y, int width, string text, bool isChecked)
        {
            CheckBox chk = new CheckBox();
            chk.Location = new Point(x, y);
            chk.Size = new Size(width, 24);
            chk.Text = text;
            chk.Checked = isChecked;
            Controls.Add(chk);
            y += 28;
            return chk;
        }

        private void UpdateManualHint()
        {
            try
            {
                string kind = GetSelectedKind();
                bool isCountry = kind == "Country";
                bool isCity = kind == "City";
                bool isTz = kind == "TimeZone";
                if (_txtCountryCode != null) _txtCountryCode.Enabled = isCountry || isCity;
                if (_txtCity != null) _txtCity.Enabled = isCity;
                if (_txtIana != null) _txtIana.Enabled = isTz;
            }
            catch { }
        }

        private string GetSelectedKind()
        {
            try
            {
                if (_cmbKind == null || _cmbKind.SelectedItem == null) return "Country";
                return _cmbKind.SelectedItem.ToString();
            }
            catch { return "Country"; }
        }

        private void AddManual()
        {
            try
            {
                string kind = GetSelectedKind();
                string cc = Safe(_txtCountryCode != null ? _txtCountryCode.Text : "").ToUpperInvariant();
                string city = Safe(_txtCity != null ? _txtCity.Text : "");
                string iana = Safe(_txtIana != null ? _txtIana.Text : "");

                BlacklistEntry e = new BlacklistEntry();
                e.AddedAt = DateTime.UtcNow.ToString("o");

                if (kind == "Country")
                {
                    if (cc.Length == 0) { MessageBox.Show(this, "Enter a country code (e.g. DE).", "ZoneSync"); return; }
                    e.Kind = "Country"; e.CountryCode = cc;
                }
                else if (kind == "City")
                {
                    if (cc.Length == 0 || city.Length == 0) { MessageBox.Show(this, "Enter country code and city.", "ZoneSync"); return; }
                    e.Kind = "City"; e.CountryCode = cc; e.City = city;
                }
                else if (kind == "TimeZone")
                {
                    if (iana.Length == 0) { MessageBox.Show(this, "Enter an IANA time zone (e.g. Europe/Berlin).", "ZoneSync"); return; }
                    e.Kind = "TimeZone"; e.Iana = iana;
                }
                else { return; }

                AddEntryDedupe(e);
            }
            catch { }
        }

        private void AddCurrentLocation()
        {
            try
            {
                if (_currentInfo == null) return;
                string cc = Safe(_currentInfo.CountryCode).ToUpperInvariant();
                string city = Safe(_currentInfo.City);
                string iana = Safe(_currentInfo.IanaTimeZone);

                if (_chkCurCountry != null && _chkCurCountry.Checked && cc.Length > 0)
                {
                    BlacklistEntry e = new BlacklistEntry();
                    e.Kind = "Country"; e.CountryCode = cc; e.AddedAt = DateTime.UtcNow.ToString("o");
                    AddEntryDedupe(e);
                }
                if (_chkCurCity != null && _chkCurCity.Checked && cc.Length > 0 && city.Length > 0)
                {
                    BlacklistEntry e = new BlacklistEntry();
                    e.Kind = "City"; e.CountryCode = cc; e.City = city; e.AddedAt = DateTime.UtcNow.ToString("o");
                    AddEntryDedupe(e);
                }
                if (_chkCurTimeZone != null && _chkCurTimeZone.Checked && iana.Length > 0)
                {
                    BlacklistEntry e = new BlacklistEntry();
                    e.Kind = "TimeZone"; e.Iana = iana; e.AddedAt = DateTime.UtcNow.ToString("o");
                    AddEntryDedupe(e);
                }
            }
            catch { }
        }

        private void AddEntryDedupe(BlacklistEntry e)
        {
            try
            {
                if (e == null) return;
                string key = EntryKey(e);
                foreach (BlacklistEntry x in ResultEntries)
                {
                    if (x == null) continue;
                    if (string.Equals(EntryKey(x), key, StringComparison.OrdinalIgnoreCase)) return;
                }
                ResultEntries.Add(e);
                RefreshList();
            }
            catch { }
        }

        private void RefreshList()
        {
            try
            {
                if (_lstEntries == null) return;
                _lstEntries.Items.Clear();
                foreach (BlacklistEntry e in ResultEntries)
                {
                    if (e == null) continue;
                    string t = "";
                    try { t = e.DisplayText(); } catch { }
                    _lstEntries.Items.Add(t);
                }
            }
            catch { }
        }

        private static string EntryKey(BlacklistEntry e)
        {
            try
            {
                if (e == null) return "";
                return Safe(e.Kind) + "|" + Safe(e.CountryCode) + "|" + Safe(e.City) + "|" + Safe(e.Iana);
            }
            catch { return ""; }
        }

        private static BlacklistEntry CloneEntry(BlacklistEntry e)
        {
            BlacklistEntry c = new BlacklistEntry();
            try
            {
                c.Kind = Safe(e.Kind);
                c.CountryCode = Safe(e.CountryCode);
                c.City = Safe(e.City);
                c.Iana = Safe(e.Iana);
                c.AddedAt = Safe(e.AddedAt);
            }
            catch { }
            return c;
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }
}
