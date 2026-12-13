# Safety rules

ZoneSync changes two Windows settings and nothing else. This page lists the rules the code
enforces, the exact writes it performs, the things it deliberately never touches, and the
limits you should expect.

## Non-negotiable rules

These rules are implemented in the sync cycle, the blacklist gate, and the dialogs. They are
not settings and cannot be turned off from the user interface.

| # | Rule | Where it is enforced |
| --- | --- | --- |
| 1 | **VPN off means no Windows change.** Only the `Connected` state may write anything. `Disconnected`, `Connecting`, and `Uncertain` return before the mismatch evaluation and before any write | VPN state check at the start of every cycle; the state is `Connected` only for an active tunnel adapter, or a known VPN process together with a system proxy or a changed public IP |
| 2 | **No automatic restore.** When the VPN disconnects, the last synchronized time zone and region stay exactly as they are | There is no restore code, no stored "original" value, and no checkbox for it |
| 3 | **The blacklist is checked before any change.** A matching location stops the cycle before the comparison and before `tzutil` or the registry write | Blacklist gate placed ahead of the mismatch evaluation; a block returns from the cycle |
| 4 | **Closing the warning means No.** `X` and `Escape` leave the decision at "not allowed"; nothing is applied and nothing is removed | The dialog's decision starts as "not allowed" and any close that is not an explicit **Yes, Continue** clears it |
| 5 | **A Yes is valid only for its connection.** The key is `ip|country|city|iana`; a fresh lookup is compared before applying, and a changed key discards the decision | Post-consent re-validation; rule edits clear the allowance |
| 6 | **The VPN connection is never interrupted or modified.** No process is killed, no adapter is disabled, no route, service, or VPN setting is written | The detector only reads processes, network interfaces, and a proxy flag; no write path exists for VPN state |

The blacklist itself is only a gate for Windows settings. It cannot block a VPN server, an IP
address, or a network connection, and it is not a firewall.

## What the app changes

| Setting | Mechanism | Scope | Rights |
| --- | --- | --- | --- |
| Windows time zone | `tzutil.exe /s "<Windows time zone ID>"` | Machine-wide; every account on the PC uses it | Administrator |
| System clock correction | `w32tm.exe /resync /force`, only after a successful time zone change | Machine clock, corrected from the configured time source | Usually administrator |
| Windows country/region | `HKCU\Control Panel\International\Geo`, value `Name` set to the ISO 3166-1 alpha-2 code | Current user only | None |

The time zone is applied only for a detected mismatch, only when **Auto-apply time zone** is
on, and only after the public IP has been stable. The region is applied only when
**Check region** and **Auto-fix region** are on and a region mismatch exists. Each write is
independent: one can succeed while the other fails, and a failure is simply reported by the
re-check (the tray icon stays red).

## What the app does not change

| Area | Status |
| --- | --- |
| Display language and language packs | Not touched |
| Keyboard layouts and input methods | Not touched |
| Date, time, number, and currency formats, first day of week | Not written. ZoneSync writes only `Geo\Name`; it does not write `Locale`, `LocaleName`, `sShortDate`, or similar values. Some applications read the country/region and adjust their own defaults, which is a consequence of that single value |
| Location services, GPS, sensor permission | Not touched |
| VPN client configuration, connection, routes, split tunneling, proxy settings | Not touched; the system proxy flag is read only |
| The clock's absolute value | Not set by hand; see the next section |
| Other users' region | Not touched (`HKCU` is per-user) |
| Files outside its own folder | Not created or modified |
| Services, drivers, scheduled tasks, firewall rules, startup folders | None created. The only startup mechanism is the optional `HKCU\...\Run` value named `ZoneSync` |
| Network inbound | Nothing listens; the app makes two kinds of outbound HTTPS requests only (IP lookup) |

## Why the system clock is not manipulated

ZoneSync never sets the clock to an arbitrary time. It changes the time zone, which changes
how the same UTC instant is displayed, and then asks the Windows Time service to resynchronize
with its configured source. That is a normal drift correction, not a time warp.

The reasons for keeping it this way:

- Setting the clock by hand breaks TLS certificate validation, Kerberos, file timestamps,
  scheduled tasks, and event log ordering.
- A time zone change already produces the intended wall-clock time; adjusting the clock on
  top of it would double-count the offset.
- Daylight saving transitions stay correct because Windows applies the zone's own rules.
- If `w32tm /resync /force` fails (no time service, no elevation, no network), nothing else
  happens: the time zone is changed and the clock simply keeps running with its current
  drift.

## Dry-run: test without changing Windows

`--dryrun` or `ZONESYNC_DRYRUN=1` makes the three write helpers report success without
executing anything, so:

- `tzutil`, `w32tm`, and the region registry write are skipped.
- VPN detection, the IP lookup, the blacklist gate, the dialogs, and the mismatch evaluation
  all behave normally.
- Windows keeps its current values.

This is the recommended way to try the app or a new blacklist rule. One limit: the intended
commands are written with `Debug.WriteLine`, which a release build compiles out, so there is
no log file and no console output. In dry-run you observe only that nothing changed — the
re-check still sees the old settings, so a mismatch remains visible.

## Accuracy limits of geolocation

The VPN side of the comparison is an IP geolocation result, not a measurement of the tunnel.

- Lookups use `ipwho.is`, with `ipapi.co` as fallback. Both return database records for the
  address, with a 10 second timeout.
- The city is often the datacenter or the provider's registered location, which can differ
  from the server name you picked in the VPN client.
- The IANA time zone comes from the same database and can be a country default rather than
  the actual server city.
- Split tunneling can leave some traffic outside the tunnel, so the public IP seen by the
  lookup may not be the exit you expect.
- If the IANA identifier is unknown, ZoneSync falls back to a Windows zone with the same
  current UTC offset. Two zones can share an offset today and still differ in future daylight
  saving transitions, so the fallback is a best guess, not a guarantee.
- A lookup failure is not treated as a location. The icon turns gold and the next cycle
  retries.

## What synchronization cannot guarantee

Changing the Windows time zone and country/region does not change how an online service sees
you. Services can use the exit IP, cookies and stored account region, browser locale and
`Accept-Language`, device location permission, and other signals. Matching the local time
zone to the IP removes an inconsistency; it does not make a location claim true, and it does
not replace the VPN.

Likewise, a matching pair of settings is not proof that the VPN is working as intended. Use
the VPN client and a direct IP check for that.

## Failure behavior

| Failure | Behavior |
| --- | --- |
| `tzutil` fails (usually missing elevation) | The write reports failure, no clock resync is attempted, the mismatch remains, and the icon stays red |
| Region write fails (key missing or access denied) | The mismatch remains; the time zone may still have been applied |
| IP lookup fails | Gold icon, status `VPN: connected - network error`, retry on the next cycle |
| `blacklist.json` or `settings.json` malformed | Empty list or default settings; no crash |
| Re-validation after **Yes** fails | Nothing is applied and nothing is removed |
| Any unexpected exception in a cycle | The cycle exits; the app keeps running because each step is guarded |

## Binary trust and privacy

- The released executable is unsigned. Windows SmartScreen warns on first run; the source is
  available, and [Building from source](building.md) produces the same code locally.
- ZoneSync has no telemetry, no accounts, no analytics, and no update check.
- The only network requests are the IP lookups to `ipwho.is` and, if that fails, `ipapi.co`.
  They receive your current public IP and a `ZoneSync/1.0` user agent.
- Settings and blacklist entries are stored as plain JSON next to the executable.

## Related pages

- [Installation](installation.md) — elevation and startup implications.
- [Usage](usage.md) — what each option changes.
- [Blacklist](blacklist.md) — the gate and the consent dialog.
- [Back to documentation index](index.md)
