# Specification

Status: draft · Version 0.1

## 1. Purpose

A Windows desktop application that turns commercial invoices (PDF) into electronic export declarations for German customs software, and corrects the invoice document in the same step.

1. Extract invoice header, line items, weights, origin, preference marks and consignee from the PDF.
2. Validate completeness and plausibility; ask the user for missing data in a guided dialog.
3. Generate the import file for the customs software (first target: Z-ATLAS `E_EXP_DAT`, version V30).
4. Write corrections into the invoice PDF (gross mass incl. load carriers, package count, missing weight totals, preference statement) and archive it.

The application is **neutral**: no company, layout or customs setting is hard-coded. Everything company-specific lives in tenant configuration and layout profiles.

## 2. Principles

| # | Principle |
|---|-----------|
| P1 | Multi-tenant. Tenants are **selected explicitly** before work starts; there is no automatic tenant detection. Data of two tenants is never mixed in one session, file or log. |
| P2 | Configuration over code. Tenant data, invoice layouts, customs offices, countries, preference rules and texts are data, not code. |
| P3 | Invoice layouts are **taught in the application** (see 5.), not programmed. |
| P4 | Source and target are pluggable: `IInvoiceSource` (today: PDF; later e.g. ERP interface), `IDeclarationExporter` (today: E_EXP_DAT V30). |
| P5 | Deterministic. No machine-learning guesses for customs data; every extracted value is traceable to a position in the document. |
| P6 | User interface in German. Code, comments, documentation and commit messages in English. |
| P7 | Clean code: small, single-purpose classes, domain language in names, no logic in UI, every rule covered by tests. |

## 3. Tenant model

### 3.1 Selection

- At start the user picks a tenant (last choice remembered), or the application is started with `--tenant <ID>` (one shortcut per tenant).
- Users only see tenants they are authorised for (Windows group per tenant, configurable).
- The active tenant is always visible in the window header (logo if configured, display name, short code).
- Switching tenant clears the work list after confirmation.
- Optional safety net: a tenant may define marker texts (e.g. VAT ID). If none is found in a loaded PDF, the application warns "invoice may not belong to tenant X" (`INV049`). This is a check, not a detection. A marker text must be real text of the PDF, not part of a logo or of a letterhead that is a picture, and it must not occur on the invoices of the other tenants; if there is none, leave the marker texts empty. For invoices whose letterhead is a picture, the tenant stores the **letterheads** instead (`letterheads`, several are allowed): the settings take one from an invoice, and the picture at the top of the first page of a loaded PDF is compared with them. One matching letterhead or marker text is enough. After a new letterhead every invoice is warned about until it is taken over, too.

### 3.2 Tenant settings

| Area | Settings |
|------|----------|
| Identity | ID, display name, legal name, logo (optional), marker texts, letterheads |
| Customs software | company number, partner number, customer number (import format: `firmenNr`, `partnerNr`, `kundenNr`), EORI, branch number |
| Contact | default contact (name, phone, e-mail), overridable per user |
| Storage | output folder for declarations, folder for corrected invoices, file name pattern (`{InvoiceNo}_HR`); placeholders `%DOCUMENTS%`, `%TENANT%` |
| Goods locations | name, address, export customs office, default flag |
| Destination countries | country, exit customs office, transit countries, inland mode of transport (at the border always 3, road), preference rule, remark |
| Preference | mode and optional statement text per country (see 8.), statements DE/EN, value threshold |
| Layouts | one or more layout profiles (see 5.) |
| Rules | freight item pattern, pallet weight, package texts, special unit HS prefixes, default federal state of origin, Incoterm fallback, default consignee, declarations per consolidated shipment (Q3), tolerances (value, weight) |

### 3.3 Global settings

EU member states, country name → ISO mapping, German federal states, catalogue of customs offices (number + name), file format constants, application settings.

### 3.4 Storage

Phase 1: JSON files in a shared folder.

```
<config root>/
  global.json
  tenants/<ID>/tenant.json
  tenants/<ID>/layouts/*.layout.json
  tenants/<ID>/data/item-customs-data.json   learned HS code / origin per item
  tenants/<ID>/data/export-log.jsonl
```

- Writes use a file lock and atomic replace; each file carries a revision to detect concurrent edits.
- Per-user settings (last tenant, window state, contact overrides) under `%APPDATA%\Zoll-Ausfuhr\`.
- Every file has a schema version; migrations run on load.
- Repository interfaces from day one so SQL Server can replace JSON later.

## 4. Workflow (user view)

1. Select tenant.
2. Load one or more PDFs (drag & drop, "Send to", file dialog). One PDF may contain several invoices (consolidated shipment).
3. Left: list with status per invoice (bereit / prüfen / Daten fehlen / erzeugt, see UI guidelines). Right: header, line items, validation result.
4. Missing data is requested field by field with pick lists; new values can be stored in tenant settings.
5. Before export the user confirms: number of packages and whether goods were repacked, load carriers, presentation date (proposed automatically, see 6.1), goods location.
6. Export: declaration file to the tenant output folder, corrected invoice to the invoice folder, entry in the export log. Duplicate warning if the invoice number was already exported for this tenant.
7. Later: show responses from the customs software (error/log files, MRN).

UI: one neutral colour scheme for all tenants; the only tenant-specific element is an optional logo (see UI guidelines 2.1).

## 5. Teaching invoice layouts

### 5.1 Goal

A key user can teach a new invoice layout in the application with one or more sample PDFs, without code changes.

### 5.2 Layout editor

1. Open a sample PDF; the page is rendered with all text boxes overlaid.
2. **Document split**: mark the text that starts a new invoice (e.g. "Handelsrechnung"). Used for PDFs with several invoices.
3. **Header fields**: for each field (invoice number, delivery note number, date, currency, Incoterm, place, totals, gross mass incl. load carriers …) click the value. The editor proposes an anchor (nearest label text such as "Rechnungs-Nr.") and stores the value position relative to the anchor. Optional value format (regex, number, date).
4. **Address blocks**: draw a box for importer and delivery address.
5. **Line item table**: draw the table area, drag column separators, assign columns (item number, description, quantity, unit, price, amount, net/gross weight, HS code, origin, preference mark). The editor derives the row start rule (e.g. "item number column not empty") and continuation lines (indented text belongs to the item above).
6. **Statement area**: mark the area where the preference statement is printed and where corrections (gross mass, packages) are written.
7. **Ignore rules**: mark recurring lines to skip (page headers/footers, sub-headings).
8. **Test run**: extraction runs live; every extracted value is highlighted in the document and listed in a table. Further sample PDFs can be added; the profile is accepted only if all samples extract without errors.
9. Save as versioned layout profile (JSON) with a **fingerprint** (stable texts/positions). Within a tenant, the matching profile is chosen by fingerprint; if none matches, the user is asked.

### 5.3 Learning from corrections

When a user corrects an extracted value repeatedly at the same place, the application suggests a profile adjustment to the key user. Profiles never change silently.

### 5.4 Technology

- Text with positions: PdfPig (Apache 2.0).
- Page rendering for the editor: PDFium via PDFtoImage (MIT).
- Profiles are declarative; the extraction engine is generic and fully unit-tested.

## 6. Domain rules

- **Freight items**: items matching the tenant's freight pattern are not customs items; their value is summed as freight and counts towards the invoice value. Check: items + freight = invoice total (tolerance from tenant). An invoice that prints no freight row can be given its freight by hand (`declaration export --freight`, decision 2026-12-19): it is treated like a printed freight row; if the invoice prints freight and the entry differs, the export stops (`INV046`).
- **Sets**: a row without a price of its own that stands for a set existing on paper only (profile `itemTable.setHeaderPattern`, decision 2026-12-19) is no item, and neither is the text below it; the physical components that follow (positions such as `7-1`) are the items and carry their own description, value and masses. A heading without components is reported (`EXT003`).
- **Net mass by hand**: an item row whose net mass the invoice does not print can be given one by hand (`declaration export --net-mass [invoice/]position=kg`, decision 2026-12-19). The entry counts like a printed net mass; a printed net mass is never replaced (`INV047` if the entry differs, `INV048` if no row has that position).
- **Preference statement by hand**: the destination country's default text can be replaced per invoice (`declaration export --preference-text "<text>"` for all invoices of the document; the desktop application per invoice, decision 2026-12-20). The entry sets `Invoice.PreferenceStatementOverride`; it counts below the value limit only, above it the statement of the registered exporter applies, as before. Text that is blank, holds control characters or is longer than 400 characters is refused.
- **Several invoices per PDF**: all invoice numbers are listed as documents (N380) on item 1; the reference of the declaration holds one delivery note number, the first one printed (decision 2026-12-19, as the previous solution did).
- **Origin**: country name → ISO code (normalised: ä→ae, ö→oe, ü→ue, ß→ss; ordinal comparison). `DE/06` = Germany + federal state. When a preference statement applies to the declaration: non-EU origin → warning unless the item is marked non-preferential, and preferential mark with non-EU origin → warning. Without a preference statement neither warning is raised (behaviour of the previous solution). The preference mark column (`EU`/`NU`) is never read as origin.
- **Weights**: weight totals are only recalculated when the document shows zero. Gross mass incl. load carriers = gross weight + load carriers × configured weight, unless present in the document. 0 load carriers given by hand means "Colli lose" (for example a parcel shipment): the gross weight of the goods counts.
- **Destination**: EU member state → error (no export declaration). Unknown country → ask for exit customs office and store it.
- **Item memory**: HS code and origin are remembered per item number and tenant and proposed when missing.

### 6.1 Presentation date (Gestellungsdatum)

The presentation date is proposed automatically and can always be changed by the user.

- **Rule:** if the declaration is prepared up to and including the tenant's cut-off time (default **11:30**, compared in whole minutes: 11:30:59 counts as 11:30), the proposal is the **next working day**; after the cut-off it is the **second working day**. Days are counted in working days.
- **Working day:** Monday to Friday, excluding public holidays of the goods location's region and the tenant's closure days. The automatic proposal never falls on a non-working day; a manual entry may (warning `PRES002`).
- **Reference time:** current local time (Europe/Berlin) via `TimeProvider`. The proposal is computed when the export dialog opens and refreshed live while the dialog is open (e.g. when the cut-off passes). A date the user changed manually is never overwritten.
- **Time window:** the presentation time window (default 08:00–10:00) comes from the tenant and is written to `ja10GestAnfang`/`ja10GestEnde`.
- **Validation:** date in the past → error `PRES001`; non-working day → warning `PRES002`; more than `presentation.maxWorkingDaysAhead` (default 10) working days ahead → warning `PRES003`.
- **Holidays:** German public holidays are calculated in the domain (fixed dates + Easter-based dates, per federal state, ISO 3166-2 code such as `DE-BW`); no external service or package. Holidays that apply only in parts of a state (e.g. Assumption Day in parts of Bavaria) are not calculated; a tenant lists them as closure days. Closure days (e.g. 24.12., 31.12., company holidays) are a list per tenant.
- **Configuration (tenant):** `presentation.cutoffTime`, `presentation.workingDaysBeforeCutoff` (1), `presentation.workingDaysAfterCutoff` (2), `presentation.timeWindow`, `presentation.closureDays`, `presentation.maxWorkingDaysAhead` (10); `goodsLocation.holidayRegion`.

Reference examples (cut-off 11:30, region `DE-BW`, no closure days):

| Prepared at | Proposal | Reason |
|-------------|----------|--------|
| Mon 04.01.2027 11:00 | Tue 05.01.2027 | before cut-off, +1 working day |
| Mon 04.01.2027 12:00 | Thu 07.01.2027 | after cut-off, +2 working days; 06.01. is a holiday in DE-BW |
| Fri 08.01.2027 11:30 | Mon 11.01.2027 | cut-off inclusive; weekend skipped |
| Fri 08.01.2027 11:31 | Tue 12.01.2027 | after cut-off |
| Sat 09.01.2027 09:00 | Mon 11.01.2027 | counted from a non-working day |
| Thu 25.03.2027 10:00 | Tue 30.03.2027 | Good Friday and Easter Monday skipped |
| Thu 25.03.2027 12:00 | Wed 31.03.2027 | after cut-off, Easter skipped |

These examples are mandatory unit tests.

## 7. Export: E_EXP_DAT V30

- Data set header: `version` V30, `importTyp` JAM, `verarbeitung` I, `partnerNr`/`kundenNr` from tenant.
- One `im80ExpDatKopf` per declaration with `firmenNr`, `ja10AnmeldTin`, branch and contact from tenant.
- Export customs office from goods location, exit customs office from destination country settings.
- Customs items consolidated by HS code (8 digits) + origin + federal state, sorted by HS code.
- Gross mass, packages and N380 documents on item 1.
- Route: DE → transit countries → destination, sequence 1, 20, 30 … 99.
- Previous procedure `00` for EU origin, otherwise `40`.
- Statistical value rounded to whole euros. Special unit for configured HS prefixes.
- Presentation date and time window: `ja10GestAnfang`/`ja10GestEnde` as `yyyyMMddHHmmss` (see 6.1).
- UTF-8, file name `E_EXP_DAT_<InvoiceNo>_<yyyyMMddHHmmss>.xml`, validated against an XSD in the repository.
- **Source of the format:** there is no official interface description in the project yet. The structure is derived from working import files of the previous solution and therefore covers only the fields used today. The XSD in the repository is marked as *derived*; it is replaced or checked as soon as the official interface description of the customs software vendor is available (§16, Q6).
- The format carries tenant identifiers per declaration. Whether the customs software routes them automatically depends on its installation; therefore the output folder is configurable per tenant.

## 8. Preference statements

Preference mode per tenant and destination country:

| Mode | Meaning |
|------|---------|
| `ApprovedExporter` | statement with authorisation number |
| `RegisteredExporter` | statement with REX number |
| `WithoutAuthorisation` | statement without number, only up to the tenant's value threshold |
| `MovementCertificate` | no statement on the invoice; movement certificate EUR.1 required |
| `None` | no preference |

- Statement texts per tenant and language (DE/EN). A destination country can define its own text; it is the default statement for that country. If the mode or the language of a country is changed and its own text is not, the settings window asks before saving whether the text still fits (decision 2026-12-27).
- The user can change the statement for a single invoice; the change applies only to that invoice.
- The value threshold for `WithoutAuthorisation` is a tenant setting. It is measured on the **originating goods** of the declaration only, in euros and without freight (decision 2026-12-19). An item is originating only if the invoice marks it `EU` and its origin is not outside the EU; an item without a mark, marked `NU` or of non-EU origin does not count. The check warns about an `EU` mark on goods of non-EU origin.
- `WithoutAuthorisation` above the threshold switches, with a clear warning (`INV035`), to what is configured for the destination country (`aboveThresholdMode` of the destination, otherwise of the tenant): `RegisteredExporter` (the REX statement of the tenant in the language of the destination is printed) or `MovementCertificate` (any statement is removed from the invoice). It depends on the agreement; the United Kingdom, for example, has no EUR.1. The invoice-specific statement text replaces the default only below the threshold.
- A destination with `MovementCertificate` fixed as its mode also has a printed statement removed from the invoice (decision 2026-12-19); `None` leaves the invoice as printed and warns about a printed statement (`INV050`, decision 2026-12-27).
- Items marked non-preferential must be identifiable on the invoice ("unless otherwise indicated").

### 8.1 EUR.1 (later phase)

Fill the official EUR.1 form from invoice data (exporter, consignee, countries, description/packages, gross mass, invoice numbers), print on pre-printed forms with per-printer offsets, PDF preview, log entry.

## 9. Invoice correction

- Entries: gross mass incl. load carriers, packages (`Colli: {0} Col.` / repacked variant, texts from tenant), recalculated weight totals (only if zero), preference statement (replace or add).
- Remove original text at the affected positions by editing the content stream; write new text in the page font if the page already shows every character of the new line in that font; otherwise the whole line is written in the embedded replacement font Noto Sans (no mixing within a line).
- Library: own narrow writer on PdfPig (ADR 0007, `docs/pdf-writer.md`); original text is taken out of the content stream, changes are appended as an incremental update.
- Verification: re-read the corrected file and compare values; structural validation.

## 10. Users, rights, logging

- Windows account, roles via configurable groups: administrator (tenants, settings, layouts), clerk per tenant.
- Export log per tenant (JSON Lines): timestamp, user, machine, invoice/delivery note numbers, destination, value, gross mass, preference mode, file names, application version, overridden warnings.
- Audit of settings and layout changes (who, when, old/new).
- Application log (Serilog) under `%LOCALAPPDATA%\Zoll-Ausfuhr\logs`.

## 11. Architecture

```
src/
  ZollAusfuhr.Domain/        entities, value objects, domain rules, validation
  ZollAusfuhr.Application/   use cases (load, validate, export, correct), ports
  ZollAusfuhr.Pdf/           text extraction, layout engine, rendering, correction
  ZollAusfuhr.Export.ZAtlas/ E_EXP_DAT writer + XSD
  ZollAusfuhr.Storage.Json/  repositories on JSON files
  ZollAusfuhr.Composition/   wiring of ports to adapters, shared by Cli and Desktop
  ZollAusfuhr.Desktop.Presentation/  presenters and screen state of the UI, no WinForms
  ZollAusfuhr.Desktop/       WinForms UI (German), layout editor
  ZollAusfuhr.Cli/           command line for automation and tests
tests/
  *.Tests                    xUnit; golden-file tests on synthetic invoices
tools/
  SampleInvoiceGenerator/    creates synthetic test invoices (fictitious data)
  DesktopScreenshots/        PNGs of every form in fixed states for the UI review
```

Binding rules: [coding guidelines](coding-guidelines.md), [UI guidelines](ui-guidelines.md), [security](security.md), [ADRs](adr/).

## 12. Non-functional requirements

| Area | Requirement |
|------|-------------|
| Performance | Load and validate 20 typical invoices (≤ 5 pages each) in ≤ 10 s on an office laptop; UI stays responsive |
| Reliability | No partial output: XML and corrected PDF are written to temp files and moved only when both succeeded |
| Traceability | Every exported value can be traced to a document position or a manual entry (who, when) |
| Robustness | Corrupted or unexpected PDFs never crash the application; they end in a clear error status |
| Offline | Works without internet access; only updates need a connection |
| Privacy | No telemetry; personal data only in the user's documents and the tenant's export log |
| Compatibility | Windows 10 22H2 and Windows 11, x64; no admin rights for installation |

## 13. Operations

- Authenticode signing, timestamped.
- Per-user installation without admin rights or deployment via Intune; Start menu shortcuts per tenant; "Send to" entry.
- Auto-update via Velopack.
- Import tool for configuration from the previous in-house solution (JSON/CSV).
- User guide (German) and admin guide.

## 14. Test data

The public repository contains **only synthetic invoices** produced by `tools/SampleInvoiceGenerator` with fictitious companies, items and numbers. They reproduce the known edge cases:

- several invoices in one PDF with a preference mark column (`EU`/`NU`)
- freight items
- weight totals of zero
- long item numbers overlapping description text
- subset fonts without certain glyphs
- non-EU origin, unknown destination country, EU destination

Real invoices are used only locally and never committed.

## 15. Phases

| Phase | Scope | Acceptance |
|-------|-------|------------|
| 1 Foundation | solution structure, domain model, tenant model, JSON storage, CLI skeleton, CI build | build + tests green |
| 2 Extraction | layout engine with declarative profiles, first profile as JSON, synthetic samples, item memory | golden files for all synthetic samples |
| 3 Export & correction | E_EXP_DAT writer + XSD, PDF correction prototype → production | output equals reference results of the previous solution on local real samples |
| 4 Desktop | main window, guided dialogs, settings, tenant selection, logging | usability walk-through with key users |
| 5 Layout editor | teach mode, test run, fingerprint selection | new layout taught without code change |
| 6 Rollout | signing, installer, auto-update, migration, docs; second tenant | pilot with both tenants |
| 7 Extensions | EUR.1, customs software responses, ERP source, SQL storage | per feature |

### 15.1 Definition of done (every phase)

- All acceptance criteria of the phase met and demonstrated (CLI output, screenshots for UI phases).
- `dotnet build`, `dotnet format --verify-no-changes`, `dotnet test` green; coverage targets met.
- New rules documented (validation codes, ADRs, changelog).
- Code review against the coding guidelines and security review against the threat model done; findings fixed or recorded as issues.
- No open questions hidden in code: assumptions are configurable and listed in section 16.

## 16. Open business questions

These are answered outside the code. The implementation must not hard-code an assumption; every point below is a configuration value or a pluggable rule.

| # | Question | Handling until answered |
|---|----------|-------------------------|
| Q1 | Does the customs software route imports by `firmenNr`, or always into the opened company? | Output folder per tenant |
| Q2 | Value threshold and exact wording for preference statements without authorisation per agreement | Decided: threshold per tenant; text default per destination country, changeable per invoice |
| Q3 | Consolidated shipments: one declaration with several invoices, or one per invoice? | Tenant setting `rules.shipmentDeclaration`, default: one declaration |
| Q4 | Field layout and printing of EUR.1 | Phase 7 |
| Q5 | Shared configuration location (file share vs. database) | Repository interface, JSON first |
| Q6 | Official `E_EXP_DAT` interface description / XSD from the customs software vendor | Derived XSD from working import files |
