# Frequently Asked Questions

Questions grouped by topic: [Detection](#detection), [Sync](#sync),
[Blacklist](#blacklist), [Safety](#safety), and [Build and Files](#build--files).
For behavior details beyond this page, see [Usage](usage.md),
[Blacklist](blacklist.md), [Safety rules](safety.md), and
[Installation](installation.md).

## Detection

### Why does ZoneSync show the VPN as "Uncertain"?

`Uncertain` is a deliberate result of the detection logic in `VpnDetector.cs`. ZoneSync
reports **Connected** only on strong evidence:

- an active tunnel adapter (an up interface whose type is `Tunnel`, or whose name or
  description contains `tunnel`, `vpn`, `tap`, or `wintun`), or
- a known VPN process together with the system proxy enabled.

`Uncertain` is returned when there is partial evidence only:

- a known VPN process is running, a previous public IP is known, but there is no tunnel
  adapter and no system proxy (the process branch in `VpnDetector.Detect`);
- the system proxy is enabled, or the public IP changed, but no known VPN process and no
  tunnel adapter were found.

In `Uncertain` the tray icon is orange, the status line reads
`VPN: uncertain - no changes applied`, and no Windows setting is touched. It usually means
one of three things: the tunnel has not come up yet, the client routes traffic without a
system proxy or tunnel adapter that ZoneSync can see, or detection cannot confirm the
connection. Connect the tunnel fully in your VPN client and wait for the next cycle
(`VpnCheckSeconds`, 3 seconds by default) before judging the state.

### v2rayN is open but nothing changes — is that a bug?

No. **An open VPN app is not a connection.** ZoneSync never treats a running process alone
as proof of an active tunnel:

- A known process (the detector looks for fragments such as `v2ray`, `xray`, `clash`,
  `sing-box`, `wireguard`, `openvpn`) with no tunnel adapter and no system proxy yields
  `Connecting` when there is no previous IP to compare against, or `Uncertain` when there
  is one. Neither state writes anything.
- Opening v2rayN, importing a subscription, or selecting a server does not by itself create
  a tunnel adapter or enable the Windows system proxy. You must actually connect (start the
  core / enable the tunnel) in the client.
- If v2rayN is connected through its TUN mode, a tunnel adapter should appear and the state
  becomes `Connected`. If it is connected in system-proxy mode, the `ProxyEnable` value is
  set and the state also becomes `Connected`.

So check the connection inside v2rayN first; ZoneSync only mirrors a connection it can
detect.

### The detected city does not match the VPN server I picked. Why?

ZoneSync does not ask your VPN client which server you selected. It asks a public IP
geolocation service (`ipwho.is`, with `ipapi.co` as fallback) where your current public IP
is registered. That database record is approximate:

- The reported city is often the datacenter or the provider's registered location, not the
  server label shown in the client.
- Virtual locations and anycast exits can geolocate to a city in a different country.
- Split tunneling can leave the lookup traffic outside the tunnel, so the service may see
  your real ISP address instead of the VPN exit.

ZoneSync syncs to the *lookup result*, not to the server name. If the lookup reports a
different city, that is the location ZoneSync will use — and the one the blacklist matcher
compares against. See [Accuracy limits of geolocation](safety.md#accuracy-limits-of-geolocation).

### Why does the status say "network error" (gold icon) even though the VPN is connected?

Gold means detection succeeded (`Connected`) but the public IP lookup failed: both
`ipwho.is` and the `ipapi.co` fallback returned nothing within the 10-second timeout, for
example because DNS or HTTPS to those services is blocked or the network is still coming
up. No location means no changes are applied; the next cycle retries. This is different
from a mismatch — the icon is gold, not red.

## Sync

### Why didn't the time zone change?

A time zone write happens only when **all** of these are true:

1. Detection state is `Connected` (see above).
2. The blacklist gate did not block the location.
3. The public IP is stable: the same IP seen in two consecutive cycles, or
   `StableSeconds` (default 5) elapsed since first observation. The first cycle with a new
   IP never writes.
4. A mismatch was detected (target Windows zone differs from `TimeZoneInfo.Local.Id`).
5. **Auto-apply time zone** (`AutoApply`) is on.
6. `tzutil.exe /s "<Windows zone id>"` succeeds — this normally requires administrator
   rights (`SeTimeZonePrivilege`). Without elevation the write fails, no clock resync is
   attempted, the re-check still sees a mismatch, and the tray icon stays red.

The region write is separate and needs no elevation: it requires **Check region** and
**Auto-fix region** to be on, and writes `HKCU\Control Panel\International\Geo` value
`Name`. One can succeed while the other fails.

The most common causes of "nothing changed" are: state `Uncertain`/`Connecting`, running
without elevation, `AutoApply` off in `settings.json`, or the IP not yet stable. Open the
main window: the status line and the `Time zone:` / `Region:` rows show which case applies.

### When the VPN disconnects, are my settings restored?

**No.** There is no automatic restore, by design. When the VPN disconnects:

- ZoneSync returns before any write, clears the temporary blacklist allowance, and leaves
  the last synchronized time zone and region exactly as they are.
- The last successfully synced location simply stays. There is no stored "original" value
  and no restore checkbox anywhere in the settings.

If you want your previous values back, set them manually, for example with `tzutil /g` and
`tzutil /s "<zone>"` from an elevated prompt (see [Uninstall](installation.md#uninstall)).

### Does ZoneSync disconnect or modify my VPN?

**Never.** ZoneSync only *reads* VPN state (processes, network adapters, the system proxy
flag) and only *writes* the Windows time zone, the clock resync, and the per-user region
value. There is no code path that kills a VPN process, disables an adapter, changes a
route, or writes VPN client configuration. The blacklist likewise gates only the Windows
settings writes; it cannot block a server, an IP address, or a connection. See
[Safety rules](safety.md#non-negotiable-rules).

### Why does the tray icon stay red?

Red has exactly two causes:

| Cause | Status line | What to do |
| --- | --- | --- |
| Mismatch remains after a cycle | `VPN: connected - mismatch` | Read the `Time zone:` / `Region:` rows. Usually a failed write (no elevation for `tzutil`) or an automatic fix disabled (`AutoApply`, `CheckRegion`, `AutoFixRegion` in `settings.json`). |
| Blacklisted location | `Blacklisted location — synchronization paused` | Decide in the warning dialog, or manage the entry under [Blacklist](#blacklist). |

Red is set regardless of the **Warn on mismatch** option; that option only controls the
balloon notification. Note that after choosing **No** in the blacklist dialog the icon
stays red and the dialog can reappear on the next connected cycle — that is expected
pausing, not a stuck write.

### What is the difference between Region, Time Zone, and GPS/location?

Three unrelated concepts that are often confused:

| Concept | What ZoneSync does | What it does not do |
| --- | --- | --- |
| **Time zone** | Sets the Windows time zone ID with `tzutil /s`, then resynchronizes the clock with `w32tm /resync /force`. Changes how the same UTC instant is displayed, machine-wide. | Does not set the clock to an arbitrary time and does not change the absolute instant. |
| **Region (country/region)** | Sets only `HKCU\Control Panel\International\Geo` value `Name` to the ISO country code, for the current user. Some apps read this value and adjust their own defaults. | Does not change display language, keyboard layout, date/number formats, or other users' settings. |
| **GPS / device location** | Nothing. ZoneSync never touches location services, sensors, or permissions, and never reads GPS. | Apps that use device location will keep using real device location. |

Syncing both values removes a local inconsistency with the VPN exit IP; it does not make
an online service treat you as being in that location. See
[What synchronization cannot guarantee](safety.md#what-synchronization-cannot-guarantee).

## Blacklist

### How do I allow a blacklisted location temporarily (just this once)?

In the warning dialog (`ZoneSync - Blacklisted location`), click **Yes, Continue** and
leave **all** `Remove this entry (...)` checkboxes unticked. Nothing is removed from
`blacklist.json`; ZoneSync stores the current connection key
(`ip|countryCode|city|iana`) in memory only and continues syncing for that connection.

A fresh location lookup is performed after **Yes**: if it fails or the key changed (new
exit IP, country, city, or IANA zone), the decision is discarded and nothing is applied.
The allowance ends when the VPN leaves the `Connected` state, when the location no longer
matches any entry, when **Manage Blacklist** is closed, when **Auto-detect VPN** is
unchecked, or when the app exits — it is never written to disk. Because the key includes
the IP address, even a new exit IP in the same city asks again. **Stop** pauses monitoring
without clearing the allowance; if the connection is unchanged when you press **Start**,
it is still allowed.

### How do I remove an entry permanently from the warning dialog?

Tick the `Remove this entry (...)` checkbox for the matching entry (one checkbox per
match, all unticked by default), then click **Yes, Continue**. After re-validation passes,
the ticked entries are removed from the in-memory list, `blacklist.json` is saved
atomically, the allowance is set, and synchronization proceeds.

Ticking an entry only has an effect together with **Yes**: ticking and then choosing
**No, Don't Sync**, pressing Escape, or closing with **X** removes nothing and applies
nothing. To remove an entry without a pending warning, use **Manage Blacklist** instead
(remove selected, or clear all after confirmation).

### The warning dialog keeps coming back. How do I stop it?

Choosing **No** (or closing with **X**/Escape) pauses synchronization for that cycle only.
While the blocked location stays connected, the next cycle (every `VpnCheckSeconds`,
3 seconds by default) can open the dialog again; only one dialog is shown at a time.
To stop the repetition:

- choose **Yes, Continue** once for that connection (temporary allowance, see above), or
- remove the entry permanently (ticked **Yes**, or **Manage Blacklist**), or
- press **Stop** / uncheck **Auto-detect VPN** to pause monitoring, or
- use the tray item **Review Blacklist Warning** to decide on your own schedule — it
  reopens the same dialog for the currently blocked location.

## Safety

### Why does ZoneSync need administrator rights (UAC)?

ZoneSync itself does not run an elevation prompt; the operations differ:

| Operation | Administrator required |
| --- | --- |
| Change the Windows time zone (`tzutil /s`) | Yes — a protected system-wide setting |
| Resynchronize the clock (`w32tm /resync /force`) | Typically yes |
| Change the country/region (`HKCU\...\Geo`) | No — a per-user value |

So start ZoneSync with **Run as administrator** if you want the time zone to change.
Without it, region sync still works, but `tzutil` fails and the dashboard reports a
persistent mismatch. One consequence: the **Run on startup** option writes a normal
`HKCU\...\Run` entry, which Windows starts *without* elevation after a reboot, until you
start the app elevated manually or via a Task Scheduler task with "Run with highest
privileges". ZoneSync does not create a scheduled task, service, or driver. See
[Why ZoneSync needs elevation (UAC)](installation.md#why-zonesync-needs-elevation-uac).

### What data does ZoneSync collect or send?

Very little, and only what it needs:

- **Network:** outbound HTTPS GET requests to `ipwho.is` (fallback `ipapi.co`) with a
  `ZoneSync/1.0` user agent, so the service can return the geolocation of your current
  public IP. That is the only network traffic; nothing listens on inbound ports.
- **Local files:** `settings.json` (options and timing values) and `blacklist.json` (the
  entries you added) next to the executable. No accounts, no telemetry, no analytics, no
  update checks, no credentials.

The temporary blacklist allowance and the last lookup live only in memory and are lost on
exit.

### Why does Windows SmartScreen warn about ZoneSync.exe?

The released executable is **not code-signed** and the project publishes no certificate or
checksum file, so Windows SmartScreen has no publisher reputation to show and warns on
first run ("Windows protected your PC"). Choose **More info → Run anyway** only if you
downloaded the file from the release page or built it yourself. If you prefer not to trust
an unsigned binary, build it locally from source with `build.ps1` — see
[Building from source](building.md). An antivirus reputation warning on a small unsigned
tray app is not, by itself, a detection of any specific behavior; the source is available
for inspection.

## Build & Files

### What is DryRun mode and how do I enable it?

Dry-run makes the three write helpers report success without executing anything, while
detection, lookup, the blacklist gate, dialogs, and mismatch evaluation all run normally:

```powershell
.\ZoneSync.exe --dryrun
$env:ZONESYNC_DRYRUN = "1"; .\ZoneSync.exe
```

In dry-run, `WindowsTime.SetZone`, `WindowsTime.SyncClock`, and `WindowsRegion.Set` return
`true` immediately (with a `Debug.WriteLine` of the intended command) and Windows is never
modified. It is the recommended way to test detection and blacklist rules.

Two limits: the intended commands go to `Debug.WriteLine`, which a release build compiles
out (no `/define:DEBUG` in `build.ps1`), so there is no log file or console output; and
because nothing really changes, the post-write re-check still sees the old values, so the
tray icon normally stays red with a mismatch. See [Dry-run mode](usage.md#dry-run-mode).

### What happens if settings.json or blacklist.json is corrupted or deleted?

Neither file can crash the app:

- **`settings.json`:** a missing, empty, unreadable, or malformed file yields the built-in
  defaults (`AppSettings.Load` never throws). Missing fields get their defaults, and
  non-positive timing values are corrected on load (`PollSeconds`/`VpnCheckSeconds` to
  30/3, negative `StableSeconds` to 5). Deleting the file while the app is closed resets
  all options to defaults on next start. Settings are re-read at the start of every cycle,
  so hand edits take effect on the next cycle.
- **`blacklist.json`:** a missing, empty, or malformed file loads as an **empty list**
  (`BlacklistStore.Load` never throws) — meaning nothing is blocked until you change the
  list again. The file is only rewritten when you actually edit the list (editor close, or
  ticked-entry removal after a valid **Yes**); loading a corrupt file never overwrites it
  by itself. Saves are atomic: write to `blacklist.json.tmp`, then replace; on error the
  temp file is deleted and the save reports failure. Duplicates are removed on save.

Both files live next to `ZoneSync.exe` and are created at runtime; they are not part of the
repository or a release download. Keep the exe in a writable folder (not
`C:\Program Files`).

### How do I verify what I am running?

- Right-click `ZoneSync.exe` → **Properties → Details**: file version `3.0.0.0`, product
  version `3.0.0`, company `edmonbpb`.
- `ZoneSync.exe --selftest > selftest.json` prints one JSON object (`ip`, `country`,
  `city`, `iana`, `windowsZone`, `currentZone`, `region`, `vpnState`, `blacklistCount`)
  and exits without changing anything. Because the exe is a GUI (`winexe`) program, its
  console output appears only when redirected to a file.
- Building from source is covered in [Building from source](building.md); the build uses
  the .NET Framework `csc.exe` via `build.ps1`, with no SDK or NuGet restore.

### Only one copy runs and the second launch does nothing. Why?

A named mutex (`ZoneSync-SingleInstance`) enforces a single instance: starting a second
copy exits immediately and silently (`Program.cs`). This also means the exe file is locked
while running, so close ZoneSync completely (**Exit**) before replacing or rebuilding it.

## Related pages

- [Usage](usage.md) — dashboard, buttons, tray icon colors, options.
- [Blacklist](blacklist.md) — entry types, warning dialog, temporary allowance.
- [Safety rules](safety.md) — enforced rules and accuracy limits.
- [Installation](installation.md) — elevation, SmartScreen, startup, uninstall.
- [Building from source](building.md) — `csc.exe` build, self-test, blacklist tests.
- [Back to documentation index](index.md)
