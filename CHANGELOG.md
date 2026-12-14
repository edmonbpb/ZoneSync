# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [3.0.1] - 2026-12-14

### Fixed

- Process handle leak in VPN detection: every process returned by `Process.GetProcesses()` is now disposed exactly once, including after the early exit when a known VPN process is found (`VpnDetector.cs`).
- Potential pipe deadlock in `WindowsTime.RunTool`: stderr is now drained concurrently on a background thread while stdout is read (`WindowsTime.cs`).
- Removed the duplicate `Europe/Istanbul ` zone-map entry and silenced all `CS0649` compiler warnings from the `ipwho.is`/`ipapi.co` DTO fields (`Core.cs`).
- Race condition on the sync-cycle flags (`_cycleRunning`/`_forceFetch`): entry gating and force-flag consumption are now atomic via `Interlocked` (`MainForm.cs`).

### Added

- Lightweight best-effort diagnostic log (`zonesync.log` next to the executable, capped at 1 MB) for critical failures in the time-zone tool runner and both IP lookups (`Core.cs`, `WindowsTime.cs`).

## [3.0.0] - 2026-12-13

### Added

- Smart blacklist for countries, cities, and IANA time zones (`Blacklist.cs`), stored in `blacklist.json` next to the executable.
- Case-insensitive blacklist matcher with a connection key (`ip|country|city|iana`), so a decision applies only to the connection it was made for.
- Interactive warning dialog for blacklisted locations (`BlacklistWarningForm.cs`), with **Yes, Continue** / **No, Don't Sync**, an optional "remove this entry" checkbox per matched entry, and No as the default for close or Escape.
- Blacklist management window (`BlacklistManageForm.cs`) to add the current VPN location, add entries manually, remove selected entries, and clear the list.
- Blacklist gate in the sync cycle: entries are re-read from disk and checked before the mismatch evaluation and before any time zone or region write.
- Re-validation of the current location after a **Yes**, so a server switch during the dialog cancels the decision.
- Tray menu items **Manage Blacklist** and **Review Blacklist Warning**, the latter enabled only while the current location is still blocked.
- Blacklist settings field (`BlacklistEnabled`) and `blacklistCount` in the `--selftest` JSON output.
- Version metadata (`AssemblyInfo.cs`) and versioned window and tray titles (`ZoneSync v3.0.0`).
- Atomic blacklist saves through a temporary file and replace, with de-duplication on kind, country code, city, and IANA zone.

### Changed

- The sync cycle clears the temporary allowance when the location is no longer blocked or the VPN disconnects.
- Manual **Sync now** goes through the same cycle and therefore cannot bypass the blacklist.
- Blacklist edits refresh the in-memory list and invalidate any temporary allowance.

## [2.2.0] - 2026-12-13

### Added

- Close prompt when the main window is closed with **×**: **Yes** minimizes to tray, **No** exits completely, **Cancel** stays in the app.
- Guard against nested close prompts while the confirmation dialog is open.

### Changed

- Closing the window with **×** no longer hides it silently; the user chooses what happens.
- **Exit** continues to quit fully through the Start / Stop / Exit controls and the tray menu.

## [2.1.0] - 2026-12-13

### Added

- **Start**, **Stop**, and **Exit** buttons in the main window.
- **Start** and **Stop** items in the tray menu.
- Monitoring pause: **Stop** stops the VPN-check and polling timers and shows "Stopped - monitoring paused. No settings will be changed."
- Disabled-state handling, so Start is unavailable while running and Stop is unavailable while stopped; manual sync is ignored while monitoring is stopped.

### Changed

- Exiting is now always explicit; stopping monitoring leaves the app and its tray icon running.

## [2.0.0] - 2026-12-13

### Added

- Windows country/region synchronization through `HKCU\Control Panel\International\Geo` (`WindowsRegion.cs`).
- Strict VPN detection with `Disconnected`, `Connecting`, `Uncertain`, and `Connected` states, using tunnel adapters, a known VPN process, a system proxy, and public IP changes (`VpnDetector.cs`).
- Color-coded tray icon generated in memory, with separate states for disconnected, syncing, uncertain, updating, in sync, and mismatch.
- Mismatch evaluator for the target time zone and the Windows region, with separate zone and region results.
- Mismatch notification with VPN-versus-system details and a red tray icon, de-duplicated per target zone, country, and IP.
- Comparison view with VPN and system country, time zone, and UTC offset.
- Settings for region checking, automatic region fixing, mismatch warnings, and the VPN check interval (`CheckRegion`, `AutoFixRegion`, `WarnMismatch`, `VpnCheckSeconds`).
- `--dryrun` command-line argument in addition to the `ZONESYNC_DRYRUN=1` environment variable.
- `region` and `vpnState` fields in the `--selftest` JSON output.

### Changed

- Windows settings are applied only after the VPN state is confirmed as `Connected` and the IP has been stable.
- A running VPN process without a tunnel, proxy, or IP change is reported as `Connecting` or `Uncertain`, not as connected.
- The region is fixed independently from the time zone and only when its own mismatch is detected.
- After applying changes, the result is re-evaluated to choose the final tray color and notification.

### Removed

- `RestoreOnDisconnect` and `OriginalZoneId`, along with the automatic restore logic and its checkbox.

## [1.0.0] - 2026-12-13

### Added

- Windows tray application with a single-instance mutex and a standard application tray icon.
- Public IP geolocation through ipwho.is with an ipapi.co fallback.
- IANA-to-Windows time zone mapping with a fallback based on the current UTC offset and country.
- Time zone application through `tzutil /s` and clock resynchronization through `w32tm /resync /force`.
- Live clock, VPN status, country, city, IP, current zone, and target zone in the main window.
- Automatic synchronization after IP stability (`StableSeconds`), with polling every `PollSeconds`.
- Settings in `settings.json` next to the executable, including auto-detect, auto-apply, notifications, and run on startup.
- Restore of the original time zone when the VPN disconnected (removed in 2.0.0).
- Manual **Sync now** button and tray menu item.
- Tray notifications for applied changes and restore events.
- `--selftest` JSON output and the `ZONESYNC_DRYRUN=1` dry-run environment variable.
- `build.ps1` build through the .NET Framework `csc.exe`, with no SDK or NuGet dependencies.
