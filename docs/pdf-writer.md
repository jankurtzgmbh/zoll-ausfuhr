# PDF writer

The corrected invoice is written by a small writer of our own in `src/ZollAusfuhr.Pdf/Writing` (decision: ADR 0007). It carries out a `CorrectionPlan` (`docs/correction-plan.md`): `PdfCorrectionWriter.Apply(bytes, plan, name, options)` is the public entry; it hands all removals and insertions of the plan to `PdfTextWriter.Write`, which returns the corrected file or an error. All changes of a file go into one incremental update.

## How text is removed

Per page with removals:

1. **Content** – the page's content streams are decoded and joined (`PageContent.Read`).
2. **Operations** – `ContentStreamParser` splits the stream into operators with their operands and remembers the byte range of every operation. Inline images (`BI … ID … EI`) are one operation.
3. **Glyph positions** – `TextLayout` follows the graphics and text state (`q`/`Q`, `cm`, `BT`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Ts`, `Td`, `TD`, `Tm`, `T*`, `Tj`, `TJ`, `'`, `"`) and computes for every glyph where it stands, in the coordinates of the text reader (points, baseline from the upper page edge). Fonts come from PdfPig: its letters carry the loaded fonts, and `PageFonts` matches them to the page's font resources by base font name.
4. **Matching** – `GlyphMatcher` finds the glyphs of a `TextRemoval`: inside its place (±0.5 pt) and, in content order, spelling its text (white space ignored). Place alone is not enough because printed text can overlap (sample `long-item-number.pdf`).
5. **Editing** – `ContentStreamEditor` rewrites only the operations that lose glyphs. Each removed glyph becomes a `TJ` adjustment that moves the text position by exactly its width (including character and word spacing), so all following glyphs stay where they were. `'` and `"` become `T*` (and `Tw`/`Tc`) plus `TJ`. All other bytes are copied unchanged.
6. **New text** – see below.
7. **Update** – `IncrementalUpdate` appends the new content stream and the changed page object behind the original bytes, with a cross-reference table, or a cross-reference stream if the original file uses one, pointing back with `/Prev`.
8. **Check** – the result is opened again. On every changed page all letters except the removed ones must be there, in the same order, at the same place (±0.01 pt), and behind them the new letters, each where the writer meant to put it (±0.01 pt; white space is not compared). Otherwise `Document_CorrectionCheckFailed` and no file.

## How text is written

A `TextInsertion` names the place (left edge, baseline), the text, the font size and a printed word whose font is copied (`StyleLeft`, `StyleBaseline`).

1. **Font of the page or replacement font** (`PageContent.Choose`) – the style font is the font of the nearest glyph on the line of the printed word, else of the first glyph of the page. It is used if the page already shows every character of the new text in that font: then its glyph is surely embedded, even in a subset font, and the code is taken from the printed glyph. A space the page does not show becomes a gap of the width of a space. If one character is missing, the **whole** text is written in the replacement font, never mixed within a line (decision of December 2026, see the pull request of this step).
2. **Replacement font** (`ReplacementFont`) – Noto Sans Regular, embedded in the assembly (`src/ZollAusfuhr.Pdf/Fonts`, SIL Open Font License 1.1). Per file one subset of the characters used is embedded (PdfPig's `TrueTypeSubsetter`) as a composite font: `Type0` with `Identity-H`, `CIDFontType2` with `CIDToGIDMap /Identity`, widths (`W`) and a `ToUnicode` map, so the text can be read and searched again. The code of a character is its glyph number in the subset. A character that Noto Sans does not have (e.g. Chinese) stops the correction with `Document_TextNotWritable`.
3. **Content** – the content of the page is put between `q` and `Q` (more of them if the content restores more states than it saves, or leaves some open), so the new text starts in the initial graphics state. Behind it every new text is one `BT … ET` block: black fill, no spacing, `Tm` at the place, one `TJ`. The replacement font is added to the page's font resources under a free name (`ZaNoto0`, …); the original resources are copied, not changed.

`PdfTextMeasurer` measures with the same choice of font, so the planner wraps a statement exactly as the writer sets it.

## What is refused

| Case | Result |
|------|--------|
| Text not at the place, or different text there | `Document_TextNotFound` |
| New text with a character that neither the page font shows nor Noto Sans has, or on a page that does not exist | `Document_TextNotWritable` |
| Text inside a form XObject or in a font that cannot be identified | `Document_TextNotFound` (the glyphs have no known position) |
| Rotated page, broken structure, unexpected token | `Document_NotCorrectable` (detail names the reason) |
| Password protection | `Document_Protected` |
| Streams above the limits of the reader | the reader's messages (`StreamLimitCheck`) |

A refused invoice is not corrected; the declaration is not affected.

## Measuring text

`PdfTextMeasurer` implements `ITextMeasurer` for one document: the width of a text as the writer will set it (see step 1 above), from the glyph widths of the page font or of Noto Sans. On a page that does not exist or cannot be read it measures in Noto Sans.

## Changing the writer

- Tests: `tests/ZollAusfuhr.Pdf.Tests/Writing`. `ContentStreamEditorTests` checks with a fixed-width test font that every operator keeps all other glyphs in place; add a stream there for a new operator. `PdfTextWriterRemovalTests` removes every word of every sample invoice. `PdfTextWriterInsertionTests` writes text in the page font and in Noto Sans, checks that the measurer and the written text agree, and corrects every sample invoice as the planner plans it.
- Real invoices: the local reference test `RealInvoiceRemovalTests` removes every word of every PDF in `ZOLLAUSFUHR_REFERENCE_DATA` and its subfolders (see coding guidelines 7).
- The look of new text on real invoices (font, size, place) can only be judged by eye: correct a few real invoices at the laptop and compare them with the output of 1.0.3.
- Useful tools for a manual look: `qpdf --check corrected.pdf`, `pdftoppm -png` on original and corrected file.
