# 0007 Own narrow PDF writer on PdfPig

## Context
ADR 0001 named PDFsharp 6 for writing PDFs. PDFsharp is licensed under AGPL-3.0 from version 6.5.0; the last MIT version (6.2.4) would have to stay frozen, which rules out security and maintenance updates. The correction of an invoice needs only a small part of a PDF library: remove printed text, write a few lines of new text, embed a replacement font. The previous solution also used its own content stream editor and no library.

## Decision
- The corrected invoice is written by our own narrow writer in `ZollAusfuhr.Pdf/Writing`, built on PdfPig (Apache-2.0) for parsing, fonts and tokens. This ADR supersedes the PDFsharp part of ADR 0001.
- Text is removed by taking the glyphs out of the content stream: a removed glyph becomes a `TJ` adjustment of its own width, so every other glyph keeps its position. Nothing is covered with white boxes.
- Changed pages are appended as an incremental update. The original bytes stay in front, unchanged.
- Every corrected file is read again before it is returned; any difference outside the corrected places stops the correction.
- If this approach had failed on real invoices, PDFium would have been the fallback. A spike on the synthetic samples and real invoices of the previous solution succeeded (December 2026), so PDFium is not used for writing.

## Consequences
No AGPL dependency and no frozen library version. We maintain about a thousand lines of PDF code ourselves; `docs/pdf-writer.md` describes it, and the tests cover the operators and file structures that occur. Unusual files (rotated pages, text in form XObjects, fonts set by graphics states) are refused with a message instead of being corrected.

## Status
Accepted
