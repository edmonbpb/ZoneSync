using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace ZoneSync
{
    public enum VpnState { Disconnected, Connecting, Uncertain, Connected }

    public class VpnStatus
    {
        public VpnState State;
        public string AppName;   // VPN process name if any
        public string Method;    // process|adapter|proxy|ip-change|none

        public VpnStatus()
        {
            State = VpnState.Disconnected;
            AppName = null;
            Method = "none";
        }
    }

    public static class VpnDetector
    {
        // Known VPN/proxy client process name fragments (lowercase, no extension).
        private static readonly string[] KnownProcesses = new string[]
        {
            "v2ray", "hiddify", "nekoray", "clash", "sing-box", "xray",
            "wireguard", "openvpn", "protonvpn", "nordvpn", "expressvpn"
        };

        private static readonly string[] AdapterHints = new string[]
        {
            "tunnel", "vpn", "tap", "wintun"
        };

        public static VpnStatus Detect(string previousIp)
        {
            VpnStatus status = new VpnStatus();
            try
            {
                bool processFound = false;
                string processName = null;
                bool adapterUp = false;
                bool proxyOn = false;
                bool ipChanged = false;

                // 1) Known VPN process.
                try
                {
                    Process[] processes = null;
                    try
                    {
                        processes = Process.GetProcesses();
                        foreach (Process p in processes)
                        {
                            if (p == null) continue;
                            try
                            {
                                string name = null;
                                try { name = p.ProcessName; } catch { }
                                if (string.IsNullOrEmpty(name)) continue;
                                string lower = name.ToLowerInvariant();
                                foreach (string known in KnownProcesses)
                                {
                                    if (lower.IndexOf(known, StringComparison.Ordinal) >= 0)
                                    {
                                        processFound = true;
                                        processName = name;
                                        break;
                                    }
                                }
                                if (processFound) break;
                            }
                            catch { }
                        }
                    }
                    catch { }
                    finally
                    {
                        if (processes != null)
                        {
                            foreach (Process p in processes)
                            {
                                try { if (p != null) p.Dispose(); } catch { }
                            }
                        }
                    }
                }
                catch { }

                // 2) Tunnel adapter up.
                try
                {
                    NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                    foreach (NetworkInterface nic in interfaces)
                    {
                        try
                        {
                            if (nic == null) continue;
                            if (nic.OperationalStatus != OperationalStatus.Up) continue;

                            bool isTunnel = false;
                            try { isTunnel = nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel; }
                            catch { }

                            string name = "";
                            string desc = "";
                            try { name = nic.Name ?? ""; } catch { }
                            try { desc = nic.Description ?? ""; } catch { }
                            string haystack = (name + " " + desc).ToLowerInvariant();

                            bool hintMatch = false;
                            foreach (string hint in AdapterHints)
                            {
                                if (haystack.IndexOf(hint, StringComparison.Ordinal) >= 0)
                                {
                                    hintMatch = true;
                                    break;
                                }
                            }

                            if (isTunnel || hintMatch)
                            {
                                adapterUp = true;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }

                // 3) System proxy enabled (HKCU Internet Settings).
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                    {
                        if (key != null)
                        {
                            object val = key.GetValue("ProxyEnable", null);
                            if (val != null)
                            {
                                try { proxyOn = Convert.ToInt32(val) == 1; } catch { }
                            }
                        }
                    }
                }
                catch { }

                // 4) IP change: network call only when no local signal at all,
                // so the common local-check path never hits the network.
                try
                {
                    if (!adapterUp && !proxyOn
                        && !string.IsNullOrWhiteSpace(previousIp))
                    {
                        IpInfo current = null;
                        try { current = IpLocator.GetCurrent(); } catch { }
                        if (current != null && !string.IsNullOrWhiteSpace(current.Ip)
                            && !string.Equals(current.Ip.Trim(), previousIp.Trim(),
                                StringComparison.OrdinalIgnoreCase))
                        {
                            ipChanged = true;
                        }
                    }
                }
                catch { }

                if (!string.IsNullOrEmpty(processName))
                    status.AppName = processName;

                // State logic.
                VpnState state;
                if (adapterUp)
                {
                    state = VpnState.Connected;
                }
                else if (processFound && (proxyOn || ipChanged))
                {
                    state = VpnState.Connected;
                }
                else if (processFound)
                {
                    state = string.IsNullOrWhiteSpace(previousIp)
                        ? VpnState.Connecting
                        : VpnState.Uncertain;
                }
                else if (proxyOn || ipChanged)
                {
                    state = VpnState.Uncertain;
                }
                else
                {
                    state = VpnState.Disconnected;
                }
                status.State = state;

                // Method by priority: process/adapter/proxy/ip-change/none.
                if (processFound) status.Method = "process";
                else if (adapterUp) status.Method = "adapter";
                else if (proxyOn) status.Method = "proxy";
                else if (ipChanged) status.Method = "ip-change";
                else status.Method = "none";

                return status;
            }
            catch
            {
                // Never throw.
                try
                {
                    VpnStatus fallback = new VpnStatus();
                    fallback.State = VpnState.Disconnected;
                    fallback.Method = "none";
                    return fallback;
                }
                catch { return new VpnStatus(); }
            }
        }
    }
}
