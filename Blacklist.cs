using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ZoneSync
{
    // Readability only; storage uses the string Kind field.
    public enum BlacklistKind { Country, City, TimeZone }

    [DataContract]
    public class BlacklistEntry
    {
        [DataMember] public string Kind = "";
        [DataMember] public string CountryCode = "";
        [DataMember] public string City = "";
        [DataMember] public string Iana = "";
        [DataMember] public string AddedAt = "";

        public BlacklistEntry()
        {
            Kind = "";
            CountryCode = "";
            City = "";
            Iana = "";
            AddedAt = "";
        }

        // Serializer may bypass the constructor; restore safe defaults first.
        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            Kind = "";
            CountryCode = "";
            City = "";
            Iana = "";
            AddedAt = "";
        }

        public string DisplayText()
        {
            try
            {
                string kind = Kind == null ? "" : Kind.Trim();
                if (string.Equals(kind, "Country", StringComparison.OrdinalIgnoreCase))
                    return "Country: " + Safe(CountryCode);
                if (string.Equals(kind, "City", StringComparison.OrdinalIgnoreCase))
                    return "City: " + Safe(City) + ", " + Safe(CountryCode);
                if (string.Equals(kind, "TimeZone", StringComparison.OrdinalIgnoreCase))
                    return "Time Zone: " + Safe(Iana);
                // Unknown/empty kind: fall back to whatever detail is present.
                if (!string.IsNullOrEmpty(Safe(Iana))) return "Time Zone: " + Safe(Iana);
                if (!string.IsNullOrEmpty(Safe(City))) return "City: " + Safe(City) + ", " + Safe(CountryCode);
                if (!string.IsNullOrEmpty(Safe(CountryCode))) return "Country: " + Safe(CountryCode);
                return Safe(kind);
            }
            catch { return ""; }
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }

    public static class BlacklistStore
    {
        public static string DefaultPath()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(exeDir))
                    exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                return Path.Combine(exeDir, "blacklist.json");
            }
            catch { return "blacklist.json"; }
        }

        public static List<BlacklistEntry> Load(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return new List<BlacklistEntry>();

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return new List<BlacklistEntry>();

                List<BlacklistEntry> loaded;
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(List<BlacklistEntry>));
                    loaded = (List<BlacklistEntry>)ser.ReadObject(ms);
                }
                if (loaded == null) return new List<BlacklistEntry>();

                List<BlacklistEntry> result = new List<BlacklistEntry>();
                foreach (BlacklistEntry e in loaded)
                {
                    if (e == null) continue;
                    e.Kind = Safe(e.Kind);
                    e.CountryCode = Safe(e.CountryCode);
                    e.City = Safe(e.City);
                    e.Iana = Safe(e.Iana);
                    e.AddedAt = Safe(e.AddedAt);
                    result.Add(e);
                }
                return result;
            }
            catch { return new List<BlacklistEntry>(); }
        }

        public static bool Save(string path, IEnumerable<BlacklistEntry> entries)
        {
            string tmp = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;

                List<BlacklistEntry> deduped = Dedupe(entries);

                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                tmp = path + ".tmp";
                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(List<BlacklistEntry>));
                    ser.WriteObject(ms, deduped);
                    File.WriteAllBytes(tmp, ms.ToArray());
                }

                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
                return true;
            }
            catch
            {
                try { if (!string.IsNullOrEmpty(tmp) && File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }

        public static List<BlacklistEntry> LoadDefault()
        {
            return Load(DefaultPath());
        }

        public static bool SaveDefault(IEnumerable<BlacklistEntry> entries)
        {
            return Save(DefaultPath(), entries);
        }

        // Dedupe on (Kind, CountryCode, City, Iana), OrdinalIgnoreCase; first wins.
        private static List<BlacklistEntry> Dedupe(IEnumerable<BlacklistEntry> entries)
        {
            List<BlacklistEntry> result = new List<BlacklistEntry>();
            try
            {
                if (entries == null) return result;
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (BlacklistEntry e in entries)
                {
                    if (e == null) continue;
                    string key = Safe(e.Kind) + "|" + Safe(e.CountryCode) + "|" + Safe(e.City) + "|" + Safe(e.Iana);
                    if (seen.Add(key)) result.Add(e);
                }
            }
            catch { }
            return result;
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }

    public static class BlacklistMatcher
    {
        public class Result
        {
            public bool IsBlocked;
            public List<BlacklistEntry> Matches = new List<BlacklistEntry>();
            public string ConnectionKey = "";
        }

        public static Result Evaluate(IpInfo info, IEnumerable<BlacklistEntry> entries)
        {
            Result result = new Result();
            try
            {
                result.ConnectionKey = BuildConnectionKey(info);
                if (info == null || entries == null) return result;

                string countryCode = Safe(info.CountryCode);
                string city = Safe(info.City);
                string iana = Safe(info.IanaTimeZone);

                foreach (BlacklistEntry e in entries)
                {
                    if (e == null) continue;
                    string kind = Safe(e.Kind);
                    bool match = false;
                    if (string.Equals(kind, "Country", StringComparison.OrdinalIgnoreCase))
                    {
                        match = Eq(countryCode, Safe(e.CountryCode));
                    }
                    else if (string.Equals(kind, "City", StringComparison.OrdinalIgnoreCase))
                    {
                        match = Eq(countryCode, Safe(e.CountryCode)) && Eq(city, Safe(e.City));
                    }
                    else if (string.Equals(kind, "TimeZone", StringComparison.OrdinalIgnoreCase))
                    {
                        match = Eq(iana, Safe(e.Iana));
                    }
                    if (match) result.Matches.Add(e);
                }
                result.IsBlocked = result.Matches.Count > 0;
                return result;
            }
            catch
            {
                try { result.IsBlocked = result.Matches != null && result.Matches.Count > 0; } catch { }
                return result;
            }
        }

        // ip|countryCode|city|iana; missing parts are empty strings.
        public static string BuildConnectionKey(IpInfo info)
        {
            try
            {
                if (info == null) return "";
                return Safe(info.Ip) + "|" + Safe(info.CountryCode) + "|" + Safe(info.City) + "|" + Safe(info.IanaTimeZone);
            }
            catch { return ""; }
        }

        // OrdinalIgnoreCase equality; empty values never match.
        private static bool Eq(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string Safe(string s) { return s == null ? "" : s.Trim(); }
    }
}
