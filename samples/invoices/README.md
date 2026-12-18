# Sample invoices

Synthetic commercial invoices for tests and demonstrations. All companies, persons, items and numbers are fictitious. The files are produced by `tools/SampleInvoiceGenerator` and committed so that tests and layout profiles can use them directly.

| File | Covers |
|------|--------|
| `standard-single-invoice.pdf` | One invoice; totals, packages and gross mass incl. load carriers printed |
| `consolidated-two-invoices.pdf` | Two invoices in one PDF, `EU`/`NU` preference marks, weight totals of zero, blank load carrier line |
| `freight-item.pdf` | Freight row that is not a customs item but counts towards the invoice value; separate delivery address; repacked packages |
| `long-item-number.pdf` | Item number running into the description column |
| `non-eu-origin.pdf` | Non-EU origin marked `NU`, and non-EU origin wrongly marked `EU` |
| `unknown-destination.pdf` | Destination country unknown to the sample tenant; no preference statement |
| `eu-destination.pdf` | Destination inside the EU |
| `many-items.pdf` | Item table continuing on further pages |

Every file embeds its font as a subset, so glyphs that do not occur in the document are missing from the font.

## Regenerating

```
dotnet run --project tools/SampleInvoiceGenerator -- samples/invoices
```

Generating twice gives identical files. A test compares the committed files with the generator output; after changing the generator, regenerate and commit the files.

## Font

The invoices use Noto Sans (Copyright 2022 The Noto Project Authors), licensed under the SIL Open Font License 1.1. The font file and licence text are in `tools/SampleInvoiceGenerator/Fonts/`.
