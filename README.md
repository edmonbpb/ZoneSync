# ZoneSync

A lightweight Windows tray app that keeps your Windows **time zone** and **country/region** in sync with your VPN exit location — and warns you before it does.

Built for people who switch VPN servers often and want their clock and Windows region to match the country they appear to be in.

> ZoneSync only changes Windows settings. It **never** connects, disconnects, or blocks your VPN.

## Features

- **Automatic VPN detection** — process list, tunnel adapters (TAP/TUN/Wintun), system proxy, and public IP change. A VPN app that is merely open does not count as connected.
- **Time zone sync** — maps the IANA time zone of your public IP to a Windows time zone ID and applies it with `tzutil`.
- **Region sync** — updates the Windows country/region (`Control Panel\International\Geo`) to match the VPN country.
- **Smart blacklist** — block countries, cities, or time zones you never want to switch to.
- **Interactive warning** — if the VPN lands on a blacklisted location, the app pauses and asks. Nothing changes without your consent.
- **Color tray icon** — gray (VPN off), green (in sync), red (mismatch or blacklisted), purple (temporarily allowed), orange (uncertain), blue (fetching location).
- **Start / Stop / Exit** — pause monitoring without leaving the app; closing shows a prompt to minimize to tray or quit.
- **Dry-run mode** — `--dryrun` or `ZONESYNC_DRYRUN=1` logs decisions without touching Windows.

## Safety rules

1. VPN off → no Windows setting is touched.
2. No auto "restore" when the VPN disconnects. The last synced location stays.
3. Blacklist is checked **before** any time zone or region change.
4. Closing the warning behaves like "No".
5. A "yes" is valid only for the connection it was given for. Switching servers invalidates it.
6. The VPN connection is never interrupted.

## Blacklist behavior

| Your choice | Time zone / region | Blacklist |
| --- | --- | --- |
| **Yes, Continue** | changes | unchanged |
| **Yes, Continue** + ticked entries | changes | matching entries removed |
| **No, Don't Sync** | unchanged | unchanged |
| Close (×) or Escape | unchanged | unchanged |

Blacklist entries are stored locally in `blacklist.json` next to the executable.

## Build

No .NET SDK required. The project compiles with the C# compiler included in Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Output: `ZoneSync.exe` (WinForms, requires elevation for `tzutil` and registry writes).

### Source layout

| File | Purpose |
| --- | --- |
| `Core.cs` | IP lookup (ipwho.is, ipapi.co), IANA → Windows time zone mapping, settings |
| `WindowsTime.cs` | `tzutil` and `w32tm` wrappers, dry-run switch |
| `WindowsRegion.cs` | Windows country/region registry read/write |
| `VpnDetector.cs` | VPN connection state detection |
| `Blacklist.cs` | Blacklist model, atomic JSON store, matcher |
| `BlacklistWarningForm.cs` | Consent dialog for blacklisted locations |
| `BlacklistManageForm.cs` | Blacklist editor |
| `MainForm.cs` | Tray UI, polling cycle, sync logic, blacklist gate |
| `Program.cs` | Entry point, `--selftest`, single instance |

## Testing

```powershell
.\ZoneSync.exe --selftest
```

Prints one JSON line with the detected IP, country, city, IANA zone, mapped Windows zone, current Windows zone, region, VPN state, and blacklist count.

## Limitations

- IP geolocation is approximate. VPNs with virtual locations or split tunneling can report a city that does not match the server you picked.
- Syncing the Windows region changes the country used by some apps. It does not change GPS location, language, or keyboard.
- Matching your time zone and region to an IP does not guarantee that an online service will treat your location the same way.

## License

MIT — see [LICENSE](LICENSE).
