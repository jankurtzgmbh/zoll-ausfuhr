# PDF writer

The corrected invoice is written by a small writer of our own in `src/ZollAusfuhr.Pdf/Writing` (decision: ADR 0007). It carries out a `CorrectionPlan` (`docs/correction-plan.md`): `PdfCorrectionWriter.Apply(bytes, plan, name, options)` is the public entry; it hands all removals and insertions of the plan to `PdfTextWriter.Write`, which returns the corrected file or an error. All changes of a file go into one incremental update.

## How text is removed

Per page with removals:

1. **Content** – the page's content streams are decoded and joined (`PageContent.Read`).
2. **Operations** – `ContentStreamParser` splits the stream into operators with their operands and remembers the byte range of every operation. Inline images (`BI … ID … EI`) are one operation.
3. **Glyph positions** – `TextLayout` follows the graphics and text state (`q`/`Q`, `cm`, `BT`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Ts`, `Td`, `TD`, `Tm`, `T*`, `Tj`, `TJ`, `'`, `"`) and computes for every glyph where it stands, in the coordinates of the text reader (points, baseline from the upper page edge). It also notes a glyph that is read but not seen: render mode (`Tr`) 3 to 7, an `ExtGState` with fill opacity `/ca 0`, or a place wholly outside the bounding box of the clipping path (`re`, `m`, `l`, `c`, `v`, `y` with `W`/`W*`). Fonts come from PdfPig: its letters carry the loaded fonts, and `PageFonts` matches them to the page's font resources by base font name.
4. **Matching** – `GlyphMatcher` finds the glyphs of a `TextRemoval`: inside its place (±0.5 pt) and, in content order, spelling its text (white space ignored). Place alone is not enough because printed text can overlap (sample `long-item-number.pdf`).
5. **Editing** – `ContentStreamEditor` rewrites only the operations that lose glyphs. Each removed glyph becomes a `TJ` adjustment that moves the text position by exactly its width (including character and word spacing), so all following glyphs stay where they were. `'` and `"` become `T*` (and `Tw`/`Tc`) plus `TJ`. All other bytes are copied unchanged.
6. **New text** – see below.
7. **Update** – `IncrementalUpdate` appends the new content stream and the changed page object behind the original bytes, with a cross-reference table, or a cross-reference stream if the original file uses one, pointing back with `/Prev`. New objects are numbered from the larger of `/Size` and the highest object number of the file plus one, so a file with a too small `/Size` does not get two objects of the same number.
8. **Check** – the result is opened again. On every changed page all letters except the removed ones must be there, in the same order, at the same place (±0.01 pt), and behind them the new letters, each where the writer meant to put it (±0.01 pt; white space is not compared). Otherwise `Document_CorrectionCheckFailed` and no file.

## How text is written

A `TextInsertion` names the place (left edge, baseline), the text, the font size and a printed word whose font is copied (`StyleLeft`, `StyleBaseline`).

1. **Choice of the font, per line** (`PageContent.Choose`) – the whole text is always set in **one** font, never mixed within a line. The first that fits wins:
   1. *Font of the invoice.* The style font is the font of the nearest glyph on the line of the printed word, else of the first glyph of the page. It is used if the page already shows every character of the new text in that font: then its glyph is surely embedded, even in a subset font, and the code is taken from the printed glyph. A space the page does not show becomes a gap of the width of a space.
   2. *Installed font of the same name.* `IFontSource` (port in `Application/Ports`) is asked for an installed TrueType font with the name of the style font (subset tag ignored). It is used if it has **every** character of the text and may be embedded: a single TrueType file with `glyf` outlines (no `.ttc`, no CFF), whose OS/2 `fsType` has neither "restricted license embedding" (0x0002), "no subsetting" (0x0100) nor "bitmap embedding only" (0x0200); a font that PdfPig cannot subset is skipped, too. `InstalledFontSource` knows Arial, Calibri, Calibri Light, Segoe UI, Verdana and Tahoma (regular, bold, italic, bold italic where the family has them) in the font folder of Windows and in the font folder of the user (`%LocalAppData%\Microsoft\Windows\Fonts`); any other name or style finds nothing.
   3. *Noto Sans.* Otherwise the whole text is set in the replacement font.
2. **Embedded font** (`ReplacementFont`) – an installed font or Noto Sans Regular, which is embedded in the assembly (`src/ZollAusfuhr.Pdf/Fonts`, SIL Open Font License 1.1). Per file one subset of the characters used is embedded per font (PdfPig's `TrueTypeSubsetter`) as a composite font: `Type0` with `Identity-H`, `CIDFontType2` with `CIDToGIDMap /Identity`, widths (`W`) and a `ToUnicode` map, so the text can be read and searched again. The code of a character is its glyph number in the subset. A character that Noto Sans does not have (e.g. Chinese) stops the correction with `Document_TextNotWritable`.
3. **Content** – the font is named in the content exactly as the resource dictionary names it (`PdfTextWriter.Name`: white space, delimiters and bytes outside ASCII as `#xx`). The content of the page is put between `q` and `Q` (more of them if the content restores more states than it saves, or leaves some open), so the new text starts in the initial graphics state. Behind it every new text is one `BT … ET` block: black fill, no spacing, `Tm` at the place, one `TJ`. Every embedded font is added to the page's font resources under a free name (`ZaFont0`, …); the original resources are copied, not changed.

**Export log.** `PdfCorrectionWriter.Apply` reports one line for every font in which new text was set: `Arial-BoldMT (invoice)`, `Arial-BoldMT (installed)` or `NotoSans-Regular (bundled)`. The export writes them to the entry of the log (`embeddedFonts`), because the result can differ from computer to computer: the same invoice gets Noto Sans where Arial is not installed.

`PdfTextMeasurer` measures with the same choice of font, so the planner wraps a statement exactly as the writer sets it.

## How the result is verified

`PdfCorrectionWriter.Apply` hands every corrected file to `CorrectedPdfVerifier.Verify` (`src/ZollAusfuhr.Pdf/Verification`) before it returns it. The step 8 check above is done by the writer itself on the letters of the changed pages; the verifier looks at the file as a whole and shares no code with the writer. It can also be used on any pair of original and corrected file.

**Structure** (`UpdateStructureCheck`, reads the appended part by itself and does not use `IncrementalUpdate`):

1. The corrected file starts with the original bytes, unchanged, and is longer.
2. It ends with `%%EOF`; the last `startxref` names a cross-reference section inside the appended part, a table (fixed 20-byte entries) or a stream (`/W`, `/Index`).
3. The section's `/Prev` is the `startxref` of the original, `/Root` is the original catalog, `/Size` is at least the size of the original and above every object of the update.
4. Every entry lists a new object once and points exactly to its `n g obj` header. An object of the original (below its `/Size` or in its cross-reference section) may only be replaced if it is a page that the plan changes, with the generation the original gives it; **every** page the plan changes is replaced, and a page the original does not have is a finding. A cross-reference stream must say `/Type /XRef`.
5. Every reference in the new objects stays below `/Size`; in strict mode each is resolved with its own generation.
6. If the original opens in PdfPig's strict mode (no repair of wrong offsets), the corrected file must open that way too, and every object of the update and everything it refers to must read as something other than `null`. A sloppy original (some programs write them) is not asked for more than it has.

**Text** (`CorrectionOutcomeCheck` in Application, on `DocumentText` of both files):

1. Same number of pages.
2. Every new text is read at its place: a word starts at the planned left edge (±0.5 pt) on that baseline, and the words from there spell it. No part of a removed text (no word inside its place that is part of it) is read at its place any more, unless it belongs to a new text written there.
3. Every line the plan does not touch (not within 3.5 pt of a changed baseline, the reader's line tolerance plus a margin) reads as in the original, and no new line appears elsewhere.
4. On lines within 3.5 pt of a change every word reads as before, at the same place (±0.5 pt), and no other word appears; only words at a changed place or within 3 pt of it are left out, because the reader may join them to the new text.

Anything else ends in `Document_CorrectionCheckFailed` with the findings as detail (`PdfWriterFuzzTests` and `CorrectedPdfVerifierTests` show examples). The verifier never throws on a damaged file.

## What is refused

| Case | Result |
|------|--------|
| Text not at the place, or different text there | `Document_TextNotFound` |
| New text with a character that neither the page font shows nor Noto Sans has, or on a page that does not exist | `Document_TextNotWritable` |
| A page to be changed shows text that is read but not seen (see step 3), for example an OCR layer under a scanned invoice: removing it would leave the printed text standing | `Document_HiddenText` (detail names the glyph and the reason) |
| A font resource name of a page to be changed contains `#` (the token writer would not write it back unchanged) | `Document_NotCorrectable` |
| Text inside a form XObject or in a font that cannot be identified | `Document_TextNotFound` (the glyphs have no known position) |
| Rotated page, broken structure, unexpected token | `Document_NotCorrectable` (detail names the reason) |
| Password protection, also an encrypted file that opens without a password (the update would not be encrypted) | `Document_Protected` |
| Streams above the limits of the reader, a `/Filter` that is circular, nested more than 4 levels or longer than 8 filters, page contents that name streams so often that together they unpack to more than the document limit | the reader's messages (`StreamLimitCheck`) |
| The whole correction (opening, writing, both checks, reading again) takes longer than `PdfReaderOptions.CorrectionTimeout` (default 120 s) | `Document_CorrectionTimeout` |
| The last `startxref` points neither to `xref` nor to an object with `/Type /XRef` | `Document_NotCorrectable` |

A refused invoice is not corrected; the declaration is not affected.

**Same file.** The export reads the invoice for the check and opens it again for the correction. The text reader records the SHA-256 hash of the bytes (`DocumentText.Fingerprint`); if the two reads differ, the export stops with `Export_DocumentChanged`, even if the text reads the same.

**Time limit.** `PdfCorrectionEngine` measures the whole correction from opening the file. PdfPig cannot be cancelled, so each step runs on the thread pool and is abandoned when the time is up; it works on the bytes in memory and holds no file.

## Measuring text

`PdfTextMeasurer` implements `ITextMeasurer` for one document: the width of a text as the writer will set it (see step 1 above), from the glyph widths of the page font or of Noto Sans. On a page that does not exist or cannot be read it measures in Noto Sans.

## Changing the writer

- Tests: `tests/ZollAusfuhr.Pdf.Tests/Writing`. `ContentStreamEditorTests` checks with a fixed-width test font that every operator keeps all other glyphs in place; add a stream there for a new operator. `PdfTextWriterRemovalTests` removes every word of every sample invoice. `CorrectedPdfVerifierTests` corrects every sample and damages the result in single places (prefix, `startxref`, an offset, `/Prev`, `/Size`, the end marker); `PdfWriterFuzzTests` damages originals and corrections with seeded random mutations (flipped, cut, cleared, duplicated and removed bytes: 40 rounds per file in the build, set `Rounds` higher for a long run) and demands an error result or a verified file, never an exception. `PdfTextWriterInsertionTests` writes text in the page font and in Noto Sans, checks that the measurer and the written text agree, and corrects every sample invoice as the planner plans it.
- Real invoices: the local reference test `RealInvoiceRemovalTests` removes every word of every PDF in `ZOLLAUSFUHR_REFERENCE_DATA` and its subfolders (see coding guidelines 7).
- The look of new text on real invoices (font, size, place) can only be judged by eye: correct a few real invoices at the laptop and compare them with the output of 1.0.3.
- Useful tools for a manual look: `qpdf --check corrected.pdf`, `pdftoppm -png` on original and corrected file.
