# ZoneSync Documentation

ZoneSync is a small Windows tray app that keeps your **time zone** and **Windows
country/region** in sync with your VPN exit location, and asks before switching to a
location you have blacklisted. It never connects, disconnects, blocks, or restarts your
VPN.

This page indexes the documentation set. Start here to find the right topic.

## Documentation map

| Page | What it covers |
| --- | --- |
| [Installation](installation.md) | Requirements, installing from a release, SmartScreen, why elevation (UAC) is needed, verifying the version with `--selftest`, start-with-Windows, upgrade, and uninstall. |
| [Usage](usage.md) | First run, the main window and status messages, comparison logic, buttons, closing the window to the tray, tray menu and icon colors, the seven options, dry-run mode, and the local `settings.json` / `blacklist.json` files. |
| [Blacklist](blacklist.md) | Entry types (country, city, IANA time zone), `blacklist.json` storage and atomic saves, the Manage Blacklist window, the interactive warning dialog, the decision table, temporary allowance and its invalidation, repeated warnings, and edge cases. |
| [Safety rules](safety.md) | The non-negotiable rules the code enforces, exactly what the app changes and what it never touches, why the system clock is not manipulated, dry-run, geolocation accuracy limits, and failure behavior. |
| [Building from source](building.md) | Prerequisites, source layout, why `csc.exe` instead of `dotnet`, compiler flags and referenced assemblies, adding a source file, verifying a build, unit-testing the blacklist engine, and versioning. |
| [Frequently Asked Questions](faq.md) | Short answers grouped by Detection, Sync, Blacklist, Safety, and Build & Files: why the state is Uncertain, why an open VPN app changes nothing, why the time zone did not change, restore behavior, temporary vs permanent blacklist allowance, data collection, SmartScreen, DryRun, and corrupted local files. |
| [Project README](../README.md) | Feature overview, safety rules summary, blacklist behavior table, quick start, tray icon states, source layout, and limitations. |
| [Contributing](../CONTRIBUTING.md) | How to report issues and contribute changes. |
| [Security policy](../SECURITY.md) | How to report security issues and what to expect. |
| [Changelog](../CHANGELOG.md) | Release history and notable changes per version. |

## Where to start

- **New user:** read [Installation](installation.md), then [Usage](usage.md).
- **Blacklist question:** read [Blacklist](blacklist.md); quick answers are in
  [FAQ](faq.md#blacklist).
- **"Is this safe / what does it change?":** read [Safety rules](safety.md) and
  [FAQ](faq.md#safety).
- **Developer:** read [Building from source](building.md), then
  [Contributing](../CONTRIBUTING.md).

## Project files

| File | Purpose |
| --- | --- |
| [README.md](../README.md) | Project overview and feature list |
| [CONTRIBUTING.md](../CONTRIBUTING.md) | Contribution guidelines |
| [SECURITY.md](../SECURITY.md) | Security reporting policy |
| [CHANGELOG.md](../CHANGELOG.md) | Version history |
| [LICENSE](../LICENSE) | MIT license |
