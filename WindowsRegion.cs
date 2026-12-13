using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace ZoneSync
{
    public static class WindowsRegion
    {
        private const string GeoKeyPath = @"Control Panel\International\Geo";

        // ISO2 country code from HKCU\...\Geo "Name", or null on any failure.
        public static string Get()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GeoKeyPath))
                {
                    if (key == null) return null;
                    object value = key.GetValue("Name");
                    string name = value == null ? null : value.ToString();
                    if (string.IsNullOrWhiteSpace(name)) return null;
                    return name.Trim();
                }
            }
            catch { return null; }
        }

        public static bool Set(string iso2)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(iso2)) return false;

                if (WindowsTime.IsDryRun)
                {
                    Debug.WriteLine("[ZoneSync DryRun] Set Geo Name = \"" + iso2 + "\"");
                    return true;
                }

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GeoKeyPath, true))
                {
                    if (key == null) return false;
                    key.SetValue("Name", iso2, RegistryValueKind.String);
                    return true;
                }
            }
            catch { return false; }
        }
    }
}
