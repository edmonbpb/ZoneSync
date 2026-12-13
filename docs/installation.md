# Installation

ZoneSync is a single Windows executable. There is no installer, no Windows service, no
driver, and no setup wizard. Copy `ZoneSync.exe` into a folder, run it, and it manages its
own two JSON files next to the executable.

## Requirements

| Item | Requirement |
| --- | --- |
| Windows | Windows 10 or Windows 11, 64-bit |
| .NET Framework | 4.x, included with Windows (the build uses the framework compiler at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) |
| .NET SDK | Not required |
| NuGet packages | None |
| Disk | One writable folder for `ZoneSync.exe` |
| Network | Outbound HTTPS to `ipwho.is`, with `ipapi.co` as fallback; no inbound ports |
| Rights | Administrator recommended for time zone changes; region sync works as a normal user |

The executable stores `settings.json` and `blacklist.json` in the folder it runs from, so use
a folder your account can write to (for example `C:\Tools\ZoneSync`). Do not put it in
`C:\Program Files`: the settings files cannot be written there without elevation.

## Install from a release

1. Open the [latest release](https://github.com/edmonbpb/ZoneSync/releases/latest).
2. Download `ZoneSync.exe`.
3. Move it into a writable folder, for example `C:\Tools\ZoneSync\ZoneSync.exe`.
4. Run it. Nothing else needs to be installed; the .NET Framework runtime is part of Windows.

The release asset is the whole application. `settings.json` and `blacklist.json` are created
at runtime and are not part of the repository or the download.

## SmartScreen and Windows warnings

The executable is **not code-signed**, and the project does not publish a certificate or a
checksum file. Windows SmartScreen therefore shows a warning the first time it runs:

1. A dialog appears: *Windows protected your PC*.
2. Choose **More info**.
3. Choose **Run anyway**.

Browser downloads may show a similar warning; keep the file only if you downloaded it from
the release page or built it yourself from source. Because the binary is unsigned, an
antivirus product may also flag a small, unknown, self-built tray application; that is a
reputation warning, not a detection of a specific behavior in the code.

If you prefer not to trust an unsigned binary, build it locally as described in
[Building from source](building.md) and compare the behavior with the source you read.

## Why ZoneSync needs elevation (UAC)

ZoneSync itself never asks for elevation: the built executable declares no custom manifest,
so it starts with the invoker's default execution level (as invoker). Windows shows a UAC
prompt only when you explicitly start it with **Run as administrator**. The operations it
performs have different rights requirements:

| Operation | Mechanism | Administrator required |
| --- | --- | --- |
| Change the Windows time zone | `tzutil.exe /s "<Windows zone id>"` | Yes. The time zone is a system-wide setting protected by the `SeTimeZonePrivilege` privilege |
| Resynchronize the clock | `w32tm.exe /resync /force` | Typically yes |
| Change the Windows country/region | `HKCU\Control Panel\International\Geo`, value `Name` | No. It is a per-user registry value |

So start ZoneSync with **right-click → Run as administrator** if you want the time zone to
change. Without elevation the region update still works, but `tzutil` fails, `SetZone`
returns `false`, no time zone write happens, and the dashboard keeps reporting the mismatch
with a red tray icon.

One consequence to plan for: the **Run on startup** option writes a normal `HKCU\...\Run`
entry, and Windows starts such entries **without** elevation. After a reboot in that
configuration, time zone changes will fail again until you start the app elevated manually
or launch it from a Task Scheduler task configured with *Run with highest privileges*.
ZoneSync does not create a scheduled task.

## Verify the version and the configuration

Two ways to confirm what you are running:

| Method | What it shows |
| --- | --- |
| Right-click the exe → **Properties** → **Details** | File version `3.0.0.0`, product version `3.0.0`, company `edmonbpb` |
| `ZoneSync.exe --selftest` | One JSON object with the current lookup and Windows values, then the process exits |

`--selftest` does not change any Windows setting and does not save anything. It performs a
public IP lookup, so it needs a working connection and can take a few seconds (each lookup
has a 10 second timeout).

The executable is built as a GUI (`winexe`) program, so its console output is discarded
unless standard output is redirected. Running `ZoneSync.exe --selftest` in an interactive
console therefore shows nothing; redirect it to a file:

```cmd
cd /d C:\Tools\ZoneSync
ZoneSync.exe --selftest > selftest.json
type selftest.json
```

In PowerShell the equivalent is:

```powershell
$out = "$env:TEMP\selftest.json"
Start-Process -FilePath .\ZoneSync.exe -ArgumentList '--selftest' `
  -RedirectStandardOutput $out -Wait -NoNewWindow
Get-Content $out
```

The JSON keys are:

| Key | Meaning |
| --- | --- |
| `ip` | Public IP address seen by the lookup service |
| `country`, `city`, `iana` | Country name, city, and IANA time zone reported for that IP |
| `windowsZone` | Windows time zone ID that ZoneSync would apply for the IANA zone |
| `currentZone` | Current Windows time zone ID (`TimeZoneInfo.Local.Id`) |
| `region` | Current region from `HKCU\Control Panel\International\Geo` (`Name`) |
| `vpnState` | `Disconnected`, `Connecting`, `Uncertain`, or `Connected` |
| `blacklistCount` | Number of entries in `blacklist.json` |

`vpnState` in the self-test is produced with no previous IP, so a VPN client that is merely
running without a tunnel is reported as `Connecting`.

## Start with Windows

The main window has a checkbox labelled **اجرا با ویندوز (Run on startup)**. Checking it
writes a value named `ZoneSync` under:

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Run
```

The value data is the quoted full path of the executable. Unchecking it deletes the value.
The change is applied immediately by the checkbox and is also stored as `RunOnStartup` in
`settings.json`. It takes effect at the next sign-in. If you move the executable later,
uncheck and check the box again so the stored path is refreshed.

## Upgrade

1. Exit ZoneSync completely (window **Exit**, or tray menu **Exit**).
2. Replace `ZoneSync.exe` with the new build.
3. Start it again.

`settings.json` and `blacklist.json` are left in place. New settings fields added by an
upgrade take their built-in defaults when they are absent from the file.

You cannot rebuild or replace the exe while a copy is running; the file is locked. The
single-instance mutex means a second copy started by accident exits silently (see the
[FAQ](faq.md)).

## Uninstall

1. Exit the application: tray menu **Exit**, or the **Exit** button in the window. Choosing
   **No = Exit completely** in the close prompt also works.
2. If **Run on startup** was enabled, either uncheck it first, or delete the registry value
   after step 3:

   ```cmd
   reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v ZoneSync /f
   ```

3. Delete the folder that contains `ZoneSync.exe`, `settings.json`, and `blacklist.json`.

No services, drivers, firewall rules, scheduled tasks, or files outside that folder are
created, so nothing else has to be cleaned up.

Windows keeps the last synchronized time zone and region. ZoneSync has no restore feature by
design (see [Safety rules](safety.md)); restore them manually if you want the previous
values:

```text
Settings → Time & language → Date & time → Time zone
Settings → Time & language → Language & region → Country or region
```

Or read and set the time zone from a command prompt:

```cmd
tzutil /g
tzutil /s "Iran Standard Time"
```

`tzutil /s` requires an elevated prompt.

## Next steps

- [Usage](usage.md) — dashboard, buttons, tray icon, options, local files.
- [Blacklist](blacklist.md) — entry types, warning dialog, temporary allowance.
- [Safety rules](safety.md) — exactly what the app changes and what it never touches.
- [Building from source](building.md) — compile with `csc.exe`, run the self-test and tests.
- [FAQ](faq.md) — common questions and answers.
