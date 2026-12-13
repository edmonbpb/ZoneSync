# Security Policy

## Supported versions

| Version | Supported |
| --- | --- |
| 3.x | Yes |
| 2.x and earlier | No — please upgrade to the latest release |

Security fixes are made on the current major version. Older versions are not maintained.

## Reporting a vulnerability

Please report suspected vulnerabilities **privately** by email:

**sbedmon@gmail.com**

Do not open a public GitHub issue, discussion, or pull request for a security problem. A public report can expose other users before a fix is available.

Include as much of the following as you can:

- The ZoneSync version (shown in the window and tray title)
- Your Windows version
- Steps to reproduce, including whether ZoneSync was started as administrator
- The expected and actual behavior
- The impact you believe the issue has
- Any relevant sample file, with personal data removed

You will receive a reply once the report has been reviewed. If the report is confirmed, a fix and a release will be prepared, and the report will be credited unless you ask otherwise. Please allow reasonable time for a fix before publishing details.

## Scope

The following are considered security issues in ZoneSync:

- Arbitrary code execution, privilege escalation, or a crash caused by crafted input (a malicious geolocation response, `settings.json`, or `blacklist.json`).
- Writes to registry keys other than the documented `HKCU\Control Panel\International\Geo` and the optional `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value, or writes made without the corresponding user setting enabled.
- Any way to bypass the blacklist gate, apply a time zone or region after **No**, or reuse an approval for a different connection.
- Sending data beyond the documented geolocation requests, or transmitting local files, settings, or identifiers.
- Modifying, terminating, or blocking VPN processes, adapters, routes, or firewall rules.
- Path traversal, arbitrary file overwrite, or unintended persistence through the settings or blacklist paths.
- A denial of service that survives a restart or prevents the app from running.

## Out of scope

The following are not treated as security vulnerabilities:

- Inaccurate geolocation data, such as a wrong city, country, or time zone returned by ipwho.is or ipapi.co.
- Windows behavior after a legitimate time zone or region change (for example, apps that use the Windows country).
- Settings the user deliberately enabled, including auto-apply, run on startup, and notifications.
- A VPN provider's logging, virtual locations, or server behavior. ZoneSync cannot control a VPN service.
- Failure of `tzutil` when ZoneSync is not running with administrator rights.
- The public IP being visible to the geolocation provider. That is inherent to any IP lookup and is described below.
- SmartScreen or antivirus prompts caused by the unsigned executable. Releases are built from this source with `build.ps1`, but the binary is not code-signed.
- An attacker who can already write to the application folder or run code as your user. That attacker can replace the executable or edit its JSON files.

## What ZoneSync collects

**ZoneSync has no telemetry, no analytics, no account system, and no update checker.** It does not store tokens, passwords, VPN credentials, or browsing data.

### Network requests

To find the location of the current public IP, ZoneSync makes an HTTPS `GET` request to:

1. `https://ipwho.is/` — primary source
2. `https://ipapi.co/json/` — fallback when the primary source fails

The request has a 10-second timeout and sends the user agent `ZoneSync/1.0`. No query parameters, account identifiers, or local data are attached. As with any HTTP request, the provider can see the source IP address and standard request metadata. The returned country, city, and time zone are kept in memory and shown in the window.

There are no other network calls.

### Local files

Two JSON files may be created next to `ZoneSync.exe`:

- `settings.json` — booleans and integers for auto-detect, auto-apply, region checking, mismatch warnings, notifications, run on startup, polling intervals, and whether the blacklist is enabled.
- `blacklist.json` — blacklist entries: kind, country code, city, IANA time zone, and an added-at timestamp.

Neither file contains credentials, tokens, or history of visited locations. Blacklist saves are atomic (temporary file plus replace). ZoneSync does not write log files.

### Registry access

- Read: `HKCU\Control Panel\International\Geo` (`Name`)
- Write: the same key, only to synchronize the country/region
- Read: `HKCU\Software\Microsoft\Windows\CurrentVersion\Internet Settings` (`ProxyEnable`), used as one VPN signal
- Write: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, only when **Run on startup** is enabled

ZoneSync does not write to `HKEY_LOCAL_MACHINE` and does not request elevation through a manifest. If you start it as administrator so `tzutil` can change the time zone, it runs with those rights for the whole session.

## Handling reports

Reports are reviewed against the source in this repository. A fix is validated with a clean `build.ps1` build and the checks described in [CONTRIBUTING.md](CONTRIBUTING.md). Confirmed issues are noted in [CHANGELOG.md](CHANGELOG.md) when a fixed release is published.
