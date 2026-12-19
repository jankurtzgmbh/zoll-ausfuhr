# Zoll-Ausfuhr

Windows desktop application that turns commercial invoices (PDF) into export declaration import files for German customs software and corrects the invoice document in the same step.

- Multi-tenant, with tenants selected explicitly
- Invoice layouts taught in the application, no code changes required
- First export target: Z-ATLAS `E_EXP_DAT` V30
- User interface in German

## Documentation

- [Specification](docs/specification.md)
- [Export of a document](docs/export.md)
- [Coding guidelines](docs/coding-guidelines.md)
- [UI guidelines](docs/ui-guidelines.md)
- [Security](docs/security.md) · [Security policy](SECURITY.md)
- [Architecture decisions](docs/adr/)
- [Changelog](CHANGELOG.md)

## Development and review

AI tools are used in the development of this project. Every domain decision, such as customs rules, field mappings, codes and thresholds, is reviewed and approved by the company's customs officer before it is merged; pull requests record this in the section "Fachliche Entscheidungen", as a table with the columns "Bisher (1.0.3)", "Neu" and "Auswirkung" (see [pull request template](.github/pull_request_template.md)).

## Status

Early development.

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
```

Exit codes: 0 success, 1 validation errors or unreadable configuration, 2 invalid command line, 3 not implemented yet, 70 unexpected error, 130 cancelled. Set `ZOLLAUSFUHR_DEBUG=1` to print technical details of an unexpected error.

## License

Copyright 2026 Jan Kurtz GmbH. Licensed under the [Apache License 2.0](LICENSE).
