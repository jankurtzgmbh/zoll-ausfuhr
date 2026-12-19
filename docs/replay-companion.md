# Companion file for `declaration replay`

`declaration replay` recreates the declaration of an old reference case and compares it with the file of the previous solution (1.0.3). The old file shows only part of what the user typed in at the time. A companion file documents the rest, so that a whole set of reference cases can be run again after every larger change, with the same result each time.

## Where it lives

Beside the old file, with the same name and the ending `.replay.json`:

```
E_EXP_DAT_1001_20260310101500.xml
E_EXP_DAT_1001_20260310101500.replay.json   <- optional
```

The file is optional. Without it, the replay behaves as before. With it, the replay prints `Begleitdatei … verwendet`, so a run shows which cases used one. Reference cases and their companion files hold real data and stay in `private\testdata`; they never go into the repository.

## Format

A JSON object. Every property is optional. A property that is not known, has a value of the wrong type (for example `"packages": "12"`, `null`, `true` or a list where a number is expected) or appears twice (also inside `netMasses`) makes the replay of that file fail with the reason, so that a typo cannot silently drop an input.

| Property | Type | Same as option of `declaration export` | Meaning |
|----------|------|-----------------------------------------|---------|
| `freight` | number, 0 or more | `--freight` | Freight in the invoice currency for an invoice that prints no freight line. |
| `netMasses` | list of `{ "invoice": "…", "position": "…", "kilograms": number > 0 }` | `--net-mass [invoice/]position=kg` | Net masses typed in for rows that print none. `invoice` is optional for a single invoice. |
| `loadCarriers` | whole number, 0 or more | `--load-carriers` | Number of load carriers. |
| `rateDay` | text `YYYY-MM-DD` | `--rate-day` | Day whose customs exchange rate was used. |
| `packages` | whole number above 0 | `--packages` | Only if it differs from the sum of the packages in the old file. |
| `repacked` | `true` or `false` | `--repacked` | Whether the goods were repacked. |
| `note` | text | | Free text for people (why the case is special); not used by the tool. |

## Example (invented data)

```json
{
  "note": "Invented example: consolidated shipment of two invoices, two pallets.",
  "loadCarriers": 2,
  "freight": 85.50,
  "rateDay": "2026-03-31",
  "netMasses": [
    { "invoice": "1002", "position": "3", "kilograms": 12.5 }
  ]
}
```

## What it does not do

The companion file feeds the replay only. It does not hide a difference: the comparison with the old file runs as before, and everything not explained by a documented deviation stays a difference. A value in the companion file is the user's statement of what was typed in at the time; it is not checked against the invoice.
