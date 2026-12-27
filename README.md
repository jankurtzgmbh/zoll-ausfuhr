# Zoll-Ausfuhr

Windows desktop application that turns commercial invoices (PDF) into export declaration import files for German customs software and corrects the invoice document in the same step.

- Multi-tenant, with tenants selected explicitly
- Invoice layouts taught in the application, no code changes required
- First export target: Z-ATLAS `E_EXP_DAT` V30
- User interface in German
- Customs exchange rates for invoices in a foreign currency (month of the presentation date)

## Documentation

- [Specification](docs/specification.md)
- [Export of a document](docs/export.md)
- [Intended differences from the previous solution](docs/xml-deviations.md)
- [Companion file for reference cases](docs/replay-companion.md)
- [Correction plan](docs/correction-plan.md) · [PDF writer](docs/pdf-writer.md)
- [Validation codes](docs/validation-codes.md)
- [Coding guidelines](docs/coding-guidelines.md)
- [UI guidelines](docs/ui-guidelines.md)
- [Extending: checklists](docs/extending.md)
- [Backup and restore](docs/backup.md)
- [Security](docs/security.md) · [Security policy](SECURITY.md)
- [Architecture decisions](docs/adr/)
- [Changelog](CHANGELOG.md)

## Development and review

AI tools are used in the development of this project. Every domain decision, such as customs rules, field mappings, codes and thresholds, is reviewed and approved by the company's customs officer before it is merged; pull requests record this in the section "Fachliche Entscheidungen", as a table with the columns "Bisher (1.0.3)", "Neu" and "Auswirkung" (see [pull request template](.github/pull_request_template.md)).

## Status

Early development. The command line is complete enough for a parallel run next to the previous solution (1.0.3); the desktop application covers the daily work (check, complete, preview, export one or several documents, clear open exports, history, settings), and the declarations are still sent with the previous solution until the pilot. The application is signed in the release workflow (Artifact Signing), there is no installer yet. Versions follow Semantic Versioning and come from the Git tag; see [docs/release.md](docs/release.md).

## What it does today

- `invoice read`, `invoice check`, `invoice learn`: read an invoice PDF with a taught layout, validate it, remember layouts.
- `invoice correct`: write only the corrected invoice PDF (gross mass, packages, preference statement, missing totals), with no declaration file and no log entry. Meant for the parallel run.
- `declaration export`: validate, then write the `E_EXP_DAT` file(s) and the corrected PDF as one unit, with an export log; foreign currencies are converted with the customs rate of the presentation date (`--rate-day` for another day).
- `declaration resolve`: list the open exports of a tenant (begun, end unknown) and clear one after looking in Z-ATLAS (`--imported` / `--not-imported`). In the desktop application: „Datei“ › „Offene Exporte klären …“, which is the way for daily work; it clears exactly the chosen export, the command line every open export of the invoice.
- `declaration compare` and `declaration replay`: compare files with those of the previous solution, or recreate old reference cases (optionally with a companion file for their manual inputs); intended differences are listed in `docs/xml-deviations.md` and counted for spot checks.
- `items list|set|forget`: the memory of HS codes and origins per tenant.
- `tenants list|validate`: tenant configuration.

## Build

```
dotnet restore
dotnet build -c Release
dotnet test -c Release --project tests/ZollAusfuhr.Architecture.Tests
dotnet test -c Release --filter-not-namespace ZollAusfuhr.Architecture.Tests --ignore-exit-code 8
```

Local reference tests against real documents (trait `Category=LocalReference`) are skipped unless the environment variable `ZOLLAUSFUHR_REFERENCE_DATA` points to a local data folder. Real documents are never committed.

Requires the .NET 10 SDK (feature band 10.0.4xx, see `global.json`). Tests use xUnit v3 on Microsoft.Testing.Platform.

## Command line

The configuration root contains `global.json` and `tenants/<ID>/tenant.json` (see `samples/config`). Pass it with `--config` or the environment variable `ZOLLAUSFUHR_CONFIG`.

```
dotnet run --project src/ZollAusfuhr.Cli -- tenants list --config samples/config
dotnet run --project src/ZollAusfuhr.Cli -- tenants validate MUSTER --config samples/config
dotnet run --project src/ZollAusfuhr.Cli -- invoice read samples/invoices/standard-single-invoice.pdf --tenant MUSTER --config samples/config
dotnet run --project src/ZollAusfuhr.Cli -- invoice check samples/invoices/standard-single-invoice.pdf --tenant MUSTER --config samples/config
dotnet run --project src/ZollAusfuhr.Cli -- declaration export samples/invoices/standard-single-invoice.pdf --tenant MUSTER --config samples/config --packages 3
```

Exit codes: 0 success, 1 validation errors or unreadable configuration, 2 invalid command line, 3 not implemented yet, 4 export published but a later step failed (do not repeat; see `docs/export.md`), 70 unexpected error, 130 cancelled. Set `ZOLLAUSFUHR_DEBUG=1` to print technical details of an unexpected error.

## Desktop application

The WinForms application is being built step by step (version 0.3.0). It checks invoice PDFs, takes missing values, previews the corrected invoice, exports, clears open exports, shows the history and edits the settings of the tenant; it takes the configuration folder like the command line (`--config` or `ZOLLAUSFUHR_CONFIG`) and needs Windows.

```
dotnet run --project src/ZollAusfuhr.Desktop -- --config samples/config
dotnet run --project tools/DesktopScreenshots -- artifacts/screenshots
```

The second line saves a screenshot of every form in fixed states (`docs/ui-guidelines.md` section 7); CI uploads them as the artifact `desktop-screenshots`.

## License

Copyright 2026 Jan Kurtz GmbH. Licensed under the [Apache License 2.0](LICENSE).
