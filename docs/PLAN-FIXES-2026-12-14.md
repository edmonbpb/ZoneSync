# ZoneSync — Contract: 5 fixes from scan (2026-12-14)

Read this file fully. Work ONLY on your assigned file. Do NOT run build.ps1 (controller builds).
Framework csc v4.0 (C# 5): no string interpolation, no `?.`, no out-var, no expression-bodied members.
All existing code style: try/catch everywhere, never throw from public APIs. Keep that.

## Item 1 — VpnDetector.cs: Process handle leak (L49-81)
`break` exits foreach before `finally { p.Dispose() }` runs for remaining processes.
Fix: keep searching is wasteful; instead dispose all remaining handles.
Approach: wrap the whole loop so that on early break, all undisposed processes
(index > current) are disposed in an outer finally. Simplest correct pattern:
track `int disposedUpTo` OR restructure: collect index of found match, dispose all,
then set flags. Do NOT change detection semantics or state logic below L83.
Every Process from GetProcesses() must be disposed exactly once.

## Item 2 — WindowsTime.cs: potential pipe deadlock in RunTool (L63-66)
Sequential ReadToEnd on stdout then stderr can deadlock if stderr buffer fills.
Fix: read both concurrently. C#5-compatible: start stderr read on a Thread/Task
(or BeginOutputReadLine) BEFORE blocking stdout read. Preserve return semantics
(`p.ExitCode == 0`), preserve dry-run behavior. Timeouts: none existing — do not add.

## Item 3 — Core.cs: CS0649 warnings + duplicate key
DTO fields in WhoConnection/WhoTimezone/WhoResponse/ApiResponse (L44-L85) never
assigned in code (serializer fills them) -> 22x CS0649. Fix: initialize nullable
reference fields with `= null`? CS0649 fires for fields never assigned; assigning
an initializer suppresses it. For value fields Already-initialized ones stay.
Give every string/object field an initializer (`= null` for refs is fine; prefer ""
only where code relies on non-null — check usage, most usages go through Safe()).
Also: WhoResponse.Success already `= true` — leave it.
Remove duplicate `Add(m, "Europe/Istanbul ", ...)` line 289 (Add() trims, so it
overwrites the same key). Keep line 288 only.

## Item 4 — MainForm.cs: cycle flags race (L433-479)
`_cycleRunning`/`_forceFetch` are `volatile bool` but check-then-set in
RequestCycle (L437-439) is not atomic, and RunCycle clearing _forceFetch (L478-479)
can clobber a concurrent RequestCycle(true) from the UI thread.
Fix: make transitions atomic with Interlocked:
- RequestCycle: if forceFetch, Interlocked.Exchange(ref _forceFetchInt, 1).
  Gate entry: `if (Interlocked.CompareExchange(ref _cycleRunningInt, 1, 0) != 0) return;`
  (after setting force flag). On thread-start failure, clear running flag.
- RunCycle start: `bool force = Interlocked.Exchange(ref _forceFetchInt, 0) == 1;`
  (consumes the flag exactly once — a RequestCycle(true) arriving during the cycle
  re-sets it for the NEXT cycle... but note: if a cycle is already running,
  RequestCycle returns early after setting the flag; the currently-running cycle
  already consumed it. The next RequestCycle call will start a new cycle which
  consumes it. That matches current intent.)
- On cycle thread completion (finally blocks L449,460): set running = 0 via
  Interlocked.Exchange. Keep the existing Task.Run-with-Thread-fallback structure.
Rename fields to int (`_cycleRunningInt`, `_forceFetchInt`), remove volatile bool
versions, update ALL references in MainForm.cs only (grep them). Field declarations L93-94.
Do NOT touch _stopped or _warnShowing.

## Item 5 — Diagnostic logging for critical swallowed errors
Add a tiny logger in Core.cs: `public static class DiagLog` with
`public static void Write(string where, Exception ex)` that appends one line
`yyyy-MM-dd HH:mm:ss [where] exType: message` to `zonesync.log` next to the exe
(via AppDomain.CurrentDomain.BaseDirectory), best-effort try/catch, never throws,
creates dir if needed. Cap: if file > 1 MB, truncate/rotate simply (overwrite).
Then wire it ONLY at these critical swallow sites (keep the empty catch semantics,
just add the log line before it / inside catch):
- WindowsTime.RunTool outer catch (log fileName+arguments+exception)
- Core IpLocator.LookupViaIpWho / LookupViaIpApi outer catches — log message only (no URL with IP? IP is user's own lookup target; log ex only, no URL)
- IpLocator.HttpGet: do NOT log (called inside the above).
This item is MainForm/Core/WindowsTime CROSS-CUTTING — controller wires it himself
after items 1-4. Subagents: only the DiagLog class in Core.cs is yours; do NOT
edit call sites in other files for item 5.

## Build & verify (controller only)
powershell -File build.ps1  -> 0 errors, 0 CS0649 expected after item 3.
ZoneSync.exe --selftest --dryrun -> JSON on stdout, exit 0.

## Rules for every subagent
- Edit only your assigned file(s). One numbered item (except item 5's DiagLog which is Core.cs).
- NO Gradle (n/a), NO build.ps1, NO git commit, NO device runs.
- C# 5 only. Keep try/catch-never-throw style. Small diff.
- Report: what changed (file + line refs), how leak/deadlock/race is now prevented, risks.
