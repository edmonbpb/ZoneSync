# Blacklist

The blacklist lets you declare locations you never want ZoneSync to switch Windows to. It is
a gate in front of the time zone and region writes: when the current VPN location matches a
stored entry, ZoneSync pauses synchronization and asks you what to do.

The blacklist gates Windows settings only. It cannot and does not block a VPN server, an IP
address, or a network connection, and it never disconnects the VPN.

## Entry types

An entry is stored as a `Kind` plus the fields for that kind. All comparisons are
case-insensitive after trimming, and an empty field on either side never matches.

| Kind | Stored fields | Matches when |
| --- | --- | --- |
| `Country` | `CountryCode` (ISO 3166-1 alpha-2) | The lookup's country code equals the entry's country code |
| `City` | `CountryCode` and `City` | Both the country code and the city name equal the lookup values |
| `TimeZone` | `Iana` | The lookup's IANA time zone identifier equals the entry's identifier |

`Country` therefore blocks every city of that country. `City` needs the country code as
well, so `Berlin` in `DE` does not match a `Berlin` in another country. `TimeZone` matches on
the identifier string only.

### Time zone entries use the IANA identifier, not the UTC offset

The matcher compares `IpInfo.IanaTimeZone` with `BlacklistEntry.Iana`. The UTC offset that
comes back with a lookup is never stored and never compared. This matters because:

- Several identifiers share one offset (`Europe/Berlin` and `Europe/Paris` are both UTC+1 in
  winter), so an offset-based rule would block locations you did not list.
- An identifier keeps its identity across daylight saving changes, while its offset changes
  twice a year.
- The identifier is what the IANA-to-Windows mapping uses, so what you block is exactly what
  ZoneSync would otherwise apply.

One consequence: aliases are different strings. `Europe/Kiev` and `Europe/Kyiv`, or `UTC` and
`Etc/UTC`, are separate entries, and an entry only matches the exact identifier the lookup
returned. If your VPN provider reports a different alias than you typed, the entry will not
match; add the alias the app actually shows in the dialog.

## Storage

Entries are stored in `blacklist.json` next to the executable, as a JSON array in field
order `Kind`, `CountryCode`, `City`, `Iana`, `AddedAt`:

```json
[{"Kind":"Country","CountryCode":"DE","City":"","Iana":"","AddedAt":"2026-12-13T05:12:44.1234567Z"},{"Kind":"TimeZone","CountryCode":"","City":"","Iana":"Europe/Berlin","AddedAt":"2026-12-13T05:12:44.1234567Z"}]
```

| Property | Behavior |
| --- | --- |
| `AddedAt` | ISO 8601 UTC timestamp set when the entry is created; informational, never used for matching |
| Duplicates | Removed on save and when adding, comparing (kind, country code, city, IANA) case-insensitively; the first occurrence wins |
| Save | Atomic: the list is written to `blacklist.json.tmp` and then replaced; on any error the temporary file is deleted and the save reports failure |
| Load errors | A missing, empty, unreadable, or malformed file produces an empty list and never throws; the file is only rewritten when you actually change something |

`blacklist.json` is not part of the repository and is not included in a release download.

## Manage Blacklist window

Open it from the **Manage Blacklist** button in the main window or from the tray menu. The
form is modal, titled `ZoneSync - Manage Blacklist`, and does not write the file itself: it
returns the edited list, and the main window saves it when the form closes. Closing the form
with its **Close** button or with **X** both keep the edits and save them.

| Control | Behavior |
| --- | --- |
| List | One line per entry, formatted as `Country: DE`, `City: Berlin, DE`, or `Time Zone: Europe/Berlin` |
| **Remove Selected** | Removes the highlighted entry from the list immediately |
| **Clear All** | Asks `Remove all blacklist entries?` with Yes/No; only Yes empties the list |
| **Add** (manual) | Adds the entry typed in the fields below, after validation |
| **Add Current VPN Location** | Adds one entry for each ticked option of the current lookup |
| **Close** | Closes the form; the main window then saves the list and clears the temporary allowance |

### Adding manually

Choose the kind in the drop-down; the text fields that do not apply to that kind are
disabled.

| Kind | Fields | Validation message |
| --- | --- | --- |
| `Country` | Country code, up to two characters, stored upper-case | `Enter a country code (e.g. DE).` |
| `City` | Country code and city name | `Enter country code and city.` |
| `TimeZone` | IANA identifier as free text | `Enter an IANA time zone (e.g. Europe/Berlin).` |

The IANA field is free text and is not validated against the time zone database, so a typo
creates an entry that can never match. There is no edit-in-place: to change an entry, remove
it and add the corrected one.

### Adding the current location

The lower part of the form shows the current lookup with three checkboxes:
`Country (DE)`, `City (Berlin)`, `Time Zone (Europe/Berlin)`. A checkbox is pre-ticked when
the value is available, and disabled when it is not (the city option also needs a country
code). **Add Current VPN Location** is disabled when the app has no lookup data yet — connect
the VPN and let one cycle complete first.

## The warning dialog

When a connected location matches an entry, synchronization stops before the mismatch
evaluation and before any write. The tray icon turns red, the status line reads
`Blacklisted location — synchronization paused`, and the consent dialog opens.

| Element | Content |
| --- | --- |
| Title | `ZoneSync - Blacklisted location` |
| Window style | Fixed 520 by 360, topmost, modal to the main window, not shown in the taskbar |
| Heading | `This VPN location is on your blacklist.` |
| Location | `Country: <name> [<ISO2>]`, `City: <city>`, `Time zone (IANA): <identifier>`; missing values show `-` |
| VPN app | `VPN app: <process name>` when a known VPN process was detected |
| Explanation | `ZoneSync will not change your Windows time zone or region for this location.` |
| One checkbox per match | `Remove this entry (<entry text>)`, for example `Remove this entry (Country: DE)`; all unchecked by default |
| Question | `Continue anyway? ZoneSync will keep syncing for this connection.` |
| Buttons | `Yes, Continue` (default, Enter) and `No, Don't Sync` (cancel, Escape) |

**X** and **Escape** behave like **No**: nothing is applied, nothing is removed, and the app
stays paused for that location.

### Decision table

| Your choice | Windows time zone and region | `blacklist.json` | Temporary allowance |
| --- | --- | --- | --- |
| **Yes, Continue**, no entry ticked | Synchronization proceeds for this connection, subject to the stability rule and the automatic-fix options | Unchanged | Set to the current connection key |
| **Yes, Continue**, one or more entries ticked | Synchronization proceeds | The ticked entries are removed and the file is saved | Set to the current connection key |
| **No, Don't Sync** | Nothing is applied in this cycle | Unchanged | Not granted |
| **X** or **Escape** | Nothing is applied in this cycle | Unchanged | Not granted |

Ticked entries only have an effect together with **Yes**. Ticking entries and then choosing
**No** removes nothing.

### Re-validation after Yes

A **Yes** is not applied blindly. Before anything is written, ZoneSync performs a fresh
location lookup and compares the new connection key with the one the dialog was shown for:

1. If the lookup fails, the cycle ends and nothing is applied.
2. If the new key differs (new exit IP, country, city, or IANA zone), the decision is
   discarded; nothing is applied and nothing is removed from the blacklist. The next cycle
   evaluates the new location from scratch.
3. If the key still matches, ticked entries are removed and saved, the allowance is stored,
   and the cycle continues to the normal comparison and apply steps for that same location.

This is what makes a **Yes** valid only for the connection it was given for.

## Temporary allowance

After a valid **Yes**, the connection key is kept in memory as the temporary allowance. The
key is `ip|countryCode|city|iana`, for example
`203.0.113.10|DE|Berlin|Europe/Berlin`, compared case-insensitively.

While the allowance matches the current location, the blacklist gate does not stop the cycle
and does not show the dialog again. Everything else still applies: the stability rule, the
automatic-fix options, and the mismatch warnings.

The allowance is not persisted; it lives only in the running process.

### What invalidates the decision

| Event | Effect |
| --- | --- |
| The VPN leaves the `Connected` state, for any reason | Allowance cleared; no Windows setting is touched |
| The location no longer matches any entry | Allowance cleared; normal synchronization continues |
| The exit IP, country, city, or IANA identifier changes | The key no longer matches, so the location is treated as new and the dialog can appear again |
| **Manage Blacklist** is closed | Allowance cleared, because the rules may have changed |
| **Auto-detect VPN** is unchecked | Allowance cleared |
| The app exits or restarts | Allowance is gone, because it was never written to disk |
| **Stop** is chosen | Monitoring pauses. The allowance itself is not cleared by the Stop action, and no cycle runs while stopped; if the VPN connection is unchanged when you press **Start**, the same location is still allowed |

Also note that the allowance is tied to the full key, including the IP address. A new exit IP
from the same country and city is a different key and asks again, even if a country-level
entry is the only rule that matched.

## Repeated warnings

Only one dialog can be open at a time. While it is open, monitoring cycles are skipped, so
you never get a stack of dialogs, and the answer applies to the cycle that opened it.

Because the gate runs on every `Connected` cycle, choosing **No** pauses synchronization for
that cycle only. If the blocked location is still in use, the next cycle (every
`VpnCheckSeconds`, 3 seconds by default) can open the dialog again. To stop that, do one of
the following:

- Choose **Yes, Continue** once for that connection; the allowance suppresses the dialog for
  the same key.
- Remove the entry: tick it in the dialog and choose Yes, or use **Manage Blacklist**.
- Choose **Stop** in the main window or tray menu; no cycles run while monitoring is paused.
- Uncheck **Auto-detect VPN**; no detection or synchronization happens at all.

The window and the tray icon remain usable while the dialog is open.

## Review Blacklist Warning

The tray menu item **Review Blacklist Warning** reopens the same dialog for the location that
is currently paused, for example after you dismissed it with **X**. It is enabled only when a
location was blocked and that location is still blocked under the current list; it re-reads
`blacklist.json` first, so an entry removed in another window is respected and the item
disables itself.

The item operates on the last known lookup. Answering **Yes** there follows the same path as
in the automatic dialog: fresh lookup, key comparison, optional entry removal, allowance, and
an immediate cycle. Answering **No** leaves everything paused.

## Edge cases

| Situation | Result |
| --- | --- |
| Entry with empty fields | Never matches |
| Country code typed in lower case | Matches; stored upper-case when added, compared ignore-case |
| City text differs (`Berlin` vs `Berlin, Germany`) | Does not match; the city is compared as a whole string |
| IANA alias differs (`Europe/Kiev` vs `Europe/Kyiv`) | Does not match |
| `blacklist.json` deleted while running | The next cycle loads an empty list and synchronization resumes |
| `blacklist.json` malformed | Treated as an empty list; the file is only rewritten when you change the list |
| `BlacklistEnabled` set to `false` in `settings.json` | The gate is skipped completely; entries are kept and shown in the editor |
| Monitoring stopped | The editor and the review item still work, but no synchronization happens |

## Related pages

- [Usage](usage.md) — dashboard, options, tray icon.
- [Safety rules](safety.md) — the rules the gate enforces.
- [FAQ](faq.md) — why a dialog reappears, how to allow a location once.
- [Back to documentation index](index.md)
