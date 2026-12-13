# Usage

This page describes the main window, the tray menu, every option, the tray icon colors, and
the local files ZoneSync writes. Installation is covered in [Installation](installation.md);
the blacklist has its own page in [Blacklist](blacklist.md).

## First run

1. Start `ZoneSync.exe`. Only one copy can run: a named mutex
   (`ZoneSync-SingleInstance`) makes a second copy exit immediately and silently.
2. The main window opens in the center of the screen and a tray icon appears.
3. The tray icon starts gray. A monitoring cycle runs immediately, then the VPN check timer
   (every 3 seconds by default) and the IP polling timer (every 30 seconds by default) keep
   running.
4. Until the first lookup succeeds, the fields show placeholders such as `Status: -`,
   `--:--:--`, and `-`.

Nothing is written to Windows settings until the VPN is detected as **Connected** and the
public IP has been stable.

## The main window

The window is a fixed 560 by 560 pixel form (not resizable, maximize disabled). Controls, in
order:

| Control | Text and content |
| --- | --- |
| Status line | `Status: ...` or `VPN: ...` — see the status table below |
| Live clock | Local time, `HH:mm:ss`, updated every second |
| VPN country | `VPN country: <country name> [<ISO2>]` |
| System country | `System country: <ISO2>` from `HKCU\Control Panel\International\Geo` (`Name`) |
| VPN zone | `VPN zone (target): <Windows time zone ID>` |
| System zone | `System zone: <Windows time zone ID>` (`TimeZoneInfo.Local.Id`) |
| VPN UTC offset | `VPN UTC offset: UTC+HH:MM` reported for the public IP |
| System UTC offset | `System UTC offset: UTC+HH:MM` of the local time zone, including current DST |
| Time zone status | `Time zone: هماهنگ` or `Time zone: ناهماهنگ` |
| Region status | `Region: هماهنگ` or `Region: ناهماهنگ` |
| IP | `IP: <public IP>` |
| City | `City: <city>, <country>` |
| Buttons | `Sync now`, `Start`, `Stop`, `Exit`, then `Manage Blacklist` on the next row |
| Options | Seven checkboxes, described below |

### Status line messages

| Message | When |
| --- | --- |
| `Status: -` | Before the first cycle has produced a result |
| `VPN: off - waiting` | VPN state `Disconnected` |
| `VPN: connecting...` | VPN state `Connecting` |
| `VPN: uncertain - no changes applied` | VPN state `Uncertain` |
| `VPN: connected - network error` | VPN is connected but the location lookup failed |
| `Blacklisted location — synchronization paused` | The current location matches a blacklist entry and synchronization is gated |
| `VPN: connected - in sync` | Connected and the checked settings match |
| `VPN: connected - mismatch` | Connected and the checked settings differ |
| `Stopped — monitoring paused. No settings will be changed.` | After **Stop** |
| `Status: waiting (Auto-detect off)` | **Auto-detect VPN** is unchecked |

For connected and uncertain states the message ends with the detected VPN application name
and the detection method, for example `VPN: connected - mismatch (v2rayN) [process]`. The
method is one of `process`, `adapter`, `proxy`, `ip-change`, or `none`.

### How the comparison is produced

The VPN side comes from the last successful IP lookup: country name and ISO code, city,
IANA time zone, and UTC offset. The target Windows zone is looked up in a built-in
IANA-to-Windows table; if the IANA identifier is not in the table, ZoneSync asks the system
directly, and as a last resort picks a Windows zone whose current UTC offset equals the
reported offset. When the IANA zone is unknown and no offset match exists, the target field
falls back to the raw IANA string.

The system side is read from the registry (`Geo\Name`) and from `TimeZoneInfo.Local`, so it
is the live value, not a cached one.

Two details matter when you read the dashboard:

- The VPN values are kept after the VPN disconnects. ZoneSync never restores the previous
  settings, so the last synchronized values simply stay.
- The `Time zone:` and `Region:` status words are filled in by a **Connected** cycle. While
  the VPN is off, uncertain, or connecting, those cycles pass the default "matched" flags,
  so the two rows can read `هماهنگ` even though no comparison has been run. Treat the tray
  icon and the status line as the authoritative state.

### Stability before applying

A change is applied only when the public IP is considered stable: the same IP was observed
in two consecutive cycles, or the configured `StableSeconds` (default 5) elapsed since the
first observation. The first cycle after a new IP appears therefore never writes anything.
This prevents a transient address during a VPN reconnect from being applied to Windows.

## Live clock

The clock is a separate one-second UI timer. It shows local time in `HH:mm:ss`, keeps
running while monitoring is stopped, and is never affected by VPN detection or by the
blacklist. Stopping the app or exiting ends it.

## Buttons

| Button | Availability | Exact behavior |
| --- | --- | --- |
| **Sync now** | Always visible; ignored while monitoring is stopped | Requests an immediate cycle with a fresh IP lookup, even if the poll interval has not elapsed. It goes through the same cycle as the timers, so the blacklist gate and the stability rule still apply |
| **Start** | Enabled only while stopped | Sets the running state, restarts both monitoring timers, updates the button states, and runs one cycle immediately |
| **Stop** | Enabled only while running | Stops both monitoring timers, sets the status line to `Stopped — monitoring paused. No settings will be changed.`, turns the tray icon gray, and swaps the enabled states. It does not close the window, does not remove the tray icon, and does not change any Windows setting |
| **Exit** | Always visible | Quits completely: hides and disposes the tray icon, closes the window, and ends the process |
| **Manage Blacklist** | Always visible | Opens the blacklist editor modally. When it closes, the edited list is saved to `blacklist.json`, the temporary allowance is cleared, and the **Review Blacklist Warning** tray item is re-evaluated |

The same **Start** and **Stop** actions exist in the tray menu, with the same enabled states.

**Stop** and **Exit** are different operations. Stop pauses monitoring and leaves the app in
the tray; Exit terminates it. Monitoring state and the in-memory temporary allowance are not
persisted, so a restart always begins running and with no allowance.

## Closing the window with X

Clicking the window close button does not hide the window silently. A dialog asks what to
do:

```text
What do you want to do?
Yes = Minimize to tray (keep running in background)
No = Exit completely
Cancel = Stay in the app
```

| Answer | Result |
| --- | --- |
| **Yes** | The window is hidden, removed from the taskbar, and a balloon says ZoneSync is running in the background. Monitoring continues |
| **No** | The app exits completely, exactly like **Exit** |
| **Cancel**, or closing the dialog | Nothing happens; the window stays open |

The balloon is only shown when **Notifications** is enabled. The minimize button of the
window is a normal minimize and keeps the window in the taskbar.

## Tray menu and icon

The tray icon is a 16 by 16 circle drawn in memory; no icon files are needed. Its tooltip is
`ZoneSync v3.0.0`. Double-clicking it opens the window. Right-clicking shows:

| Item | Action |
| --- | --- |
| **Open** | Shows and activates the main window |
| **Sync now** | Same as the button; ignored while stopped |
| **Start** | Same as the button; enabled only while stopped |
| **Stop** | Same as the button; enabled only while running |
| **Manage Blacklist** | Opens the blacklist editor |
| **Review Blacklist Warning** | Reopens the consent dialog for the location that is currently blocked. Enabled only while a blocked location is still blocked |
| **Exit** | Quits completely |

### Tray icon colors

| Color | Meaning |
| --- | --- |
| Gray | VPN is off; monitoring is stopped; or auto-detect is disabled |
| Orange | VPN is `Connecting` or `Uncertain` |
| Blue | A public IP lookup is in progress (`Sync now` or a scheduled poll) |
| Gold | VPN is connected but the location lookup failed; the next cycle retries |
| Green | The checked Windows settings match the VPN location |
| Red | A mismatch remains, or the current location is blacklisted and synchronization is paused |

Blue and gold are transient states. A red icon after a successful-looking cycle means the
re-check still found a difference, usually because a write failed (for example `tzutil`
without elevation) or because an automatic fix is disabled.

## Options

The seven checkboxes are labelled in Persian with the English name in parentheses. Every
change is applied immediately and saved to `settings.json`; the monitoring cycle also
re-reads `settings.json` at its start, so edits made to the file are picked up on the next
cycle.

| Checkbox | Setting key | Default | Effect |
| --- | --- | --- | --- |
| تشخیص خودکار VPN (Auto-detect VPN) | `AutoDetect` | on | Main switch. When off, no VPN detection and no lookup runs, the tray icon is gray, the status line reads `Status: waiting (Auto-detect off)`, and the temporary allowance is cleared |
| تغییر خودکار منطقه زمانی (Auto-apply time zone) | `AutoApply` | on | Allows `tzutil /s` for a detected zone mismatch. When off, the mismatch is still detected and still shown, but the time zone is never written, so the icon can stay red |
| اصلاح خودکار منطقه جغرافیایی (Auto-fix region) | `AutoFixRegion` | on | Allows the registry write for a region mismatch. Independent of the time zone setting |
| بررسی منطقه جغرافیایی ویندوز (Check region) | `CheckRegion` | on | Enables region comparison at all. When off, the region is never compared and never fixed, and the status shows `Region: هماهنگ` |
| هشدار هنگام عدم هماهنگی (Warn on mismatch) | `WarnMismatch` | on | Enables the mismatch balloon. Once per distinct mismatch key (`target zone | country code | IP`); the red icon is set regardless of this option |
| اعلان‌ها (Notifications) | `Notifications` | on | Enables all balloons: mismatch, "settings are now in sync", and "running in background" |
| اجرا با ویندوز (Run on startup) | `RunOnStartup` | off | Writes or deletes the `ZoneSync` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` immediately |

A region mismatch is fixed only when both **Check region** and **Auto-fix region** are on.
A time zone mismatch is fixed only when **Auto-apply time zone** is on. Turning
**Auto-apply time zone** or **Auto-fix region** off leaves detection, warnings, and the red
icon in place; it only blocks the write.

There is no checkbox for the blacklist switch. `BlacklistEnabled` (default `true`) exists in
`settings.json`; setting it to `false` disables the blacklist gate entirely while keeping the
stored entries. Because each cycle re-reads the file, the change takes effect on the next
cycle.

### Options that exist only in settings.json

`settings.json` also holds three timing values with no user interface:

| Key | Default | Meaning |
| --- | --- | --- |
| `PollSeconds` | 30 | Minimum interval between public IP lookups while connected |
| `StableSeconds` | 5 | Time the same IP must persist before a change may be applied |
| `VpnCheckSeconds` | 3 | Interval of the local VPN state check |

Negative or zero values are corrected to safe defaults when the file is loaded
(`PollSeconds` and `VpnCheckSeconds` to 30 and 3; `StableSeconds` to 5 when negative).

## Dry-run mode

Dry-run makes the app behave as if every write succeeded, without touching Windows. Enable
it before the process starts, either way:

```powershell
.\ZoneSync.exe --dryrun
```

```powershell
$env:ZONESYNC_DRYRUN = "1"
.\ZoneSync.exe
```

In dry-run, `tzutil`, `w32tm`, and the region registry write are skipped and reported as
successful. VPN detection, the IP lookup, the blacklist gate, and the warning dialog all run
normally, so it is a safe way to test detection and blacklist rules.

Two limits are worth knowing:

- The intended commands are written with `Debug.WriteLine`. A release build (the shipped
  exe, and `build.ps1`, which does not define `DEBUG`) compiles those calls out, so there is
  no log file and no console output. The observable effect is only that Windows settings
  stay as they are.
- Because nothing is really changed, the re-check after a "successful" dry-run write still
  sees the old values, so the tray icon normally stays red with a mismatch.

## Local files

Both files live in the same folder as `ZoneSync.exe` and are created on demand.

| File | Written when | Content |
| --- | --- | --- |
| `settings.json` | Any option change | One JSON object with the settings fields |
| `blacklist.json` | The blacklist editor closes, or entries are removed from the warning dialog | A JSON array of blacklist entries, written atomically on save |

`settings.json` uses the field names as keys, for example:

```json
{"AutoApply":true,"AutoDetect":true,"AutoFixRegion":true,"CheckRegion":true,"Notifications":true,"PollSeconds":30,"RunOnStartup":false,"StableSeconds":5,"VpnCheckSeconds":3,"WarnMismatch":true,"BlacklistEnabled":true}
```

Missing fields get their defaults, so an older file keeps working after an upgrade. A
missing, empty, or unreadable file simply means defaults; the app never fails to start
because of it. Deleting `settings.json` while the app is closed resets all options to their
defaults on the next start.

`blacklist.json` is described in [Blacklist](blacklist.md#storage). Both files contain no
credentials or personal data beyond the VPN location entries you added yourself.

## Typical workflows

**First sync with a VPN running**

1. Start ZoneSync elevated, then connect the VPN.
2. Watch the icon: blue while the IP is looked up, orange while the tunnel is still coming
   up, then green or red.
3. If red, read the two comparison rows to see whether the zone, the region, or both differ.

**Pause monitoring without exiting**

1. Choose **Stop**. The icon turns gray and the status line confirms that nothing will be
   changed.
2. Choose **Start** when you want it back; one cycle runs immediately.

**Change the blacklist while running**

1. Choose **Manage Blacklist**, edit the list, close the window.
2. The list is saved and the temporary allowance is cleared, so the next cycle re-evaluates
   the current location against the new rules.

## Related pages

- [Blacklist](blacklist.md)
- [Safety rules](safety.md)
- [FAQ](faq.md)
- [Back to documentation index](index.md)
