# Building from source

ZoneSync is compiled directly with the C# compiler that ships with the .NET Framework. There
is no project file, no SDK, and no package restore.

## Prerequisites

| Item | Requirement |
| --- | --- |
| Windows | Windows 10 or 11, 64-bit (the script uses the 64-bit framework compiler path) |
| PowerShell | Windows PowerShell 5.1 |
| Compiler | `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, installed with the .NET Framework 4.x |
| .NET SDK | Not required |
| NuGet | Not required |

## Source layout

| File | Role |
| --- | --- |
| `AssemblyInfo.cs` | Assembly title, company, copyright, and version attributes |
| `Core.cs` | `IpInfo`, `IpLocator` (ipwho.is with ipapi.co fallback), `ZoneMapper` (IANA to Windows zone mapping), `AppSettings` (JSON settings model) |
| `WindowsTime.cs` | `tzutil` and `w32tm` wrappers, plus the `IsDryRun` switch |
| `WindowsRegion.cs` | Region read and write in `HKCU\Control Panel\International\Geo` |
| `VpnDetector.cs` | VPN state detection from processes, tunnel adapters, the system proxy flag, and IP changes |
| `Blacklist.cs` | Entry model, atomic JSON store, matcher, connection key |
| `BlacklistWarningForm.cs` | Consent dialog for a blacklisted location |
| `BlacklistManageForm.cs` | Blacklist editor; returns the edited list and writes nothing itself |
| `MainForm.cs` | Tray icon, timers, sync cycle, blacklist gate, mismatch evaluation, all UI |
| `Program.cs` | Entry point, argument parsing (`--selftest`, `--dryrun`), single-instance mutex |
| `build.ps1` | Compiles the files above into `ZoneSync.exe` |
| `settings.json`, `blacklist.json` | Created at runtime next to the exe; not part of the source tree |
| `backup-v*/` | Local snapshots of earlier versions; ignored by git |

## Why `csc.exe` instead of `dotnet`

- No .NET SDK is installed on the target machine, and none is needed: the framework compiler
  is present on every Windows 10/11 installation.
- The application has no external dependencies. `dotnet build` would add a project file, an
  SDK version requirement, a restore step, and an output folder layout for no benefit.
- A single `csc` invocation produces one `ZoneSync.exe` next to the sources, which is exactly
  what the release distributes.
- The compiler pinned at `v4.0.30319` matches the runtime the app targets, so a build on one
  Windows machine behaves the same on another.

The trade-offs are real and accepted: no NuGet packages, the language level is C# 5 (no
string interpolation, no `?.`, no `nameof`), the file list is maintained by hand, and there
are no debug symbols in the release build.

## Build

From the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script throws on a compiler error (`$ErrorActionPreference = 'Stop'` plus an explicit exit
code check) and on success prints:

```text
OK: <repository root>\ZoneSync.exe
```

Close a running copy before building: the output file is locked while the app runs.

## Compiler flags

`build.ps1` invokes `csc` with:

| Flag | Purpose |
| --- | --- |
| `/nologo` | Suppress the compiler banner |
| `/target:winexe` | Build a GUI-subsystem executable: no console window appears when it starts. A side effect is that `Console.WriteLine` output from `--selftest` only appears when standard output is redirected |
| `/optimize` | Enable compiler optimizations |
| `/out:"<root>\ZoneSync.exe"` | Write the executable to the repository root |
| `/r:<assembly>` | Reference the framework assemblies listed below |

No `/platform` flag is passed, so the assembly is AnyCPU; no `/debug` flag is passed, so no
PDB is produced, and no `/define:DEBUG`, so `Debug.WriteLine` calls are compiled out.

### Referenced assemblies

| Reference | Used for |
| --- | --- |
| `System.dll` | `HttpWebRequest`, `Process`, `NetworkInterface`, `Microsoft.Win32.Registry` |
| `System.Core.dll` | `HashSet<T>` in the blacklist de-duplication |
| `System.Runtime.Serialization.dll` | `DataContract`, `DataMember`, `DataContractJsonSerializer` |
| `System.Windows.Forms.dll` | Forms, timers, tray icon, dialogs |
| `System.Drawing.dll` | Generated tray icon bitmap |
| `System.Xml.dll` | Listed by the script; the current sources do not use XML APIs |
| `System.Web.Extensions.dll` | Listed by the script; the current sources use the JSON serializer from `System.Runtime.Serialization.dll` |

## Adding a new source file

1. Create the file in the repository root with `namespace ZoneSync`, matching the style of the
   existing files (C# 5 syntax, short `//` comments, no emoji in UI strings).
2. Add its full path to the `$files` array in `build.ps1`:

   ```powershell
   $files = @("$root\AssemblyInfo.cs","$root\Core.cs", ... ,"$root\NewFile.cs")
   ```

3. Run the build. File order in the array does not matter; a missing entry produces a compile
   error for the unresolved type, which is the intended failure mode.
4. If the new code needs a framework assembly that is not in `$refs`, add a `/r:` entry.

The compiled exe is written to the repository root and is excluded from git by `.gitignore`
(`*.exe`, `*.pdb`).

## Verify a build

1. Check the version metadata:

   ```powershell
   (Get-Item .\ZoneSync.exe).VersionInfo | Format-List FileVersion,ProductVersion,CompanyName
   ```

   Expected: `3.0.0.0`, `3.0.0`, `edmonbpb`.

2. Run the self-test with redirected output, because the exe has no console:

   ```cmd
   ZoneSync.exe --selftest > selftest.json
   type selftest.json
   ```

   Expected keys: `ip`, `country`, `city`, `iana`, `windowsZone`, `currentZone`, `region`,
   `vpnState`, `blacklistCount`. The command changes nothing and exits with code 0.

3. Start the exe, confirm the tray icon appears and the window shows the dashboard, then run
   one cycle with `--dryrun` before letting it write real settings.

## Unit-testing the blacklist engine

`Blacklist.cs` and `Core.cs` have no UI dependency, so they can be compiled with a small test
`Main` into a console executable. This is the pattern used to verify matching rules without
touching Windows settings.

Create `BlacklistTests.cs` next to the sources:

```csharp
using System;
using ZoneSync;

internal static class BlacklistTests
{
    private static int _failures;

    private static void Check(string name, bool ok)
    {
        if (!ok) _failures++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
    }

    private static IpInfo Berlin()
    {
        IpInfo info = new IpInfo();
        info.Ip = "203.0.113.10";
        info.Country = "Germany";
        info.CountryCode = "DE";
        info.City = "Berlin";
        info.IanaTimeZone = "Europe/Berlin";
        return info;
    }

    private static void Main()
    {
        IpInfo info = Berlin();

        BlacklistEntry country = new BlacklistEntry();
        country.Kind = "Country";
        country.CountryCode = "de";

        BlacklistEntry city = new BlacklistEntry();
        city.Kind = "City";
        city.CountryCode = "DE";
        city.City = "berlin";

        BlacklistEntry zone = new BlacklistEntry();
        zone.Kind = "TimeZone";
        zone.Iana = "europe/berlin";

        BlacklistEntry sameOffset = new BlacklistEntry();
        sameOffset.Kind = "TimeZone";
        sameOffset.Iana = "Europe/Paris";

        Check("country match", BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { country }).IsBlocked);
        Check("city match", BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { city }).IsBlocked);
        Check("iana match", BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { zone }).IsBlocked);
        Check("same offset does not match",
            !BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { sameOffset }).IsBlocked);

        BlacklistEntry noCity = new BlacklistEntry();
        noCity.Kind = "City";
        noCity.City = "Berlin";
        Check("city without country does not match",
            !BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { noCity }).IsBlocked);

        BlacklistEntry empty = new BlacklistEntry();
        empty.Kind = "Country";
        Check("empty entry does not match",
            !BlacklistMatcher.Evaluate(info, new BlacklistEntry[] { empty }).IsBlocked);
        Check("null info is not blocked",
            !BlacklistMatcher.Evaluate(null, new BlacklistEntry[] { country }).IsBlocked);
        Check("null list is not blocked", !BlacklistMatcher.Evaluate(info, null).IsBlocked);

        BlacklistMatcher.Result both = BlacklistMatcher.Evaluate(
            info, new BlacklistEntry[] { country, zone, sameOffset });
        Check("all matching entries returned", both.Matches.Count == 2);
        Check("connection key format",
            both.ConnectionKey == "203.0.113.10|DE|Berlin|Europe/Berlin");

        Console.WriteLine(_failures == 0 ? "ALL TESTS PASSED" : _failures + " TEST(S) FAILED");
        Environment.Exit(_failures == 0 ? 0 : 1);
    }
}
```

Compile it as a console program, without `Program.cs` (which has its own entry point) and
without the WinForms files:

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /out:BlacklistTests.exe `
  /r:System.dll /r:System.Core.dll /r:System.Runtime.Serialization.dll `
  Core.cs Blacklist.cs BlacklistTests.cs
.\BlacklistTests.exe
```

Expected output on the current sources: ten `PASS` lines and `ALL TESTS PASSED`. The compiler
also emits `CS0649` warnings about the JSON contract fields in `Core.cs` never being assigned;
those fields are filled by the deserializer and the warnings are harmless.

`TestMain`-style entry points can also be combined with the app sources using
`/main:BlacklistTests`, which is useful if a test needs to be compiled together with
`Program.cs`.

## Versioning

Release metadata lives in `AssemblyInfo.cs`:

```csharp
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]
[assembly: AssemblyInformationalVersion("3.0.0")]
```

The version shown in the UI is not read from the assembly; it is written as text in
`MainForm.cs` in two places: the window title `ZoneSync v3.0.0` and the `NotifyIcon.Text`
value `ZoneSync v3.0.0` (keep that string under 63 characters). A version bump therefore
touches:

1. `AssemblyInfo.cs` — assembly, file, and informational versions.
2. `MainForm.cs` — window title and tray tooltip.
3. `CHANGELOG.md` — a new section at the top, following the existing format.
4. `README.md` — the version badge.
5. The git tag and the release name.

## Notes and limitations

- The file list in `build.ps1` is manual; a new `.cs` file that is not added there fails the
  build with missing-type errors rather than being silently ignored.
- A release build has no PDB and no `DEBUG` symbol, so `Debug.WriteLine` output (including
  the dry-run messages) does not exist in the shipped exe. To see those messages, compile a
  separate binary with `/define:DEBUG /debug` and run it under a debugger or a debug output
  viewer:

  ```powershell
  & $csc /nologo /target:exe /define:DEBUG /debug /out:ZoneSync-debug.exe `
    /r:System.dll /r:System.Core.dll /r:System.Runtime.Serialization.dll `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    AssemblyInfo.cs Core.cs WindowsTime.cs WindowsRegion.cs VpnDetector.cs `
    Blacklist.cs BlacklistWarningForm.cs BlacklistManageForm.cs MainForm.cs Program.cs
  ```

- The executable declares no custom manifest, so it runs at the invoker's default level
  (as invoker); elevation is only obtained when the user starts it as administrator.
- There is no installer, no signing step, and no automated test runner; the checks above are
  the intended verification path.

## Related pages

- [Installation](installation.md)
- [Safety rules](safety.md)
- [Back to documentation index](index.md)
