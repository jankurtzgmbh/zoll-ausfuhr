# Export of a document

`DeclarationExportService.ExportAsync` (`src/ZollAusfuhr.Application/Declarations`) is the one entry for an export (specification 4, step 6). It writes everything that belongs to a document as one unit: the declaration file(s), the corrected invoice and the entry in the export log. Nothing is written if one part cannot be made.

## Order

0. **Reserve the tenant** (`IExportLog.ReserveAsync`): from the check of the export log to the entry in it only one export per tenant runs, in this and in any other process (lock file `tenants/<ID>/data/export.lock`, released by the operating system if the process ends). A second export waits up to about 30 seconds and then stops with `Export_TenantBusy`. So two exports of the same invoice cannot both find the log empty.
1. **Check and prepare** (`PrepareAsync`): read and validate the invoices, put the declaration(s) together, create the XML (checked against the XSD). A missing datum, an error finding or a warning that was not accepted stops here, as before.
2. **Make the corrected invoice** (`InvoiceCorrectionService`):
   1. Open the invoice file once more (`IPdfCorrectionEngine`) and compare its bytes (SHA-256, `DocumentText.Fingerprint`) with the file that was checked. If they differ the file changed in between: `Export_DocumentChanged`.
   2. Plan the correction of every invoice (`CorrectionPlanner`), with the invoices of its declaration. What belongs to the whole declaration (gross mass with load carriers, packages, a statement that no invoice prints) is written on the last invoice of the declaration only (`CorrectionInput.WriteDeclarationTotals`); the totals of a consolidated document stand there.
   3. Findings of the plan (`COR…`) are warnings: they need `--accept-warnings` like any other warning, and the invoice is then corrected without that entry.
   4. Carry out the plan, verify the file (writer and `CorrectedPdfVerifier`, see `pdf-writer.md`).
   5. Read the corrected file again with the same layout profile and compare **invoice values** with the original (`CorrectedInvoiceComparison`): what the plan writes reads as the value that was meant (sum of the lines, the declaration's gross mass, the packages the user gave, the statement as planned), and every other value of the invoice (items, value, addresses, dates, Incoterm) reads as before. A difference is `Export_CorrectedInvoiceDiffers` and nothing is written.
3. **Enter as begun**: every declaration is entered in the export log with `status: "started"` and an identifier of the export (`operationId`), before any file is published. If this line cannot be written nothing is published (`Export_LogNotStarted`, exit code 1). From here on a crash, a power failure or a log that cannot be written leaves an **open export** (see below).
4. **Write** (`IDeclarationFileStore.SaveAllNewAsync`): all files are written to temporary files first; only when every one is complete are they moved to their names, **the corrected invoice first and the declaration file(s) last**: the XML is what the customs software picks up, so it never exists without its invoice. If anything fails, the files already named are removed again, last first. If one of them cannot be removed the error names it (`Export_RollbackFailed`) so that it is deleted by hand. Existing files are never replaced. File names that Windows cannot create (device names such as `CON`/`NUL`/`COM1`, a trailing dot or space, `:` and other forbidden characters) are refused (`Export_FileNameInvalid`); in the name of the corrected invoice a device name gets an underscore in front. After a clean removal the declarations are entered as `rolledBack` (nothing published, the invoice can be exported again without a warning). After `Export_RollbackFailed` they stay open: a file that could not be removed may be a published declaration file (exit code 4). If a file cannot be taken back because it is locked (the customs software is reading it right now), the rollback stops there: nothing written before it (invoice, archive copies) is removed either, so the file is never left without its invoice and archive copy; every file that stays is named in `Export_RollbackFailed`, the export stays open and the exit code is 4. Known limit: with several declaration files in one export (mode "one declaration per invoice") a successful rename of an earlier file does not prove that the customs software has not read it yet; the test import should note how Z-ATLAS picks files up. Each file is taken back by moving it to a temporary name first: only a move that succeeds proves the process still had it (a delete of a missing file would succeed as well). If a file is already gone when it is taken back, the customs software may have picked it up, for example the first of several declarations of one document while the second failed: the error is `Export_RollbackFileGone`, the files written before it (invoice, archive copies, earlier declaration files) are kept, every declaration of the export stays open and the exit code is 4. Clear each invoice with `declaration resolve` after looking in Z-ATLAS.
5. **Record**: every declaration is entered as `published` with the names of the corrected invoice (`invoiceFileName`) and of its archive copy (`archiveFileName`; both are final only after writing, so the line `started` has neither), then the items and exit customs offices are learned. These steps run after the files are published and the files stay. If the line `published` cannot be written the export stays open and the exit code is **4** ("published, follow-up incomplete: do not repeat"). If only the learning fails the export is complete (exit code 0, „erzeugt“) and a note says what could not be saved (`LearningErrors`).

## Release after a review (desktop)

The export dialog of the desktop application first calls `ReviewAsync`: the same steps 1 and 2, the same look at the export log, nothing written and no reservation. The review carries a **stamp** (`ExportReview.Stamp`, Prüfstand): a SHA-256 over the content of the declaration file(s), the corrected invoice, the customs exchange rates with their reference day, every warning by code, field and arguments, and the folders and the name of the invoice file (`ExportStamp`; the names of the declaration files, which carry the time, are left out). The user ticks every warning and releases; the dialog hands the stamp back (`ExportInput.ReviewStamp`, together with `AcceptWarnings`).

`ExportAsync` works the stamp out again after step 2, under the reservation of step 0, and writes nothing if it differs (`DeclarationExportOutcome.ReviewChanged`, also when an error is new since the review). So only what the user saw is written, and the warnings accepted are exactly those of the review. Typical causes: someone else exported the same invoice in between (`EXP013` is new), the presentation date followed the proposal and the cut-off time passed, the PDF, the settings, an entry or a rate changed. The dialog then shows the new review with every box cleared and the line „Die Exportdaten haben sich seit Ihrer Prüfung geändert …“. The command line exports without a review (no stamp) and decides on warnings with `--accept-warnings` in the same run.

## Open exports and exit codes

The export log holds up to two lines per declaration of an export, joined by `operationId` and the file name. The last line is the state:

| State (`status`) | Meaning | New export of the invoice |
|---|---|---|
| none (older lines) or `published` | declaration file published | warning `EXP013` (needs `--accept-warnings`) |
| `started` without a later line | **open**: began, end unknown | stopped with `EXP020`/`EXP021`/`EXP022`; `--accept-warnings` does not lift it |
| `rolledBack` | write failed, every file removed | allowed, no warning |
| `resolvedImported` | cleared by hand: Z-ATLAS has it | warning `EXP013` |
| `resolvedNotImported` | cleared by hand: Z-ATLAS does not have it | allowed, no warning |

`EXP021` says the declaration file of the open export is still in the output folder (published, not yet picked up); `EXP020` says it is gone (imported, or never published). Either way somebody looks in Z-ATLAS and clears it:

- The log line names the folders the files were written to (`declarationFolder`, `invoiceFolder` for the corrected invoice, `archiveFolder` for the archive copy; full paths; the last two are missing in older lines and then the folders configured today are used). Looking for the file (list, `resolve`, `EXP020`–`EXP022`) happens there, not in the folder the tenant has configured today. Lines from before the field existed fall back to the configured folder. The answer has three states: *there*, *not there* (the folder was reachable and has no such file) and *unknown* (folder not reachable, access denied). A folder on a local disk counts as *unknown* on every computer but the one that exported (`C:\…` there is another folder), and so does a server that no folder of the tenant settings is on: it is not contacted, because everybody who exports can write the log. *Unknown* is `EXP022` for an export and makes `--not-imported` refuse (`Export_ResolveFolderUnknown`); only a proven absence lets it pass.
- **Desktop:** „Datei“ › „Offene Exporte klären …“ (Strg+Umschalt+E) lists the open exports of the tenant (invoices, time and user, declaration file, and in words whether the file still waits in the output folder, is gone, or the folder cannot be reached) with the two answers „In Z-ATLAS vorhanden“ and „Nicht in Z-ATLAS“. The same rules as below: „Nicht in Z-ATLAS“ is only active while the file is proven gone from the output folder; each answer is confirmed first, because the entry cannot be taken back. A banner under the toolbar names the number of open exports when a tenant window opens and after every export, and the export dialog offers the window when an open export stops an export (`EXP020`–`EXP022`) or an export ended open. Clearing takes exactly the open export chosen in the list (`OpenExportService.ResolveAsync(tenant, openExport, imported)`), not every open export of one of its invoices. The command line is for scripts and the IT.
- `declaration resolve --tenant <ID>` lists the open exports (invoice, time, user, declaration file, whether it still waits in the output folder).
- `declaration resolve --tenant <ID> --invoice <no> --imported` or `--not-imported` appends a line `resolvedImported` / `resolvedNotImported` for every open export of the invoice, with who cleared it and when. It reserves the tenant like an export.
- `--not-imported` is refused (`Export_ResolveFileWaiting`, exit code 1) while a declaration file of an open export still waits in the output folder: Z-ATLAS can still pick it up, and a new export would put a second file next to it. Either wait until Z-ATLAS has it and clear with `--imported`, or move the file out of the output folder on purpose and then clear with `--not-imported`. `--imported` is allowed while the file waits.

Exit codes of `declaration export`: `0` exported and recorded; `1` nothing published (blocked, warnings not accepted, error before publishing); `4` a declaration file is or may be published but a later step failed: do not repeat, check Z-ATLAS and the open exports.

## Correcting the invoice only

`invoice correct <pdf> --tenant <ID>` (`DeclarationExportService.CorrectInvoiceAsync`) runs steps 1 and 2 and writes the corrected invoice, nothing else: no declaration file, no entry in the export log, no learning of items or exit customs offices, no reservation of the log. It exists for the parallel operation, where another program still sends the declarations and this one is tried on the same invoices. It takes the same inputs as `declaration export` (`--packages`, `--load-carriers`, `--freight`, `--net-mass`, `--preference-text`, `--accept-warnings`, `--rate-day`, …), because the correction writes what the user confirmed. Differences from the export:

- The export log is not read: an invoice that was exported before is no warning (`EXP013` does not appear).
- `--date` only fixes the customs exchange rate; it is not checked against the past or against working days.
- The file is written to the invoice folder of the tenant under the name the export would use and is never overwritten (`_2`, `_3`).
- Blocking findings and unaccepted warnings stop it like the export, and the same checks of the corrected file apply.

## Export log

`tenants/<ID>/data/export-log.jsonl`, one JSON line per declaration, only appended to. The warnings the user accepted are `acceptedWarnings` (codes) and `acceptedWarningDetails` (per warning `code`, `invoiceNumbers` and the `text` the user saw; missing in lines written before). Besides who, when and what it holds the customs exchange rate used for foreign currencies: `rateDay` and, per currency, `rates` (`currency`, `unitsPerEuro`, `validFrom`, `validTo`).

- A damaged **last** line (what a crash while writing leaves) does not stop exports: it is left out and `EXP018` (warning) names it. Before the next entry is written the damaged line is copied to `export-log.damaged-<UTC time>.txt` next to the log and cut off, so it never ends up in the middle of the log (which would block later exports); a last line that is valid but lacks its line break only gets the break. A damaged line in the middle still stops the export (`Export_LogUnreadable`): that is real damage. So does a line that is complete but not understood (a state of a newer version, `Export_LogFromNewerVersion`): it is never taken for damage and never cut off. Fields that a version does not know are ignored.
- A log that **cannot be reached** (share offline, access denied) is never taken for an empty one: exporting, reviewing and clearing stop. „Nothing exported yet“ is only concluded when the folder of the tenant is there and has no `data` folder or no log in it.
- Versions before 0.3.0 refuse unknown fields and may cut off a line of a newer version. **Update all workplaces that share a configuration folder at the same time.**
- A log that has reached 16 MiB (half of the 32 MiB limit) is moved to `export-log.<UTC time>.jsonl` and a new one is started when the next entry is written. Archive files are read with the log, so the check for invoices exported before sees all of them. A damaged last line is repaired before the move, because nothing is written to an archive any more. A file above 32 MiB (only possible by hand) stops exporting and clearing (`Export_LogTooLarge`), because every invoice in it would be unknown.

### Folder of the archive copies

The archive copies must not go into the folder Z-ATLAS reads, or it would import every declaration twice. The same path is found by the review (`EXP023`). The same folder by another path (a drive letter and the share behind it, a link) is found when the files are written: before any file gets its name, the temporary file of the copy must not be visible in the output folder (`Export_FolderShared`, nothing is published).

## Customs exchange rate

The rate of a foreign currency is the customs rate of the month of the **day the goods are presented** (the presentation date of the export), not of the day of the export (decision of the customs officer, 19 December). `--rate-day YYYY-MM-DD` (`ExportInput.RateDay`) names another day. If the month of that day differs from the month of the export, `EXP019` (information) says so. Rate and validity go into the export log. A replay takes the presentation date of the old file. The clock of the application is always German time (`BerlinTimeProvider`, Europe/Berlin), whatever zone the computer uses; the retrieval of the rates has a total deadline (30 seconds) that includes reading the answer.

## Corrected invoice file

- Folder: `storage.invoices` of the tenant; name: `storage.invoiceFileName` with `{InvoiceNo}` replaced by the number of the **first** invoice of the document (characters that are not allowed in file names become `_`), plus `.pdf`.
- If the name is taken the next free `_2`, `_3`, … is used; an archived invoice is never replaced.
- The file is written for every export. If no correction is needed it is a copy of the original.
- New text is set per line in the font of the invoice, else in the installed font of the same name, else in Noto Sans (`docs/pdf-writer.md`). The log entry lists the fonts used (`embeddedFonts`, e.g. `Arial-BoldMT (installed)`); the key is missing if no text was inserted.

## Archive copy of the declaration file

The customs software (Z-ATLAS) deletes the import file after the import, and the previous solution did not keep it. Every export therefore writes a **copy** of each declaration file next to the corrected invoice:

- Name: the name of the invoice file with the ending `.xml` (`900101-11012027_HR.pdf` → `900101-11012027_HR.xml`). If the invoice file got `_2`, `_3`, … because the name was taken, the copy gets the same number. With one declaration per invoice (several declarations from one invoice file) every copy gets `_Anmeldung01`, `_Anmeldung02`, … behind that name (`900101-11012027_HR_Anmeldung01.xml`); the number of the declaration and the `_2`, `_3` of a repeated export never meet.
- Folder: `storage.xmlArchive` of the tenant (optional); without it the folder of the corrected invoices (`storage.invoices`).
- The copy is part of the one unit of the export: it is written with the invoice and the declaration files, and if anything fails none of them remains. A copy whose name is taken (an `.xml` with the name of the new invoice file that is already there) stops the export without writing anything; it is never replaced.
- `declaration compare` and `declaration replay` find the copies without renaming: they take every `*.xml` of the folder, so a copy counts also when its invoice file lies elsewhere (a folder of its own for the copies) or is missing. An `*.xml` that is no declaration is reported as unreadable and makes the run incomplete. The replay looks for the invoice file of the same name (`<name>.pdf`, without a trailing `_AnmeldungNN`) first, in the invoice folder (`--pdf-folder` if it is another one), then for one whose name contains the reference; a copy without its invoice file is reported, not left out. The pair invoice + copy can serve as a reference case for `declaration replay` (the copy is the old file of the case; the manual inputs go into a companion file, see `replay-companion.md`). Real invoices and copies stay in `private\testdata` and never go into the repository.
- Several declarations from one invoice file (tenant rule `shipmentDeclaration: OneDeclarationPerInvoice`): every copy is one declaration, and the replay puts together only the declaration of its reference (the first invoice number). Only that invoice is checked, and the packages read from the copy and the inputs of its companion file belong to it; the other invoices of the document do not block it (`ExportInput.OnlyDeclaration`, `ManualEntries.OnlyDeclaration`).
- `invoice correct` writes no copy (it writes no declaration).

## History in the desktop application

„Datei“ › „Verlauf …“ (Strg+H) shows every declaration of the export log of the tenant (`HistoryPresenter`, `HistoryForm`; `ExportHistoryService` reads the log and looks for the files, it writes nothing). One line per declaration, newest first by the time of the export, in the state its last log line gives it (time and user are those of the export; who cleared an open export and when is a line of its own in the details, `LoggedDeclaration`):

| State in the window | Log state | Meaning |
|---|---|---|
| erzeugt | `Published` (and every line written before the state was logged) | Files are written, the declaration file was put into the import folder. Whether Z-ATLAS has imported it, the log does not know |
| Export offen | `Started` without an end | The export began and never ended. The window offers „Offene Exporte klären …“ |
| abgeschlossen | `ResolvedImported` | Somebody looked in Z-ATLAS and entered that it has the declaration |
| nicht in Z-ATLAS | `ResolvedNotImported` | Somebody entered that Z-ATLAS does not have it; the invoice can be exported again |
| zurückgenommen | `RolledBack` | Writing failed and every file was removed; nothing was handed over |

The search takes several words that all must match (invoice number, delivery note, destination country, user, file names, state); the filters are the state and the period (day of the last line, both days included). The details of the chosen declaration name the user, machine and version, value, gross mass, customs exchange rate, accepted warnings and the font of inserted text, and the files with „vorhanden“ or „nicht mehr im Ordner“. „Ordner öffnen“ selects the declaration file in its folder (the folder the log names), „Korrigierte Rechnung öffnen“ opens the corrected invoice if it is still there. The files are looked for in the folders the log line names (`declarationFolder`, `invoiceFolder`, `archiveFolder`), so a folder that the tenant changed later does not hide them. Lines written before `invoiceFolder` and `archiveFolder` were logged fall back to the folders configured today. A file name from the log is only opened if it is a plain file name. A damaged last line of the log (what a crash while writing leaves) is left out and named in the window; a log that cannot be read at all is said so instead of a list.

When the export dialog warns that an invoice was exported before (`EXP013`), „Im Verlauf zeigen“ opens the history with a search for that invoice (the one exported before, not simply the first of the shipment).

## Licences in the output

The folder `licenses` next to the programs holds the licence texts that PdfPig (Apache-2.0), Noto Sans (OFL 1.1) and this project ask to be passed on, plus `THIRD-PARTY-NOTICES.md`. `ShippedLicensesTests` checks the build output.

## Batch export in the desktop application

„Datei“ › „Alle bereiten exportieren …“ (Strg+Umschalt+A) is the desktop way to export several documents (`BatchExportPresenter`, `BatchExportForm`). „Exportieren …“ (Strg+E) with several documents selected in the list opens the same dialog for exactly those („Ausgewählte exportieren“); every rule below holds for it too. It adds no export logic of its own: every document goes through `IDocumentExporter`, that is `DeclarationExportService.ReviewAsync` and `ExportAsync`, the same calls as the single dialog „Exportieren …“, so a document gives the same files either way.

| Rule | How it works |
|---|---|
| Which documents | Status „bereit“ or „prüfen“ are reviewed and exported. „Daten fehlen“, „nicht lesbar“, „nicht geprüft“ and documents still being checked are listed with the reason and skipped. Documents already exported (`erzeugt`, `Export offen`) are not in the dialog |
| Warnings | One box „Warnungen gesehen, trotzdem exportieren“ per document covers all its warnings. A warning that an invoice was exported before (`EXP013`) needs a second box of its own. A document without its box is skipped; there is no common „Ja“ |
| Errors | An error of the review (including `EXP020`–`EXP022`, an open export) skips the document; the dialog offers „Offene Exporte klären …“ |
| Date of the presentation | The date of the toolbar is taken once and given to every document (a proposal is fixed when the dialog opens; without a chosen day and without a proposal the batch does not start), so a cut-off time in the middle of the batch cannot give documents different dates |
| Release bound to the review | Each document is exported with the stamp of its own review (`ExportReviewView.Stamp`). If it would write something else by now (changed PDF, another user exported the same invoice, a new warning) it is skipped as „geändert“ and nothing is written for it; the others go on |
| Stop | A document that ends open (`ExportResultKind.Open`, files published but the log not up to date, `EXP020`) or fails unexpectedly stops the batch at once. The documents after it are not touched and are marked „unberührt“. „Anhalten“ stops before the next document; the one being written is finished, because its files and log entry belong together |
| Several declarations | A document declared invoice by invoice has one line. A column shows one value if all declarations agree, otherwise one per declaration in the order of the invoice numbers |
| Result | Per document: erzeugt, übersprungen (reason), Export offen, unklar, unberührt; files and „Ordner öffnen“. The document list shows „erzeugt“ or „Export offen“ afterwards. After a stop, documents that would have been exported are „unberührt“; documents that were not released anyway stay „übersprungen“ |

To change what a document is reviewed or exported with, change the single export (`DeclarationExportService`); the batch picks it up. To change which documents a batch takes, or the texts, see `BatchDocument`, `BatchItem.Decision` and the `Batch_*` texts in `DesktopText.resx`.
