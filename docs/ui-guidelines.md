# UI guidelines

The user interface is German. These guidelines describe layout, behaviour and wording.

## 1. Technology

- WinForms on .NET 10, `HighDpiMode.PerMonitorV2`, layouts with `TableLayoutPanel`/`FlowLayoutPanel` and anchoring. No absolute pixel positions that break at 125–200 % scaling.
- Minimum window size 1280 × 720; usable on a 14" laptop at 150 %.
- Presentation logic in presenters/view models (MVP), testable without forms.

## 2. Look

- The look of a normal Windows program („like SAP or the other programs of the company“): menu bar, toolbar, frames with a title (group boxes), labels beside fields, tables with grid lines and the column heads of Windows, standard Windows buttons, status bar. One fixed colour scheme for all tenants: system font Segoe UI 9 pt, the grey of Windows controls for the window, white lists and fields, read-only fields slightly grey, black text, one neutral blue for marks, selection and focus. No flat „web“ look, no coloured buttons, no tenant colours, no tenant fonts.
- Status colours with icon **and** text (never colour alone). Status words as in the previous tool: „bereit“ (no findings), „prüfen“ (warnings), „Daten fehlen“ (errors), „erzeugt“ (declaration created). The command line uses the same words.
- The only tenant-specific visual element is the **logo** (see 2.1).

### 2.1 Tenant logo

- Formats: PNG (transparent background recommended) or JPEG. Max. 1 MB, max. 2000 × 2000 px; larger or invalid files are rejected with a German message.
- The logo is always shown in a fixed **logo box** and scaled to fit while keeping its aspect ratio (*contain*, never stretched or cropped), with high-quality downscaling for the current DPI.
- Logo box in the toolbar of the main window: 24 px high (logical pixels, scaled with DPI), max. 200 px wide, right beside the tenant name; in other headers 48 px high; logo vertically centred, left-aligned. Wide logos are limited by the width, square and portrait logos (1:1, 2:3 …) by the height, so a portrait logo appears narrow but complete.
- Tenant selection: square tile 96 × 96 px, logo centred (*contain*).
- The tenant display name is **always shown as text** next to the logo, so the tenant is identifiable without a logo or with a hard-to-read one. Without a logo the box is not shown.
- Settings show a live preview of the logo in all boxes (header, tenant selection) on light background.
- Logos are stored with the tenant configuration (`tenants/<ID>/logo.png`) and are never embedded in generated documents.

## 3. Screens

| Screen | Purpose |
|--------|---------|
| Tenant selection | Tiles with logo and name (arrow keys, Enter, click); the tenant used last has the focus; skipped when started with `--tenant`; a tenant that cannot be read stays visible with the reason |
| Main window | Menu („Datei“, „Ansicht“) and toolbar with the commands; the tenant (small logo, name, code) on the right of the toolbar. Below three framed columns side by side, focused on editing: left a narrow document list (symbol, status word, document; can be hidden with „Dokumentliste“), in the middle the invoice as PDF with the places of the values marked, right the data of the invoice without tabs: „Kopfdaten“ as labels with read-only fields, two per row, „Positionen“ below with their sums, „Prüfung“ at the bottom. The splitter between PDF and data can be moved. Must work at 1536 logical pixels (14" laptop at 200 %). The presentation date stands in the toolbar, once for all documents; the goods location is chosen per document in „Angaben ergänzen“ |
| Missing data dialog | One issue at a time, pick lists, "In Einstellungen merken", next/previous |
| Export dialog | Presentation date (proposed, with hint "Vorschlag: nächster Werktag, Anmeldung bis 11:30 Uhr"), time window, packages, repacked, load carriers, summary, export button |
| Open exports („Offene Exporte klären …“) | Banner under the toolbar while exports are open; list of the open exports (invoices, time and user, file name, whether the file waits in the output folder), answers „In Z-ATLAS vorhanden“ and „Nicht in Z-ATLAS“ with a confirmation; „Nicht in Z-ATLAS“ only when the file is gone |
| Settings („Einstellungen …“) | Tabs „Warenorte“ and „Länder“ (list of the entries on the left, values of the chosen entry on the right) and „Präferenz und Texte“, „Allgemein“, „Mandant“ (values in groups; „Mandant“ only shows the code and the logo in its boxes), hint and finding below each value, „Prüfung“ at the bottom (double click goes to the value). „Speichern“ only without errors, after a question that names every change. Everybody can open it in the pilot; every change is in the audit |
| Layout editor | Page view with overlays, field list, table editor, test run (admin only) |
| Export log | Filterable list per tenant, open files |

## 4. Interaction

- Keyboard first: every action has a shortcut (`Strg+O` laden, `F5` neu prüfen, `Strg+E` exportieren (bei mehreren ausgewählten Dokumenten diese nacheinander), `F2` bearbeiten, `Strg+K` Korrekturvorschau, `Entf` entfernen, `Strg+M` Mandant wechseln, `Strg+H` Verlauf, `Strg+Komma` Einstellungen (there `Strg+S` speichern), `Strg+Umschalt+E` offene Exporte klären, `Strg+Umschalt+A` alle bereiten exportieren). Logical tab order. Enter confirms, Esc cancels.
- The application never disappears while it changes windows: the next main window is shown before the selection or the old window closes (`WindowSwitcher`).
- Every resizable dialog lies inside the working area of its screen (`DialogSize.FitToScreen`). Sizes given in a constructor are logical pixels; the form scales them, so they are never converted with `LogicalToDeviceUnits` there.
- In the invoice view: `Bild auf`/`Bild ab` previous/next page, `Strg+Plus`/`Strg+Minus` (or `Strg` and the mouse wheel) larger/smaller, `Strg+0` page width, arrow keys scroll. Selecting an invoice line of a PDF with several invoices goes to its invoice number; a click on a mark selects its value.
- Drag & drop of PDFs onto the main window; "Senden an" and command line arguments open files directly.
- Long operations (loading many PDFs) run in the background with progress and cancel; the UI never freezes.
- Validation is live: editing a value re-validates the invoice immediately.
- Nothing is lost silently: unsaved changes prompt before closing, switching tenant or removing invoices.
- Destructive actions (overwrite existing export, remove invoice) need confirmation.

## 5. Wording

- Formal address, short sentences, concrete next step: "Ausgangszollstelle für NO fehlt. Bitte auswählen oder eintragen."
- Use customs terms consistently: Ausfuhrzollstelle, Ausgangszollstelle, Warenort, Gestellung, Rohmasse, Eigenmasse, Colli, Rechnungslayout, Präferenzerklärung, Bestimmungsland, Ursprungsland.
- No technical terms in messages (no "Exception", "null", "Regex"). Technical details go to the log and a "Details" expander.
- Numbers and dates in German format (`1.234,56 €`, `18.12.2026`).

## 6. Accessibility

- All controls have accessible names; icons have tooltips.
- Contrast ratio ≥ 4.5:1 for text.
- Fully operable without mouse.

## 7. Rules for every screen

These rules carry the principles of the UI skills `baseline-ui`, `fixing-accessibility` and `improve-ui` ([ibelick/ui-skills](https://github.com/ibelick/ui-skills), MIT) over to WinForms. Only the principles are taken, not the web technology.

| Rule (source) | In WinForms |
|---|---|
| One accent per view (baseline-ui) | All buttons are standard Windows buttons; the one primary action of a window („Exportieren …“, „Export freigeben“) is its default button (`AcceptButton`, blue frame of Windows). The neutral blue is otherwise only for marks, selection and focus |
| No gradients, glow or animation without a reason (baseline-ui) | Flat surfaces, no animation; progress only as a bar |
| Errors next to where they happen (baseline-ui) | Finding symbol at the field with a tooltip; the list „Prüfung“ in addition |
| Own dialog to confirm what cannot be undone (baseline-ui) | `TaskDialog` with German, named buttons („Export freigeben“, „Entfernen“); never `MessageBox` with „Yes/No“ |
| Empty state with one clear next action (baseline-ui) | Lists, history, findings without entries: one sentence and one action |
| Tabular numbers (baseline-ui `tabular-nums`) | Number columns right-aligned, German format, the same number of decimals |
| Cut dense tables (baseline-ui `truncate`) | Cut with „…“ (`AutoEllipsis`), the whole text in the tooltip |
| Loading is visible, never freeze (baseline-ui) | Loading, checking and export in the background with progress and „Abbrechen“ |
| Never block paste (baseline-ui) | No interception of Ctrl+V in input fields |
| Accessible names, keyboard, focus (fixing-accessibility) | `AccessibleName` on every control (a test checks every form), tab order tested per form, visible focus frame, shortcuts from section 4 |
| Status never by colour alone (fixing-accessibility) | Symbol and word (bereit / prüfen / Daten fehlen / erzeugt) |
| Contrast ≥ 4.5 : 1 (fixing-accessibility) | Colours only in `Palette` (`ZollAusfuhr.Desktop.Presentation/Theming`), mapped by `Theme`; a test checks every text colour on its backgrounds (`Palette.TextPairs`) |
| Fixed spacing | 8 px grid (logical pixels), margins and padding only from `Spacing` |
| Review with evidence, not taste (improve-ui) | See 7.2: at most three findings per PR, each with rule, screenshot and exactly one correction |

### 7.1 Structure

- `ZollAusfuhr.Desktop.Presentation` holds presenters and screen state, without WinForms (architecture test). It computes texts, status words, which finding belongs to which field and which button is enabled, and is tested with xUnit on every platform.
- `ZollAusfuhr.Desktop` holds forms, controls and `Theme` only; forms lay out what a presenter computes and use no domain types (architecture test). Services come through `ZollAusfuhr.Composition`, the same wiring as the command line.
- All texts are in `DesktopText.resx` (presentation project), none in form code.
- An unexpected error shows a German task dialog with „Weiterarbeiten“ / „Programm beenden“ and the technical details behind „Details anzeigen“, instead of the crash window of Windows.

### 7.2 Screenshots and UI review

`tools/DesktopScreenshots` opens every form in fixed states with synthetic values and saves a PNG each (`dotnet run --project tools/DesktopScreenshots -- <folder>`); CI uploads them as the artifact `desktop-screenshots`. A new screen or state adds a scenario in `Scenarios.cs`. States per screen: empty, normal, a lot of data (long names, many rows), errors, warnings, loading. CI runs at 100 % scaling on a 1024 × 768 screen, so Windows makes larger windows only as big as the screen; the review at full size and at 150 % is done on a laptop.

Before every desktop PR is pushed:

1. Look at the screenshots of every changed screen.
2. A finding needs three pieces of evidence: the **rule** (this document), the **screenshot** (file and place) and **exactly one correction**. Taste without a rule is not a finding.
3. At most three findings, sorted by effect; fix them, take new screenshots, check again.
4. The PR description has a section „UI review“ with the screenshots before and after.
