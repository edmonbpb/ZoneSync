# Contributing to ZoneSync

Thanks for considering a contribution. ZoneSync is a small WinForms tray app that is compiled directly with the C# compiler included in the .NET Framework. It has no SDK-style project, no NuGet packages, and no test framework — so the workflow below is intentionally short.

By participating, you agree to keep the project's safety rules intact. Changes that make ZoneSync connect, disconnect, block, or restart a VPN will not be accepted.

## Requirements

- Windows 10 or 11
- Windows PowerShell 5.1
- .NET Framework 4.x, which provides `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`

Visual Studio, the .NET SDK, and NuGet are **not** required.

## Build

From the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script compiles a `winexe` and writes `ZoneSync.exe` to the repository root. It references:

- `System.dll`
- `System.Core.dll`
- `System.Xml.dll`
- `System.Runtime.Serialization.dll`
- `System.Web.Extensions.dll`
- `System.Windows.Forms.dll`
- `System.Drawing.dll`

If you add a new `.cs` file, add it to the `$files` array in `build.ps1`; otherwise it will not be compiled. Build output (`*.exe`, `*.pdb`) is ignored by Git and must not be committed.

## Code rules

1. **Framework only.** Use `System.*` and `Microsoft.Win32`. Do not add NuGet packages, third-party libraries, or a `csproj`.
2. **Never crash.** Every network, registry, process, JSON, and file operation is wrapped in `try`/`catch`. A failed check skips the cycle; it does not terminate the app.
3. **Never touch the VPN.** No `Process.Kill`, adapter disable, `netsh`, firewall change, or route change. ZoneSync changes Windows time zone and region only.
4. **Respect the safety contract.** No Windows setting is written while the VPN is disconnected or uncertain. The blacklist is checked before any time zone or region write. Closing the warning means No. A temporary approval is valid only for its connection key and must be re-validated before applying anything.
5. **Keep the compiler happy.** The build uses the .NET Framework compiler, so stick to conservative C# syntax. Avoid string interpolation (`$"..."`), null-conditional operators (`?.`), `nameof`, expression-bodied members, and `using static`.
6. **No emoji in WinForms strings.** Older Windows fonts may render them as boxes. Use plain text. Persian option labels are allowed and are paired with the English name in parentheses; keep the source files UTF-8.
7. **Match the surrounding style.** Public methods and types use `PascalCase`, private fields use `_camelCase`, and WinForms controls follow the existing `_btn...`, `_chk...`, `_lbl...` naming. Keep comments short and in English.
8. **Thread the UI correctly.** Network and detection work runs off the UI thread. Update controls through the existing `InvokeUi`/`InvokeRequired` pattern.
9. **Keep file writes safe.** Blacklist saves must stay atomic, using a temporary file followed by a replace as `BlacklistStore.Save` does. Never rewrite a settings or blacklist file that the user did not change.
10. **Registry scope.** Only `HKCU\Control Panel\International\Geo` and `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` are written.

## File responsibilities

| File | Responsibility |
| --- | --- |
| `Core.cs` | `IpInfo`, `IpLocator` (ipwho.is, ipapi.co), `ZoneMapper`, `AppSettings` |
| `WindowsTime.cs` | `tzutil` / `w32tm` wrappers, `IsDryRun` |
| `WindowsRegion.cs` | Country/region registry read and write |
| `VpnDetector.cs` | VPN state detection (`Disconnected`, `Connecting`, `Uncertain`, `Connected`) |
| `Blacklist.cs` | `BlacklistEntry`, `BlacklistStore`, `BlacklistMatcher` |
| `BlacklistWarningForm.cs` | Consent dialog for a blocked location |
| `BlacklistManageForm.cs` | Blacklist editor; returns entries, never saves the file |
| `MainForm.cs` | Tray icon, timers, sync cycle, blacklist gate, main UI |
| `Program.cs` | Entry point, arguments, single-instance mutex |
| `AssemblyInfo.cs` | Assembly and version metadata |
| `build.ps1` | `csc.exe` build |

`MainForm.cs` is the largest file because it owns both the UI and the decision cycle. Keep logic changes there narrow and re-read the blacklist and mismatch sections before editing.

## Testing

There is no automated test suite. Use the built-in checks and a short manual pass.

### Self-test

```powershell
.\ZoneSync.exe --selftest
```

This prints one JSON line and exits. It includes:

`ip`, `country`, `city`, `iana`, `windowsZone`, `currentZone`, `region`, `vpnState`, `blacklistCount`.

The process makes a real geolocation request, so redact the public IP before pasting the output into an issue or pull request.

### Dry run

```powershell
.\ZoneSync.exe --dryrun
```

or:

```powershell
$env:ZONESYNC_DRYRUN = "1"
.\ZoneSync.exe
```

Dry run affects `WindowsTime.SetZone`, `WindowsTime.SyncClock`, and `WindowsRegion.Set`: each logs the intended command through `Debug.WriteLine` and reports success without changing Windows. Because the system value is unchanged, the re-evaluation after a dry-run write can still report a mismatch. Network lookups and UI behavior are otherwise unchanged.

### Manual checklist

- Build succeeds with `build.ps1`.
- `--selftest` returns valid JSON with all nine fields.
- Tray icon starts gray with the VPN off, and no settings change while it is off.
- Connecting the VPN reaches green when the checked settings match; automatic fixes wait for IP stability.
- A blocked location shows the warning, changes nothing on **No**, and applies after **Yes**.
- Closing the warning with **×** or **Escape** behaves like **No**.
- **Manage Blacklist** saves changes to `blacklist.json`; removing the current entry re-enables sync.
- **Stop** pauses all writes, **Start** resumes, and **Exit** removes the tray icon.
- Closing the window shows the minimize/exit/cancel prompt.

## Pull requests

Before opening a PR:

- [ ] The project builds with `build.ps1` and no new warnings were introduced.
- [ ] No `.exe`, `.pdb`, `settings.json`, or `blacklist.json` is committed.
- [ ] No new dependency, SDK requirement, or project file was added.
- [ ] `--selftest` still prints one valid JSON line.
- [ ] Dry run and the manual checklist above were exercised where relevant.
- [ ] The safety rules and the blacklist gate still hold.
- [ ] `README.md`, `CHANGELOG.md`, or the docs are updated for user-visible changes.
- [ ] The change is focused; unrelated formatting is not mixed in.

Describe what changed, why, and how you tested it. Screenshots are welcome for UI changes. If a change affects the blacklist, time zone, region, or VPN detection behavior, explain the expected tray state and status text.

## Commit style

Use [Conventional Commits](https://www.conventionalcommits.org/):

```text
<type>(<scope>): <subject>
```

Common types: `feat`, `fix`, `docs`, `refactor`, `chore`, `build`, `test`.

Examples:

```text
feat(blacklist): re-check the location after an approval
fix(region): keep the previous value when the registry write fails
docs(readme): document the tray icon colors
```

Use the imperative mood, keep the subject under about 72 characters, and make one logical change per commit.

## Issues

- Search existing issues before opening a new one.
- Report one problem per issue with clear steps to reproduce.
- Include the ZoneSync version (shown in the window and tray title), your Windows version, the VPN application, and the expected versus actual behavior.
- Include the `--selftest` JSON only after removing your public IP and any other personal data.
- Do **not** report security vulnerabilities in a public issue. Follow [SECURITY.md](SECURITY.md).
- Feature requests are welcome when they explain the use case and how the feature fits the safety rules.

Maintainer time is limited, so replies may take a while. A minimal, reproducible report is the fastest way to get a fix.
