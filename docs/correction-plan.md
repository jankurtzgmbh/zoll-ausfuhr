# Correction plan for invoice PDFs

`CorrectionPlanner` (`src/ZollAusfuhr.Application/Corrections`) decides what has to change on an invoice before it is archived (specification 9). It reads nothing from the file and writes nothing: it works on the places where the extraction found the values (`ValueSource`) and on the text of the pages, and returns a `CorrectionPlan`. A writer (later steps) carries the plan out.

A plan is a list of steps. Every step names what it changes (`CorrectionKind`), the printed text that goes (`TextRemoval`: page, edges, baseline, text as read) and the text that comes (`TextInsertion`: page, position, text, font size, and the printed word whose font is copied). Positions are in points, the baseline is measured from the upper page edge.

| Step | When | What happens |
|------|------|--------------|
| `TotalGrossMass`, `TotalNetMass` | The invoice prints the total as 0,00 and the lines add up to more. | The printed value and the unit behind it are removed and written again with the sum of the lines (number format of the layout profile). |
| `GrossMassWithLoadCarriers` | No invoice of the declaration prints it and it can be determined. | Written into the blank (underscores) of the line "…Ladungsträger…" if there is one, otherwise as a new line below the totals. The value is the same as in the declaration (`GrossMassRule`). |
| `Packages` | The invoice prints no packages and the user gave a number. | New line below the totals, text of the tenant (`rules.packagesText`, or `packagesTextRepacked` if repacked). |
| `ReplaceStatement` | A statement applies and the printed one differs (ignoring white space and case). Above the threshold with REX configured the statement is the REX text of the tenant. | The printed lines are removed. The text of the invoice (if the user changed it) or of the destination country is wrapped to the width of the old block, starting at its position. If it needs more lines than before, the font size shrinks in steps of 0.25 pt down to 7 pt. |
| `AddStatement` | A statement applies and none is printed (`INV034`). | New lines below the totals, from their left edge to the right-most text of the page. |
| `RemoveStatement` | The mode in effect is `MovementCertificate`: fixed for the destination, or `WithoutAuthorisation` above the threshold of the originating goods with EUR.1 configured for the destination (`INV035`, `INV036`). | The printed statement is removed; a movement certificate replaces it. With the mode `None` a printed statement stays and is warned about (`INV050`). |

A replaced total takes only the value and the words that follow it closely (the unit, at most one font size apart); other text on the same baseline stays where it is. For a declaration of several invoices the gross mass with load carriers, the packages and a missing statement are written on the last invoice only (`CorrectionInput.WriteDeclarationTotals`), see `docs/export.md`.

New lines stand one and a quarter font sizes below the lowest printed total (weights, load carriers, packages), one under the other, in the font of that line.

Findings: `COR001` no place for a new line, `COR002` the statement does not fit even at 7 pt (it is then written below the old block, if there is room), `COR003` a statement applies but no text exists, `COR004` the end of the printed statement is unclear, `COR005` a new text would collide with printed text or the page edge.

**End of the printed statement.** The reader (`StatementReader`) stops at a line that matches `statement.endPattern` of the layout profile or, without a pattern, at the end of a sentence (a line ending in `.`, `!` or `?`, not after a word of up to three letters such as `Nr.`). 1.0.3 did the same with its closing words. A statement that ends otherwise (gap, line limit, page end) is read as far as it goes but marked unclear (`ExtractedInvoice.PrintedPreferenceStatementUnclear`); the plan then neither removes nor replaces it (`COR004`) unless it already reads as intended. A line that follows the statement directly, such as a bank line, is thus not taken along.

**Collision check.** New text (new lines below the totals, a new statement, a replacement that needs more lines) is measured with the printed font. It must not overlap any printed word that stays on the page, text of an earlier step, or the page edges (18 pt margin); otherwise the step is not planned and `COR005` is reported. Words that a step removes do not count. An entry that cannot be planned is missing from the steps; the invoice is then not corrected at that point.

## Decisions compared with 1.0.3

See the table in the pull request. In short: the unit behind a replaced total is written again, new lines are stacked instead of sharing one position, and a missing statement is added.

## Not part of this step

Measuring text, choosing and embedding fonts, and changing the PDF are the job of the writer (`docs/pdf-writer.md`); `PdfTextMeasurer` fills the port `ITextMeasurer`. The plan is only checked on synthetic text with fixed character widths here; the look of real corrected invoices has to be seen at the laptop.

## Preview

`DeclarationExportService.PreviewCorrectionAsync` makes the corrected file for the desktop window „Korrekturvorschau“. It runs the same check, declarations, plan and writer as the export (`InvoiceCorrectionService`), keeps the result in memory and writes nothing: no declaration files, no log entry, no learning of items, no file in the invoice folder. The bytes are the ones the export writes for the same input (a test compares them on the sample invoices). `CorrectedInvoice.Changes` lists where the text changes: removed text on the original, new text on the corrected file (its width is measured the way the writer writes it); the window marks these places on both pages.
