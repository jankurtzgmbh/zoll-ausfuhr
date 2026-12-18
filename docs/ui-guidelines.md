# UI guidelines

The user interface is German. These guidelines describe layout, behaviour and wording.

## 1. Technology

- WinForms on .NET 10, `HighDpiMode.PerMonitorV2`, layouts with `TableLayoutPanel`/`FlowLayoutPanel` and anchoring. No absolute pixel positions that break at 125–200 % scaling.
- Minimum window size 1280 × 720; usable on a 14" laptop at 150 %.
- Presentation logic in presenters/view models (MVP), testable without forms.

## 2. Look

- One fixed, neutral colour scheme for all tenants: system font Segoe UI 9 pt, light grey/white surfaces, dark grey text, one neutral blue for primary actions and focus. No tenant colours, no tenant fonts.
- Status colours with icon **and** text (never colour alone). Status words as in the previous tool: „bereit“ (no findings), „prüfen“ (warnings), „Daten fehlen“ (errors), „erzeugt“ (declaration created). The command line uses the same words.
- The only tenant-specific visual element is the **logo** (see 2.1).

### 2.1 Tenant logo

- Formats: PNG (transparent background recommended) or JPEG. Max. 1 MB, max. 2000 × 2000 px; larger or invalid files are rejected with a German message.
- The logo is always shown in a fixed **logo box** and scaled to fit while keeping its aspect ratio (*contain*, never stretched or cropped), with high-quality downscaling for the current DPI.
- Logo box in the header: 48 px high (logical pixels, scaled with DPI), max. 200 px wide; logo vertically centred, left-aligned. Wide logos are limited by the width, square and portrait logos (1:1, 2:3 …) by the height, so a portrait logo appears narrow but complete.
- Tenant selection: square tile 96 × 96 px, logo centred (*contain*).
- The tenant display name is **always shown as text** next to the logo, so the tenant is identifiable without a logo or with a hard-to-read one. Without a logo the box is not shown.
- Settings show a live preview of the logo in all boxes (header, tenant selection) on light background.
- Logos are stored with the tenant configuration (`tenants/<ID>/logo.png`) and are never embedded in generated documents.

## 3. Screens

| Screen | Purpose |
|--------|---------|
| Tenant selection | Tiles with logo and name; skipped when started with `--tenant` |
| Main window | Left: invoice list with status. Right: tabs "Kopfdaten", "Positionen", "Prüfung", "Vorschau". Header: tenant logo + name, goods location, presentation date |
| Missing data dialog | One issue at a time, pick lists, "In Einstellungen merken", next/previous |
| Export dialog | Presentation date (proposed, with hint "Vorschlag: nächster Werktag, Anmeldung bis 11:30 Uhr"), time window, packages, repacked, load carriers, summary, export button |
| Settings | Tabs: Mandant, Warenorte, Länder, Präferenz, Texte, Rechnungslayouts, Allgemein (admin only) |
| Layout editor | Page view with overlays, field list, table editor, test run (admin only) |
| Export log | Filterable list per tenant, open files |

## 4. Interaction

- Keyboard first: every action has a shortcut (`Strg+O` laden, `F5` neu prüfen, `Strg+E` exportieren, `F2` bearbeiten, `Entf` entfernen). Logical tab order. Enter confirms, Esc cancels.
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
