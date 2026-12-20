# Intended deviations from the files of the previous solution

`declaration compare` and `declaration replay` check the import file of this application against the one that the previous solution (1.0.3) wrote for the same invoice. A difference that is listed here was decided on purpose; the tools mark it with its code. Every other difference has to be looked at and then either fixed or added here, with a reason.

The tools never hide a difference silently. Two kinds of non-differences are built into the comparison:

- Layout does not count (indentation, line breaks, order of attributes).
- An empty element equals a missing one: the previous solution writes empty optional elements, this application leaves them out. Both mean "no value" to the customs software.

| Code | Difference | Reason |
|------|-----------|--------|
| DEV001 | The invoice numbers of all invoices of a consolidated shipment are entered as document `N380` at item 1; the previous solution entered only the first. | The declaration refers to every invoice it covers. |
| DEV002 | If the invoice does not print a gross mass including load carriers, the gross mass of the goods (printed total, or the sum of the lines) plus load carriers counts, also for 0 load carriers. The previous solution declared 0 in `ja10GesamtRohmasse` and `ja12Rohmasse` of item 1 in that case. | A declaration without a mass is of no use; the goods' own mass is the best known value. |

## "Intended" is not "value checked"

A code says that the *kind* of difference was decided on purpose. It does not say that the new value is right for this invoice. The tools therefore also check, inside the new file only, that the value is plausible, and a difference that fails the check stays unexplained:

| Code | Plausibility check (new file) |
|------|-------------------------------|
| DEV001 | Every invoice document (`N380`) at item 1 has a reference that is not empty; the references differ from each other (so an empty reference cannot disappear unnoticed). |
| DEV002 | `ja10GesamtRohmasse` equals `ja12Rohmasse` of item 1 and is not below the sum of all `ja12Eigenmasse`. A net mass that cannot be read as a number counts as "not confirmed", never as 0. |

A plausible value is still not compared with the invoice. `declaration compare` and `declaration replay` print a note for every file with an intended difference, and the summary counts these files ("Werte stichprobenartig gegen die Rechnung prüfen"). Those values are checked by hand against the invoice during the parallel run.

The code is `ExpDatDeviations` (`src/ZollAusfuhr.Export.ZAtlas/ExpDat/ExpDatDeviations.cs`). A deviation is recognised by element and kind of difference, not by value alone, so it cannot explain a difference elsewhere.

## Invoices in a foreign currency

The previous solution wrote the amounts of an invoice in a foreign currency as euros without converting them. This application converts the statistical value (`ja12AhsWert`) into whole euros with the customs exchange rate of the month of the day the goods are presented, i.e. the presentation date (Gestellungsdatum), unless `--rate-day` names another day (see `docs/export.md`, "Customs exchange rate"; source: German customs, "Aktuelle Wechselkurse", fetched online at every check and export; a currency without a rate stops the export with `INV044`/`EXP014`). The value limit of the preference statement and the tolerance of the value sum are compared in euros. For such invoices `declaration compare` shows a difference in `ja12AhsWert` that is not listed above: it is the correction, not a defect. The invoice amount itself stays in the invoice currency. Replay uses the presentation date of the old file for the rate, unless the companion file names a rate day (`rateDay`), so the result does not depend on the day the replay is run.

## What a replay cannot know

`declaration replay` reads from the old file what the user typed in at the time: the day of presentation, the number of packages and the goods location (found again in the tenant settings by its address). It cannot read whether the goods were repacked, how many load carriers there were or whether freight was typed in for an invoice that prints no freight row. A difference in the gross mass can therefore come from load carriers; rerun that invoice with `declaration export --load-carriers`; a difference in the invoice price can come from freight: rerun it with `--freight`; a difference in the net mass of an item can come from a net mass typed in for a row that prints none: rerun it with `--net-mass`. To run such a case again and again without typing the options each time, document them in a companion file beside the old file (`E_EXP_DAT_….replay.json`, see `docs/replay-companion.md`); the replay then uses freight, net masses, load carriers, repacking, the number of packages and the rate day from it.

## Summary and exit code of the folder comparison

`declaration compare` ends with a summary: reference files (old), comparison files (new), compared pairs, fully identical, only intended differences, unexplained differences, without partner, duplicate references, unreadable and skipped files. The exit code is `0` only if at least one pair was compared, every file went into a pair (nothing without partner, duplicated, unreadable or skipped) and no difference is unexplained. Two empty folders are an error. Every `*.xml` of a folder counts (old files `E_EXP_DAT_*.xml` and archive copies alike); one that is no declaration counts as unreadable. `declaration replay` fails for a folder without `*.xml`.
