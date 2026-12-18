# PDF writer

The corrected invoice is written by a small writer of our own in `src/ZollAusfuhr.Pdf/Writing` (decision: ADR 0007). It carries out a `CorrectionPlan` (`docs/correction-plan.md`). This step removes text; writing new text and the replacement font follow.

## How text is removed

`PdfTextRemover.Remove(bytes, removals, name, options)` returns the corrected file or an error. Per page with removals:

1. **Content** – the page's content streams are decoded and joined (`PdfTextRemover.Content`).
2. **Operations** – `ContentStreamParser` splits the stream into operators with their operands and remembers the byte range of every operation. Inline images (`BI … ID … EI`) are one operation.
3. **Glyph positions** – `TextLayout` follows the graphics and text state (`q`/`Q`, `cm`, `BT`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Ts`, `Td`, `TD`, `Tm`, `T*`, `Tj`, `TJ`, `'`, `"`) and computes for every glyph where it stands, in the coordinates of the text reader (points, baseline from the upper page edge). Fonts come from PdfPig: its letters carry the loaded fonts, and `PageFonts` matches them to the page's font resources by base font name.
4. **Matching** – `GlyphMatcher` finds the glyphs of a `TextRemoval`: inside its place (±0.5 pt) and, in content order, spelling its text (white space ignored). Place alone is not enough because printed text can overlap (sample `long-item-number.pdf`).
5. **Editing** – `ContentStreamEditor` rewrites only the operations that lose glyphs. Each removed glyph becomes a `TJ` adjustment that moves the text position by exactly its width (including character and word spacing), so all following glyphs stay where they were. `'` and `"` become `T*` (and `Tw`/`Tc`) plus `TJ`. All other bytes are copied unchanged.
6. **Update** – `IncrementalUpdate` appends the new content stream and the changed page object behind the original bytes, with a cross-reference table, or a cross-reference stream if the original file uses one, pointing back with `/Prev`.
7. **Check** – the result is opened again. On every changed page all letters except the removed ones must be there, in the same order, at the same place (±0.01 pt). Otherwise `Document_CorrectionCheckFailed` and no file.

## What is refused

| Case | Result |
|------|--------|
| Text not at the place, or different text there | `Document_TextNotFound` |
| Text inside a form XObject or in a font that cannot be identified | `Document_TextNotFound` (the glyphs have no known position) |
| Rotated page, broken structure, unexpected token | `Document_NotCorrectable` (detail names the reason) |
| Password protection | `Document_Protected` |
| Streams above the limits of the reader | the reader's messages (`StreamLimitCheck`) |

A refused invoice is not corrected; the declaration is not affected.

## Measuring text

`PdfTextMeasurer` implements `ITextMeasurer` for one document: the width of a text in the font of the printed word at a place, from the glyph widths of that font. Characters the font does not contain (subset fonts) are measured with the average width of its letters and digits until the replacement font takes their place.

## Changing the writer

- Tests: `tests/ZollAusfuhr.Pdf.Tests/Writing`. `ContentStreamEditorTests` checks with a fixed-width test font that every operator keeps all other glyphs in place; add a stream there for a new operator. `PdfTextRemoverTests` removes every word of every sample invoice.
- Real invoices: the local reference test `RealInvoiceRemovalTests` removes every word of every PDF in `ZOLLAUSFUHR_REFERENCE_DATA` and its subfolders (see coding guidelines 7).
- Useful tools for a manual look: `qpdf --check corrected.pdf`, `pdftoppm -png` on original and corrected file.
