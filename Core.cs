using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ZoneSync
{
    public class IpInfo
    {
        public string Ip;
        public string Country;
        public string CountryCode;
        public string Region;
        public string City;
        public string IanaTimeZone;
        public string Org;
        public int OffsetSeconds;
        public bool IsDst;

        public IpInfo()
        {
            Ip = "";
            Country = "";
            CountryCode = "";
            Region = "";
            City = "";
            IanaTimeZone = "";
            Org = "";
            OffsetSeconds = 0;
            IsDst = false;
        }
    }

    // Best-effort diagnostic log: zonesync.log next to the exe. Never throws.
    public static class DiagLog
    {
        private const long MaxSize = 1024 * 1024; // 1 MB

        public static void Write(string where, Exception ex)
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir))
                    dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (string.IsNullOrEmpty(dir)) return;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string path = Path.Combine(dir, "zonesync.log");

                try
                {
                    FileInfo fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > MaxSize)
                    {
                        try { File.WriteAllText(path, "", Encoding.UTF8); }
                        catch { }
                    }
                }
                catch { }

                string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string loc = where == null ? "" : where;
                string exType = ex == null ? "" : ex.GetType().Name;
                string msg = ex == null ? "" : ex.Message;
                string line = ts + " [" + loc + "] " + exType + ": " + msg + Environment.NewLine;
                File.AppendAllText(path, line, Encoding.UTF8);
            }
            catch { }
        }
    }

    public static class IpLocator
    {
        private const int TimeoutMs = 10000;
        private const string UserAgentValue = "ZoneSync/1.0";

        // ---------- ipwho.is DTO ----------
        [DataContract]
        private class WhoConnection
        {
            [DataMember(Name = "org")] public string Org = null;
            [DataMember(Name = "isp")] public string Isp = null;
        }

        [DataContract]
        private class WhoTimezone
        {
            [DataMember(Name = "id")] public string Id = null;
            [DataMember(Name = "abbr")] public string Abbr = null;
            [DataMember(Name = "is_dst")] public bool IsDst = false;
            [DataMember(Name = "offset")] public int Offset = 0;
        }

        [DataContract]
        private class WhoResponse
        {
            [DataMember(Name = "success")] public bool Success = true;
            [DataMember(Name = "ip")] public string Ip = null;
            [DataMember(Name = "country")] public string Country = null;
            [DataMember(Name = "country_code")] public string CountryCode = null;
            [DataMember(Name = "region")] public string Region = null;
            [DataMember(Name = "city")] public string City = null;
            [DataMember(Name = "connection")] public WhoConnection Connection = null;
            [DataMember(Name = "timezone")] public WhoTimezone Timezone = null;
        }

        // ---------- ipapi.co DTO ----------
        [DataContract]
        private class ApiResponse
        {
            [DataMember(Name = "ip")] public string Ip = null;
            [DataMember(Name = "country_name")] public string CountryName = null;
            [DataMember(Name = "country_code")] public string CountryCode = null;
            [DataMember(Name = "region")] public string Region = null;
            [DataMember(Name = "city")] public string City = null;
            [DataMember(Name = "org")] public string Org = null;
            [DataMember(Name = "timezone")] public string Timezone = null;
            [DataMember(Name = "utc_offset")] public string UtcOffset = null;
            [DataMember(Name = "error")] public bool Error = false;
        }

        public static IpInfo GetCurrent()
        {
            try
            {
                IpInfo info = LookupViaIpWho(null);
                if (info != null) return info;
                return LookupViaIpApi(null);
            }
            catch { return null; }
        }

        public static IpInfo Lookup(string ip)
        {
            try
            {
                IpInfo info = LookupViaIpWho(ip);
                if (info != null) return info;
                return LookupViaIpApi(ip);
            }
            catch { return null; }
        }

        private static IpInfo LookupViaIpWho(string ip)
        {
            try
            {
                string url = string.IsNullOrEmpty(ip)
                    ? "https://ipwho.is/json/"
                    : "https://ipwho.is/" + Uri.EscapeDataString(ip.Trim());
                string json = HttpGet(url);
                if (string.IsNullOrEmpty(json)) return null;

                WhoResponse r = DeserializeJson<WhoResponse>(json);
                if (r == null || !r.Success) return null;

                IpInfo info = new IpInfo();
                info.Ip = Safe(r.Ip);
                info.Country = Safe(r.Country);
                info.CountryCode = Safe(r.CountryCode);
                info.Region = Safe(r.Region);
                info.City = Safe(r.City);
                if (r.Connection != null)
                    info.Org = Safe(!string.IsNullOrEmpty(r.Connection.Org) ? r.Connection.Org : r.Connection.Isp);
                if (r.Timezone != null)
                {
                    info.IanaTimeZone = Safe(r.Timezone.Id);
                    info.OffsetSeconds = r.Timezone.Offset;
                    info.IsDst = r.Timezone.IsDst;
                }
                if (string.IsNullOrEmpty(info.Ip) && string.IsNullOrEmpty(info.CountryCode) && string.IsNullOrEmpty(info.IanaTimeZone))
                    return null;
                if (string.IsNullOrEmpty(info.Ip)) info.Ip = Safe(ip);
                return info;
            }
            catch (Exception ex)
            {
                try { DiagLog.Write("IpLocator.LookupViaIpWho", ex); } catch { }
                return null;
            }
        }

        private static IpInfo LookupViaIpApi(string ip)
        {
            try
            {
                string url = string.IsNullOrEmpty(ip)
                    ? "https://ipapi.co/json/"
                    : "https://ipapi.co/" + Uri.EscapeDataString(ip.Trim()) + "/json/";
                string json = HttpGet(url);
                if (string.IsNullOrEmpty(json)) return null;

                ApiResponse r = DeserializeJson<ApiResponse>(json);
                if (r == null || r.Error) return null;

                IpInfo info = new IpInfo();
                info.Ip = Safe(r.Ip);
                info.Country = Safe(r.CountryName);
                info.CountryCode = Safe(r.CountryCode);
                info.Region = Safe(r.Region);
                info.City = Safe(r.City);
                info.Org = Safe(r.Org);
                info.IanaTimeZone = Safe(r.Timezone);
                info.OffsetSeconds = ParseUtcOffset(r.UtcOffset);
                info.IsDst = false; // ipapi.co does not report DST
                if (string.IsNullOrEmpty(info.Ip) && string.IsNullOrEmpty(info.CountryCode) && string.IsNullOrEmpty(info.IanaTimeZone))
                    return null;
                if (string.IsNullOrEmpty(info.Ip)) info.Ip = Safe(ip);
                return info;
            }
            catch (Exception ex)
            {
                try { DiagLog.Write("IpLocator.LookupViaIpApi", ex); } catch { }
                return null;
            }
        }

        private static string HttpGet(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = TimeoutMs;
            req.ReadWriteTimeout = TimeoutMs;
            req.UserAgent = UserAgentValue;
            req.Accept = "application/json";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null) return null;
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        return reader.ReadToEnd();
                }
            }
        }

        private static T DeserializeJson<T>(string json)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
                    return (T)ser.ReadObject(ms);
                }
            }
            catch { return default(T); }
        }

        // Parses ipapi.co utc_offset such as "-0600", "+0530", "0000" to seconds.
        private static int ParseUtcOffset(string s)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return 0;
                s = s.Trim();
                int sign = 1;
                if (s.StartsWith("-")) { sign = -1; s = s.Substring(1); }
                else if (s.StartsWith("+")) { s = s.Substring(1); }
                s = s.Replace(":", "");
                if (s.Length < 3) return 0;
                int hours = int.Parse(s.Substring(0, s.Length - 2));
                int minutes = int.Parse(s.Substring(s.Length - 2, 2));
                return sign * (hours * 3600 + minutes * 60);
            }
            catch { return 0; }
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }

    public static class ZoneMapper
    {
        private static readonly Dictionary<string, string> Map = BuildMap();

        private static Dictionary<string, string> BuildMap()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // Americas
            Add(m, "America/New_York", "Eastern Standard Time");
            Add(m, "America/Toronto", "Eastern Standard Time");
            Add(m, "America/Chicago", "Central Standard Time");
            Add(m, "America/Winnipeg", "Central Standard Time");
            Add(m, "America/Mexico_City", "Central Standard Time (Mexico)");
            Add(m, "America/Denver", "Mountain Standard Time");
            Add(m, "America/Phoenix", "US Mountain Standard Time");
            Add(m, "America/Los_Angeles", "Pacific Standard Time");
            Add(m, "America/Vancouver", "Pacific Standard Time");
            Add(m, "America/Anchorage", "Alaskan Standard Time");
            Add(m, "America/Juneau", "Alaskan Standard Time");
            Add(m, "America/Adak", "Hawaii-Aleutian Standard Time");
            Add(m, "Pacific/Honolulu", "Hawaiian Standard Time");
            Add(m, "America/Halifax", "Atlantic Standard Time");
            Add(m, "America/St_Johns", "Newfoundland Standard Time");
            Add(m, "America/Sao_Paulo", "E. South America Standard Time");
            Add(m, "America/Santiago", "Pacific SA Standard Time");
            Add(m, "America/Lima", "SA Pacific Standard Time");
            Add(m, "America/Bogota", "SA Pacific Standard Time");
            Add(m, "America/Caracas", "Venezuela Standard Time");
            Add(m, "America/La_Paz", "SA Western Standard Time");
            Add(m, "America/Asuncion", "Paraguay Standard Time");
            Add(m, "America/Montevideo", "Montevideo Standard Time");
            Add(m, "America/Argentina/Buenos_Aires", "Argentina Standard Time");
            Add(m, "America/Argentina/Cordoba", "Argentina Standard Time");
            Add(m, "Atlantic/Bermuda", "Atlantic Standard Time");
            Add(m, "Atlantic/Azores", "Azores Standard Time");
            Add(m, "Atlantic/Cape_Verde", "Cape Verde Standard Time");
            // Europe
            Add(m, "Europe/London", "GMT Standard Time");
            Add(m, "Europe/Dublin", "GMT Standard Time");
            Add(m, "Europe/Lisbon", "GMT Standard Time");
            Add(m, "Europe/Berlin", "W. Europe Standard Time");
            Add(m, "Europe/Paris", "Romance Standard Time");
            Add(m, "Europe/Madrid", "Romance Standard Time");
            Add(m, "Europe/Brussels", "Romance Standard Time");
            Add(m, "Europe/Amsterdam", "W. Europe Standard Time");
            Add(m, "Europe/Warsaw", "Central Europe Standard Time");
            Add(m, "Europe/Prague", "Central Europe Standard Time");
            Add(m, "Europe/Budapest", "Central Europe Standard Time");
            Add(m, "Europe/Vienna", "W. Europe Standard Time");
            Add(m, "Europe/Stockholm", "Central Europe Standard Time");
            Add(m, "Europe/Oslo", "W. Europe Standard Time");
            Add(m, "Europe/Copenhagen", "Romance Standard Time");
            Add(m, "Europe/Rome", "W. Europe Standard Time");
            Add(m, "Europe/Zurich", "W. Europe Standard Time");
            Add(m, "Europe/Athens", "GTB Standard Time");
            Add(m, "Europe/Bucharest", "GTB Standard Time");
            Add(m, "Europe/Helsinki", "FLE Standard Time");
            Add(m, "Europe/Kyiv", "FLE Standard Time");
            Add(m, "Europe/Kiev", "FLE Standard Time");
            Add(m, "Europe/Istanbul", "Turkey Standard Time");
            Add(m, "Europe/Moscow", "Russian Standard Time");
            Add(m, "Europe/Minsk", "Belarus Standard Time");
            Add(m, "Europe/Riga", "FLE Standard Time");
            Add(m, "Europe/Vilnius", "FLE Standard Time");
            Add(m, "Europe/Tallinn", "FLE Standard Time");
            Add(m, "Europe/Sofia", "GTB Standard Time");
            Add(m, "Europe/Belgrade", "Central Europe Standard Time");
            Add(m, "Europe/Iceland", "Greenwich Standard Time");
            Add(m, "Africa/Casablanca", "Morocco Standard Time");
            Add(m, "Africa/Cairo", "Egypt Standard Time");
            Add(m, "Africa/Johannesburg", "South Africa Standard Time");
            Add(m, "Africa/Lagos", "W. Central Africa Standard Time");
            Add(m, "Africa/Nairobi", "E. Africa Standard Time");
            // Middle East / Asia
            Add(m, "Asia/Tehran", "Iran Standard Time");
            Add(m, "Asia/Dubai", "Arabian Standard Time");
            Add(m, "Asia/Muscat", "Arabian Standard Time");
            Add(m, "Asia/Baku", "Azerbaijan Standard Time");
            Add(m, "Asia/Tbilisi", "Georgian Standard Time");
            Add(m, "Asia/Yerevan", "Caucasus Standard Time");
            Add(m, "Asia/Kabul", "Afghanistan Standard Time");
            Add(m, "Asia/Karachi", "Pakistan Standard Time");
            Add(m, "Asia/Kolkata", "India Standard Time");
            Add(m, "Asia/Calcutta", "India Standard Time");
            Add(m, "Asia/Colombo", "Sri Lanka Standard Time");
            Add(m, "Asia/Kathmandu", "Nepal Standard Time");
            Add(m, "Asia/Dhaka", "Bangladesh Standard Time");
            Add(m, "Asia/Bangkok", "SE Asia Standard Time");
            Add(m, "Asia/Jakarta", "SE Asia Standard Time");
            Add(m, "Asia/Singapore", "Singapore Standard Time");
            Add(m, "Asia/Kuala_Lumpur", "Singapore Standard Time");
            Add(m, "Asia/Manila", "Singapore Standard Time");
            Add(m, "Asia/Shanghai", "China Standard Time");
            Add(m, "Asia/Hong_Kong", "China Standard Time");
            Add(m, "Asia/Taipei", "Taipei Standard Time");
            Add(m, "Asia/Tokyo", "Tokyo Standard Time");
            Add(m, "Asia/Seoul", "Korea Standard Time");
            Add(m, "Asia/Ulaanbaatar", "Ulaanbaatar Standard Time");
            Add(m, "Asia/Vladivostok", "Vladivostok Standard Time");
            Add(m, "Asia/Yakutsk", "Yakutsk Standard Time");
            Add(m, "Asia/Krasnoyarsk", "N. Central Asia Standard Time");
            Add(m, "Asia/Novosibirsk", "N. Central Asia Standard Time");
            Add(m, "Asia/Omsk", "Omsk Standard Time");
            Add(m, "Asia/Yekaterinburg", "Ekaterinburg Standard Time");
            Add(m, "Asia/Magadan", "Magadan Standard Time");
            Add(m, "Asia/Almaty", "Central Asia Standard Time");
            Add(m, "Asia/Tashkent", "Central Asia Standard Time");
            Add(m, "Asia/Riyadh", "Arab Standard Time");
            Add(m, "Asia/Qatar", "Arab Standard Time");
            Add(m, "Asia/Baghdad", "Arabic Standard Time");
            Add(m, "Asia/Jerusalem", "Israel Standard Time");
            Add(m, "Asia/Beirut", "Middle East Standard Time");
            Add(m, "Asia/Damascus", "Syria Standard Time");
            Add(m, "Asia/Amman", "Jordan Standard Time");
            Add(m, "Asia/Nicosia", "GTB Standard Time");
            // Oceania
            Add(m, "Australia/Sydney", "AUS Eastern Standard Time");
            Add(m, "Australia/Melbourne", "AUS Eastern Standard Time");
            Add(m, "Australia/Brisbane", "E. Australia Standard Time");
            Add(m, "Australia/Adelaide", "Cen. Australia Standard Time");
            Add(m, "Australia/Darwin", "AUS Central Standard Time");
            Add(m, "Australia/Perth", "W. Australia Standard Time");
            Add(m, "Australia/Hobart", "Tasmania Standard Time");
            Add(m, "Pacific/Auckland", "New Zealand Standard Time");
            Add(m, "Pacific/Chatham", "New Zealand Standard Time");
            Add(m, "Pacific/Fiji", "Fiji Standard Time");
            Add(m, "Pacific/Tongatapu", "Tonga Standard Time");
            Add(m, "Pacific/Guam", "West Pacific Standard Time");
            Add(m, "Pacific/Port_Moresby", "West Pacific Standard Time");
            // UTC / aliases
            Add(m, "UTC", "UTC");
            Add(m, "Etc/UTC", "UTC");
            Add(m, "Etc/GMT", "UTC");
            Add(m, "GMT", "GMT Standard Time");
            Add(m, "US/Eastern", "Eastern Standard Time");
            Add(m, "US/Central", "Central Standard Time");
            Add(m, "US/Mountain", "Mountain Standard Time");
            Add(m, "US/Pacific", "Pacific Standard Time");
            Add(m, "Canada/Eastern", "Eastern Standard Time");
            Add(m, "Canada/Central", "Central Standard Time");
            Add(m, "Canada/Mountain", "Mountain Standard Time");
            Add(m, "Canada/Pacific", "Pacific Standard Time");
            return m;
        }

        private static void Add(Dictionary<string, string> m, string iana, string windowsId)
        {
            try { m[iana.Trim()] = windowsId; } catch { }
        }

        public static string ToWindowsId(string iana, IpInfo info)
        {
            try
            {
                string effectiveIana = iana;
                if (string.IsNullOrWhiteSpace(effectiveIana) && info != null)
                    effectiveIana = info.IanaTimeZone;

                if (!string.IsNullOrWhiteSpace(effectiveIana))
                {
                    effectiveIana = effectiveIana.Trim();
                    string mapped;
                    if (Map.TryGetValue(effectiveIana, out mapped) && !string.IsNullOrEmpty(mapped))
                        return mapped;

                    // Some systems may resolve IANA directly.
                    try
                    {
                        TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(effectiveIana);
                        return tz.Id;
                    }
                    catch { }
                }

                if (info != null)
                    return FindByOffset(info.OffsetSeconds, info.IsDst);

                return null;
            }
            catch { return null; }
        }

        public static string CurrentWindowsZoneId()
        {
            try { return TimeZoneInfo.Local.Id; }
            catch { return null; }
        }

        // Fallback: first system zone whose *current* UTC offset equals the target offset.
        // Prefer a zone whose current DST state matches info.IsDst when available.
        private static string FindByOffset(int offsetSeconds, bool isDst)
        {
            try
            {
                DateTime utcNow = DateTime.UtcNow;
                string firstOffsetMatch = null;

                foreach (TimeZoneInfo tz in TimeZoneInfo.GetSystemTimeZones())
                {
                    try
                    {
                        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
                        TimeSpan currentOffset = tz.GetUtcOffset(local);
                        if ((int)currentOffset.TotalSeconds != offsetSeconds) continue;

                        if (firstOffsetMatch == null) firstOffsetMatch = tz.Id;

                        bool zoneIsDst = false;
                        try { zoneIsDst = tz.IsDaylightSavingTime(local); } catch { }

                        if (zoneIsDst == isDst)
                            return tz.Id;
                    }
                    catch { }
                }
                return firstOffsetMatch;
            }
            catch { return null; }
        }
    }

    [DataContract]
    public class AppSettings
    {
        [DataMember] public bool AutoDetect = true;
        [DataMember] public bool AutoApply = true;
        [DataMember] public bool CheckRegion = true;
        [DataMember] public bool AutoFixRegion = true;
        [DataMember] public bool WarnMismatch = true;
        [DataMember] public bool RunOnStartup = false;
        [DataMember] public bool Notifications = true;
        [DataMember] public int PollSeconds = 30;
        [DataMember] public int StableSeconds = 5;
        [DataMember] public int VpnCheckSeconds = 3;
        [DataMember] public bool BlacklistEnabled = true;

        public AppSettings()
        {
            AutoDetect = true;
            AutoApply = true;
            CheckRegion = true;
            AutoFixRegion = true;
            WarnMismatch = true;
            RunOnStartup = false;
            Notifications = true;
            PollSeconds = 30;
            StableSeconds = 5;
            VpnCheckSeconds = 3;
            BlacklistEnabled = true;
        }

        // DataContractJsonSerializer may bypass the constructor; restore defaults first.
        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            AutoDetect = true;
            AutoApply = true;
            CheckRegion = true;
            AutoFixRegion = true;
            WarnMismatch = true;
            RunOnStartup = false;
            Notifications = true;
            PollSeconds = 30;
            StableSeconds = 5;
            VpnCheckSeconds = 3;
            BlacklistEnabled = true;
        }

        public static string DefaultPath()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(exeDir))
                    exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                return Path.Combine(exeDir, "settings.json");
            }
            catch { return "settings.json"; }
        }

        public static AppSettings Load()
        {
            return Load(DefaultPath());
        }

        public static AppSettings Load(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return new AppSettings();

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return new AppSettings();

                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppSettings));
                    AppSettings loaded = (AppSettings)ser.ReadObject(ms);
                    if (loaded == null) return new AppSettings();
                    if (loaded.PollSeconds <= 0) loaded.PollSeconds = 30;
                    if (loaded.StableSeconds < 0) loaded.StableSeconds = 5;
                    if (loaded.VpnCheckSeconds <= 0) loaded.VpnCheckSeconds = 3;
                    return loaded;
                }
            }
            catch { return new AppSettings(); }
        }

        public void Save()
        {
            Save(DefaultPath());
        }

        public void Save(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppSettings));
                    ser.WriteObject(ms, this);
                    File.WriteAllText(path, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
                }
            }
            catch { }
        }
    }
}
