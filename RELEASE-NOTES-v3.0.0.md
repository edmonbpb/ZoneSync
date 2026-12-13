# ZoneSync v3.0.0

First public release of ZoneSync: a dependency-free Windows tray app that keeps the Windows time zone and country/region in sync with your VPN exit location — and asks before switching to a location you have blacklisted.

## Download

Download `ZoneSync.exe` below and run it. Windows 10/11 x64. No installer and no .NET SDK required. The executable is unsigned, so SmartScreen may show a warning — build it from source with `build.ps1` if you prefer.

Start it as administrator if you want time zone changes to apply. Without elevation, region updates still work but `tzutil` will refuse time zone changes.

## Highlights

- **Time zone + region sync** — maps your public IP's IANA zone to a Windows time zone ID and updates the Windows country/region to match your VPN country.
- **Smart blacklist** — block countries, cities, or IANA time zones. A blacklisted location pauses sync and asks for your decision instead of changing Windows settings silently.
- **Consent controls** — *Yes, Continue* applies the sync; ticking entries removes them from the blacklist permanently. *No, Don't Sync* (or closing the dialog) changes nothing.
- **Strict VPN detection** — an open VPN app alone is not treated as connected; ZoneSync requires a tunnel adapter, a matching proxy/IP change, and a 5-second stable connection.
- **Tray-first design** — color-coded tray icon, live clock, Start/Stop/Exit controls, and a close prompt (minimize to tray, exit, or stay).
- **Dry-run mode** — `--dryrun` or `ZONESYNC_DRYRUN=1` logs decisions without touching Windows.

## Safety rules

ZoneSync never connects, disconnects, blocks, or restarts your VPN. With the VPN off it changes nothing. When the VPN disconnects, the last synced settings stay in place — there is no automatic restore. The blacklist is checked before any time zone or region change.

## Full notes

See [CHANGELOG.md](https://github.com/edmonbpb/ZoneSync/blob/master/CHANGELOG.md) and the [documentation index](https://github.com/edmonbpb/ZoneSync/blob/master/docs/index.md).
