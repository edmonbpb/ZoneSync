# ZoneSync

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Version](https://img.shields.io/badge/version-3.0.0-informational.svg)](CHANGELOG.md)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-lightgrey.svg)](docs/installation.md)

A small Windows tray app that keeps your **time zone** and **Windows country/region** in sync with your VPN exit location, and asks before switching to a location you have blacklisted.

> ZoneSync only changes Windows settings and its own JSON files. It never connects, disconnects, blocks, or restarts your VPN.

## Screenshots

> Screenshots are not included in this release yet. They will be added under `docs/images/` in a future version.

## Features

- **Strict VPN detection** — a known VPN process alone is not enough. ZoneSync reports *Connected* only when it sees an active tunnel adapter, or a known VPN process together with a system proxy or a changed public IP. An open VPN app by itself is reported as *Connecting* or *Uncertain*.
- **Time zone sync** — maps the IANA time zone reported for your public IP to a Windows time zone ID and applies it with `tzutil`, then resynchronizes the clock with `w32tm`.
- **Region sync** — updates the Windows country/region (`HKCU\Control Panel\International\Geo`) to match the VPN country.
- **Mismatch detection** — compares the VPN country and time zone with the current Windows values, shows a notification when they differ, and turns the tray icon red.
- **Smart blacklist** — block a country, a city, or an IANA time zone you never want to switch to.
- **Interactive warning** — a blacklisted location pauses synchronization and opens a dialog. Nothing is applied until you choose **Yes, Continue**.
- **Blacklist management** — add the current VPN location, add entries manually, remove selected entries, or clear the list.
- **Color tray icon** — gray, orange, blue, gold, green, and red states (see the table below).
- **Start / Stop / Exit** — pause monitoring without leaving the app, and close the window with a prompt to minimize or quit.
- **Dry-run mode** — `--dryrun` or `ZONESYNC_DRYRUN=1` logs the commands instead of changing Windows.
- **Small and dependency-free** — no installer, no .NET SDK, no NuGet packages. Settings and blacklist are JSON files next to the executable.

## Safety rules

1. VPN off → no Windows setting is touched.
2. There is no automatic restore when the VPN disconnects. The last synced location stays.
3. The blacklist is checked **before** any time zone or region change.
4. Closing the blacklist warning with **×** or **Escape** behaves like **No**.
5. A **Yes** is valid only for the connection it was given for. Switching servers invalidates it, and the location is re-checked before anything is applied.
6. The VPN connection is never interrupted or modified.

## Blacklist behavior

| Your choice | Time zone / region | Blacklist |
| --- | --- | --- |
| **Yes, Continue** | changes | unchanged |
| **Yes, Continue** + ticked entries | changes | matching entries removed |
| **No, Don't Sync** | unchanged | unchanged |
| Close (×) or Escape | unchanged | unchanged |

Entries are matched case-insensitively as a country code (`DE`), a city plus its country code, or an IANA time zone (`Europe/Berlin`). They are stored in `blacklist.json` next to the executable.

## Installation

### From a release

1. Download `ZoneSync.exe` from the [latest release](https://github.com/edmonbpb/ZoneSync/releases/latest).
2. Put it in a folder you can write to. ZoneSync keeps `settings.json` and `blacklist.json` next to the executable.
3. Run it. Changing the time zone calls `tzutil`, which normally needs administrator rights — start ZoneSync as administrator if time zone changes do not stick.

The executable is not code-signed, so Windows SmartScreen may ask for confirmation the first time you run it.

**Requirements:** Windows 10 or 11 with .NET Framework 4.x (included with Windows). No installer is needed.

### From source

No .NET SDK is required. The build script uses the C# compiler shipped with the .NET Framework:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The output is `ZoneSync.exe` in the repository root. See [Building from source](#building-from-source) for details.

## Quick start

1. Start ZoneSync and connect to your VPN.
2. Watch the tray icon. Blue means it is fetching your public IP; green means the time zone and region it checks match the VPN location.
3. Open the window to see the VPN and system values side by side and the live clock.
4. Right-click the tray icon and choose **Manage Blacklist** to block locations you never want to switch to.

If the tray icon stays red, open the window to see which value is out of sync. If it turns gold, the location lookup failed (network error) and the cycle will retry.

## Tray icon states

| Color | Meaning |
| --- | --- |
| Gray | VPN is off, monitoring is stopped, or auto-detect is disabled |
| Orange | VPN is connecting, or its state is uncertain |
| Blue | A public IP lookup is in progress |
| Gold | VPN is connected, but the location lookup failed |
| Green | The checked Windows settings match the VPN location |
| Red | Mismatch, or the current location is blacklisted |

## Building from source

Prerequisites:

- Windows 10 or 11
- Windows PowerShell 5.1
- .NET Framework 4.x (provides `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`)

Build:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script compiles a `winexe` from the C# sources using `csc.exe` and writes `ZoneSync.exe` next to the sources. There is no project file, no NuGet restore step, and no SDK-style build. Debug information is not emitted by the script.

To test without changing Windows settings:

```powershell
.\ZoneSync.exe --selftest
.\ZoneSync.exe --dryrun
```

## Source layout

| File | Purpose |
| --- | --- |
| `Core.cs` | IP lookup (ipwho.is with ipapi.co fallback), IANA → Windows time zone mapping, settings model |
| `WindowsTime.cs` | `tzutil` / `w32tm` wrappers and the dry-run switch |
| `WindowsRegion.cs` | Windows country/region registry read and write |
| `VpnDetector.cs` | VPN connection state detection |
| `Blacklist.cs` | Blacklist entries, atomic JSON store, matcher, connection key |
| `BlacklistWarningForm.cs` | Consent dialog for a blacklisted location |
| `BlacklistManageForm.cs` | Blacklist editor |
| `MainForm.cs` | Tray icon, polling cycle, sync logic, blacklist gate, UI |
| `Program.cs` | Entry point, `--selftest`, `--dryrun`, single-instance mutex |
| `AssemblyInfo.cs` | Assembly and version metadata |
| `build.ps1` | `csc.exe` build script |

`settings.json` and `blacklist.json` are created at runtime next to the executable and are not part of the source tree.

## Documentation

- [Installation](docs/installation.md)
- [Usage](docs/usage.md)
- [Blacklist](docs/blacklist.md)
- [Safety](docs/safety.md)
- [Building from source](docs/building.md)
- [FAQ](docs/faq.md)
- [Documentation index](docs/index.md)
- [Contributing](CONTRIBUTING.md)
- [Security policy](SECURITY.md)
- [Changelog](CHANGELOG.md)

## Limitations

- IP geolocation is approximate. Virtual locations and split tunneling can report a city that does not match the server you selected.
- Syncing the Windows region changes the country used by some apps. It does not change GPS location, language, or keyboard layout.
- Matching your time zone and region to an IP does not guarantee that an online service will treat your location the same way.
- If ZoneSync runs without administrator rights, `tzutil` may reject the time zone change. Region updates use the current user's registry and do not require elevation.
- The blacklist gates Windows settings only. It cannot and does not block a VPN server or an IP address.
- The main window uses English status text. The seven option checkboxes are labeled in Persian with the English name in parentheses.

## License

MIT — see [LICENSE](LICENSE).
