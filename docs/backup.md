# Backup and restore

The application keeps no database. Everything it must not lose is in plain files: the **configuration folder** (`--config` or `ZOLLAUSFUHR_CONFIG`), and the folders each tenant names in `tenant.json` under `storage`.

## Who backs up what

| Where the configuration folder is | Who backs it up |
|---|---|
| On a network drive (file share of the company) | The IT department, with the backup of that share. Nothing to do in the application. |
| On the computer of the user | The user. The application does not copy anything by itself; a lost disk takes the files with it. |

The same applies to the folders under `storage` of a tenant (output folder of the declarations, corrected invoices, archive copies): on a share the IT backs them up, on a local disk the user does.

## What is in it, and how much it matters

| File or folder | What it holds | If it is lost |
|---|---|---|
| `tenants/<ID>/data/export-log.jsonl` (and the rotated `export-log.<UTC time>.jsonl`, and `export-log.damaged-<UTC time>.txt`) | Which invoices were declared, when and by whom, and which exports are open | **The most important file.** The warning about a second declaration of an invoice (`EXP013`) and the stop for open exports (`EXP020`–`EXP022`) work from it. Without it an invoice that was declared can be exported again without a warning. |
| `tenants/<ID>/tenant.json`, `tenants/<ID>/layouts/*.layout.json`, `global.json` | Settings of the tenant, invoice layouts, customs offices, countries, texts | Has to be entered again. Slow, but nothing is wrongly declared. |
| `tenants/<ID>/data/settings-audit.jsonl` | Who changed which setting of the tenant, when, old and new value | Nothing stops working, but earlier changes can no longer be looked up. |
| `tenants/<ID>/data/item-customs-data.json` | Commodity codes and origins learned per item | Items are asked for again on the next invoice. |
| Corrected invoices and archive copies of the declaration files (`storage.invoices`, `storage.xmlArchive`) | The proof of what was sent | The proof is missing; `declaration compare` and `declaration replay` have nothing to compare with. |
| Output folder of the declarations (`storage.declarations`) | Declaration files that Z-ATLAS has not picked up yet | Short-lived by design: Z-ATLAS takes the files away. Not worth a backup of its own. |
| `%APPDATA%\Zoll-Ausfuhr\` | Last tenant, window position | Nothing is lost that matters. |

## What to back up, and how often

- At least the configuration folder as a whole, **daily**. It is small (kilobytes to a few megabytes), so a full copy is simple and enough.
- The corrected invoices and archive copies with the same backup as the other documents of the company.
- Keep several generations, not only the last one: a damaged file is noticed days later.
- A copy made while someone exports can contain a half-written line at the end of the export log. The application saves such a line aside (`export-log.damaged-….txt`) and goes on, so this is not a reason to stop the backup.

## Restore trial

Do this once when the backup is set up, and again once a year or after the backup system changes. It changes nothing in live operation.

1. Take the **backup copy** of the configuration folder (not the live one) and restore it to a test folder, for example `C:\Temp\zoll-restore`.
2. Start the desktop application with that folder: `ZollAusfuhr.Desktop.exe --config C:\Temp\zoll-restore`. The command line works the same: `ZollAusfuhr.Cli.exe tenants list --config C:\Temp\zoll-restore`.
3. Check that the tenant tiles show every tenant, and that each tenant opens (a tenant that does not open has a damaged or missing `tenant.json`).
4. In the main window of a tenant look at the banner under the toolbar and at „Datei“ › „Offene Exporte klären …“: the list reads the export log of the copy. Compare the newest exports with what you know.
5. Do **not** export from the test copy: its output folder may be the live one. Close the application and delete the test folder.

### After a real restore

The restored export log is as old as the backup. Declarations made since are not in it, so the application would not warn about a second declaration of those invoices. Before the first exports: look in Z-ATLAS for the declarations of the days since the backup, or find them in the archive copies (`storage.xmlArchive`, or `storage.invoices` without it), and clear nothing blindly. An export that Z-ATLAS already has must not be sent again.
