# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed
- Release workflow: a new job `gate` requires successful CI, CodeQL and Real-data check runs for exactly the tagged commit before anything is built, signed or released

### Fixed
- Real-data check: the author name of the owner's GitHub squash commits no longer fails the check on `main` (`blocklist-author-email` in the allowlist, identified by the noreply address); the name stays blocked in files, commit messages and PR text
- Replay companion file: a value of the wrong JSON type (`"packages": "12"`, `null`, `true`, a list) or a property that appears twice (also inside `netMasses`) now ends the replay of that file with a clear message instead of an unexpected error or a silently overwritten value
- Intended deviations `DEV001`/`DEV002`: `DEV001` starts from the invoice documents (`N380`) and needs a non-empty, unique reference for each (an empty one no longer disappears before the check); `DEV002` no longer reads an unreadable net mass as 0 and does not confirm the gross mass then
- A damaged last line of the export log is saved aside (`export-log.damaged-<UTC time>.txt`) and cut off before the next entry is appended. Before, it stayed and the next entry made it a damaged line in the middle, which blocked every export after that (`Export_LogUnreadable`)
- `declaration compare` and `declaration replay` no longer report success for an incomplete basis: a second file with the same reference, an unreadable file, a file without partner and two empty folders now fail. `compare` ends with a summary (files found, compared, identical, only intended differences, unexplained, without partner, duplicate references, unreadable, skipped)

### Added
- `declaration export` archives a copy of each declaration file with the name of the corrected invoice file and the ending `.xml` (folder: `storage.xmlArchive` of the tenant, default the invoice folder), because the customs software deletes the import file after the import. The copy is written in the same all-or-nothing step as the invoice and the declaration file. `declaration compare` and `declaration replay` find these copies without renaming (an `.xml` with an invoice file of the same name beside it)
- Versioning: the version comes from the Git tag `v<x.y.z>` (`docs/release.md`). `ZollAusfuhr.Cli --version` prints it and the export log records it (`applicationVersion`); builds without a tag report `0.0.0-dev`. The release workflow checks the tag (format, commit on `main`), builds with that version, checks the built program reports it and creates the GitHub release with the signed archive and a SHA-256 file. A version with a suffix is a pre-release, otherwise the release is “latest”
- Real-data check in CI (`Real-data check`): every pull request is scanned for IBANs, EORI / VAT IDs, e-mail addresses and phone numbers, and for entries of a private blocklist kept as GitHub secret; hits are reported as file and line only. See `docs/real-data-check.md`
- `invoice correct <pdf> --tenant <ID>`: corrects the invoice file as the export does and writes only that file to the invoice folder, with no declaration file, no export log entry and no learning; it takes the inputs of `declaration export` (`docs/export.md`). For the parallel operation next to another program that declares the invoices
- Free-text notes of an invoice PDF are read like printed text on the line they overlap (within 15 pt), as the previous solution did for the gross mass including load carriers
- `declaration export --net-mass [invoice/]position=kg` (repeatable): the net mass of an item row whose net mass the invoice does not print (for example 0,00 kg). It is put on the row before the invoice is checked, so the row, its declaration item and the totals count it like a printed net mass. A printed net mass is never replaced: a differing entry (`INV047`) or an entry for a position that does not exist (`INV048`) stops the export.
- `declaration export --freight <amount>`: freight costs for an invoice that prints no freight row. They are put on the invoice before it is checked, so they count towards the invoice value and the declared invoice price like a printed freight row; a printed freight that differs from the entry stops the export (`INV046`). Not for several declarations at once
- The check for text that is not painted (`Document_HiddenText`) applies to the place of a removal only; white space is ignored. Real invoices clip every text box, so a trailing space or comma outside a clip blocked every correction of the page
- A layout profile can name the currency of amounts that print none (`defaultCurrency`, `LAY014`); without it such an amount is unreadable. The program no longer assumes EUR on its own
- Negative line values stop the check and the export (`INV045`, `EXP015`); a gross mass below the sum of the net masses stops the export (`EXP016`)
- Packages given by hand must match the packages the invoices print, otherwise the export stops (`EXP017`); the invoice keeps its printed number
- `--load-carriers 0` is accepted as "Colli lose" (for example parcel shipments): the gross mass of the goods counts as gross mass including load carriers
- The global setting `maxDeclarationItems` may not exceed the 999 items of the format (`GLB007`)
- Release workflow that builds the Windows binaries and signs them with Artifact Signing (Authenticode, timestamped); it runs only for version tags or by hand and waits for approval in the `signing` environment
- PDF writer, first part: printed text is removed from an invoice by taking the glyphs out of the content stream, the change is appended as an incremental update and checked by reading the file again (`Document_TextNotFound`, `Document_NotCorrectable`, `Document_CorrectionCheckFailed`); text is measured in the font of the printed word (ADR 0007, `docs/pdf-writer.md`)
- PDF writer, second part: new text is written in the font of the page if the page already shows all its characters, otherwise the whole line in Noto Sans, embedded as a subset with Identity-H and ToUnicode; removals and insertions of a whole correction plan go into one incremental update and every new glyph is checked at its place (`PdfCorrectionWriter`, `Document_TextNotWritable`). The OFL licence text of Noto Sans is shipped with the application (`licenses/NotoSans-OFL.txt`)
- PDF writer, third part: every corrected file is checked a second time by code that does not share the writer's (`CorrectedPdfVerifier`): the original bytes are kept, the appended cross-reference section is well formed and names the right objects, only the pages of the plan are replaced, the file opens in strict mode if the original does, and the text read again matches the plan and the original (`CorrectionOutcomeCheck`). Fuzz tests feed writer and verifier with damaged files
- Export complete: `declaration export` now writes the declaration file(s) and the corrected invoice PDF as one unit (all files go to temporary files first and are moved to their names only when every one is complete), and the export log names the corrected file (`invoiceFileName`). The corrected file is read again with the layout profile and its invoice values are compared with the declaration and with the original (`Export_CorrectedInvoiceDiffers`); the file is checked against the text that was validated (`Export_DocumentChanged`). A corrected invoice that exists already is kept, the new one gets `_2`, `_3`, … (`docs/export.md`)
- System font for inserted text: a new line is set per line in the font of the invoice, else in the installed font of the same name (Arial, Calibri, Calibri Light, Segoe UI, Verdana, Tahoma; only TrueType, only if it has every character and its `fsType` allows embedding a subset), else in Noto Sans. The font search sits behind the port `IFontSource`; the export log names the fonts used (`embeddedFonts`, `docs/pdf-writer.md`)
- The licence texts of PdfPig, Noto Sans and this project and `THIRD-PARTY-NOTICES.md` are part of the build output (folder `licenses`) of the CLI and the desktop program

### Fixed
- `declaration compare` compares only amounts, quantities and counts as numbers; codes such as commodity codes keep their text, so `0123` and `123` are a difference. Only further documents of type `N380` are an intended deviation (`DEV001`); any other further document is reported
- The local test that removes every word of the real invoices reports a file it cannot read as a failure instead of skipping it silently
- The release workflow reads the name of the signing account from the repository variable `SIGNING_ACCOUNT_NAME` instead of having it in the file. The variable must exist before the next release is built.
- Export order: the corrected invoice is published first and the declaration file last; if writing fails, the files already named are removed again and a file that cannot be removed is named in the error (`Export_RollbackFailed`)
- Layout profiles can name the heading of a set (`itemTable.setHeaderPattern`, group `position`): a row without a price of its own that stands for a set existing on paper only, followed by components with positions such as `7-1`. The heading and the text below it are no item and no longer join the item above; the components are the items. A heading that no component follows is reported (`EXT003`) instead of being skipped silently.
- Items of the same commodity code and origin are sorted by federal state, so that the order of the declaration items no longer depends on the order of the invoice lines (the previous solution left these ties to an unstable sort; its real files show the lower state first)
- The reference of a declaration holds one delivery note number, the first one printed, as the previous solution did (several invoices of a consolidated shipment used to give a list)
- Export log: a damaged last line or a file above the size limit no longer blocks all exports (warning `EXP018`); the next entry is written on a line of its own; a log of 16 MiB is archived (`export-log.<time>.jsonl`) and archives are read with it
- Two exports of one tenant cannot run at the same time (`Export_TenantBusy`), so one invoice cannot be exported twice at once
- Customs exchange rate: the day is the presentation date of the goods (new option `--rate-day` to name another day); the month change is shown (`EXP019`); rate, rate day and validity are written to the export log; the retrieval has a total deadline of 30 seconds including reading the answer; a currency listed twice with different rates no longer throws (it has no rate); the XML reader accepts ASCII digits only
- File names that Windows cannot create (device names, trailing dot or space, `:`) and paths that cannot be resolved are refused with a message instead of an exception
- The clock of the application is German time (Europe/Berlin) whatever zone the computer is set to
- PDF correction checks: a page that shows text that is read but not seen (render mode 3 to 7, fill opacity 0, outside the clipping path, e.g. an OCR layer under a scan) is not corrected (`Document_HiddenText`); the content names fonts exactly as the resource dictionary does; the structure check demands every page of the plan with its generation and a cross-reference stream of `/Type /XRef`; the text check demands the new text at its left edge, finds leftovers of removed text and compares the words of the lines next to a change
- PDF hardening: a circular or deeply nested `/Filter` no longer overflows the stack (`Document_StreamFilterChainInvalid`); a page that names the same content stream many times counts its unpacked size every time; the whole correction runs within a time limit (`Document_CorrectionTimeout`); an encrypted file that opens without a password is not corrected; the export compares the bytes of the invoice (SHA-256) between check and correction, not only its text; new objects of the update get numbers above every object of the file; a cross-reference stream is recognised by its `/Type /XRef`
- `INV038` (simplified declaration) compares the value in euros and counts load carriers given by hand
- `INV040` counts customs items (lines with the same commodity code, origin and federal state become one item), not invoice lines
- Printed amounts are rounded the same way in the correction plan and in the check of the corrected invoice (half away from zero)
- The export log records the preference mode that applied (EUR.1 above the value limit) and only the accepted warnings of the invoices of that declaration
- Correction plan: a total weight that the invoice prints as 0,00 is replaced together with its unit only; other text on the same line (for example a preference statement printed in a column to the right of the totals) is no longer removed and moved next to the weight
- Correction plan: in a document of several invoices the gross mass with load carriers, the packages and a missing preference statement are written once per declaration (on the last invoice), not on every invoice
- Correction plan: a load carrier blank that the reader joins to its label ("Ladungsträger:____") is filled where the underscores start, not over the label
- Invoices in a foreign currency: the statistical value is converted to whole euros with the customs exchange rate of the month of the presentation date (Gestellungsdatum; another day with `--rate-day`; fetched online at every check and export); the value limit of the preference statement and the tolerance of the value sum are compared in euros; a missing rate stops the export (`INV044`, `EXP014`)
- Specification, coding, UI and security guidelines
- Specification: automatic presentation date proposal with cut-off time and working-day calendar
- Solution structure with domain, application, adapter and composition-root projects, test projects and architecture tests
- Banned-API analyzer (current time, blocking on tasks)
- Domain value objects (HS code, country, customs office, EORI, federal state, Incoterm, invoice number, tenant ID, money, mass, quantity) and result types
- German public holidays per federal state, working-day calendar and presentation date proposal and checks (`PRES001`–`PRES003`)
- Tenant and global settings model with validation (`TEN001`–`TEN039`, `GLB001`–`GLB006`)
- Invoice model (header, addresses, line items)
- Application ports for tenant and global settings, tenant validation and presentation date use cases, German message catalogue
- JSON configuration storage with schema versions, migrations, size limit, strict parsing, file lock, atomic replace and revision check
- Sample configuration root (`samples/config`) with a fictitious tenant
- Command line: `tenants list`, `tenants validate`
- Sample invoice generator and synthetic sample invoices (`samples/invoices`) covering the known edge cases
- PDF text reader: words and lines with positions; size, page and time limits; clear errors for missing, protected and damaged files
- Layout profiles: declarative model, validation (`LAY001`–`LAY013`) including a check for slow patterns, JSON storage per tenant, sample profile for the synthetic invoices
- Invoice extraction: generic engine that reads header, addresses, items, freight, origin, preference marks and the printed preference statement from a document with a layout profile, records the source position of every value and reports findings (`EXT001`–`EXT005`)
- Command line: `invoice read <pdf> --tenant <id>` reads a document with the tenant's layout profile and prints the invoices as German text or JSON (`--json`, `--sources`)
- Golden files for all synthetic sample invoices (`tests/ZollAusfuhr.Cli.Tests/Expected`)
- Invoice validation with the rules of the previous solution and specification 6 and 8 (`INV001`–`INV040`): header, consignee and destination, items, sums and weights per declaration, preference marks; status per invoice (bereit / prüfen / Daten fehlen)
- Command line: `invoice check <pdf> --tenant <id>` reads and validates a document (text or `--json`); golden files in `tests/ZollAusfuhr.Cli.Tests/ExpectedCheck`
- Item memory per tenant (`tenants/<ID>/data/item-customs-data.json`): commodity code and origin per item number are proposed when an invoice leaves them out (`INV017`, `INV018`, `INV019` carry the proposal), and a differing printed value is reported as a hint (`INV041`, `INV042`)
- Export declaration model and builder: invoices, tenant settings and the user's export data become one neutral declaration (items grouped by commodity code, origin and federal state, previous procedure, statistical value, special unit, route, gross mass, packages), with findings `EXP001`–`EXP012`
- Command line: `invoice learn <pdf> --tenant <id>` remembers the items of a checked invoice; `items list`, `items set` and `items forget` maintain the memory by hand
- Command line: `declaration compare <old> <new>` shows every difference between two import files or two folders of them; `declaration replay <folder> --tenant <id> --output <folder>` recreates the files of the previous solution from the invoices with the same inputs and compares them. Decided differences are listed in `docs/xml-deviations.md`
- Correction plan for invoice PDFs (`CorrectionPlanner`): decides what changes on an invoice (total weights printed as 0,00, gross mass including load carriers, packages line, preference statement replaced, added or removed, wrapped and shrunk to the room of the old text) and returns the text to remove and to write with positions. It writes no file; the PDF writer follows in later steps. Findings `COR001`–`COR003`; decisions in `docs/correction-plan.md`
- `E_EXP_DAT` V30 writer (`ExpDatWriter`, `ExpDatFileName`) and a derived XSD (`ExpDatSchema`) that every written file is checked against in the tests (CI)
- A missing or zero printed total value is reported as a warning (`INV043`) instead of silently skipping the comparison with the sum of the items; the currency check runs in that case too
- `invoice check` exits with an error code when an invoice of the document was skipped because its number could not be read (`EXT002`), and no longer crashes when no invoice could be read at all
- Command line: `declaration export <pdf> --tenant <id>` checks a document and writes the `E_EXP_DAT` import file into the tenant's declarations folder (file name sanitised, temporary file first, an existing file is never replaced, no export while data is missing)
- `declaration export` takes `--exit-customs-office`, `--packages` and `--load-carriers` into account when it checks the invoices: an invoice that lacks only what the user gives by hand is no longer blocked (integration tests cover the whole export command)
- `declaration export` without `--date` proposes the next working day from the current time, the cut-off time and the holidays at the goods location instead of today; a date given is checked (`PRES001` in the past blocks, `PRES002`/`PRES003` are warnings)
- `declaration export` refuses a consolidated declaration whose invoices name a different consignee, Incoterm or place of delivery than the first invoice (`EXP012`); the check ignores blanks and case (provisional decision)
- Export log per tenant (`tenants/<ID>/data/export-log.jsonl`, JSON Lines, only appended to): every exported declaration is entered with time, user, machine, invoice and delivery note numbers, destination, value, gross mass, preference mode, file name, program version and the warnings accepted on purpose (specification 10)
- `declaration export` warns when an invoice number is in the export log already (`EXP013`, to be accepted with `--accept-warnings`); an unreadable log stops the export instead of hiding earlier exports
- `declaration export` remembers the items of the exported invoices (item memory, as `invoice learn`) and an exit customs office typed in for a destination country without one; a country with settings is never changed this way. If the log or the memory cannot be updated after the files were written, the command says so and exits with 1
- `declaration export --accept-warnings`: a declaration with warnings (status "prüfen", or a presentation date without working day or far ahead) is written only when the user accepts the warnings on purpose; information does not need to be accepted (provisional decision)
- The gross mass in the totals and the gross mass including load carriers are placed on the baseline of the printed word itself, not of the line: a line that holds words of another column (a printed statement beside the totals) put the new number 2 pt too high, so that it was not read back and the correction was refused

### Changed
- Configuration files reject duplicate keys, null list entries, missing destination preference modes and enum values that are not exact member names
- Storage messages no longer contain technical details; JSON syntax errors name the line
- Text settings with control characters are rejected (`TEN039`); command line output masks control characters
- Command line: German texts on every system, no stack traces, own exit codes for unexpected errors (70) and cancellation (130)
- Presentation dates far in the future are reported instead of failing
- Configuration: customs software numbers are stored as `companyNumber`, `partnerNumber` and `customerNumber`
- Preference statement: a destination country can define its own default text; an invoice can override it
- German texts use the customs terms Rohmasse, Eigenmasse, Colli and Rechnungslayout
- Message arguments stay typed (numbers, dates) and are formatted in German by the message catalogue
- ADR 0006: tenant settings as editable draft
- Status words as in the previous tool: bereit, prüfen, Daten fehlen, erzeugt (command line uses the same)
- Specification: non-EU origin warnings only when a preference statement applies; cut-off compared in whole minutes; configurable limit for presentation dates far ahead; tenant setting for consolidated shipments (Q3)
