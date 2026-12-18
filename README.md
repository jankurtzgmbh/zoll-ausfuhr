# Zoll-Ausfuhr

Windows desktop application that turns commercial invoices (PDF) into export declaration import files for German customs software and corrects the invoice document in the same step.

- Multi-tenant, with tenants selected explicitly
- Invoice layouts taught in the application, no code changes required
- First export target: Z-ATLAS `E_EXP_DAT` V30
- User interface in German

## Documentation

- [Specification](docs/specification.md)
- [Coding guidelines](docs/coding-guidelines.md)
- [UI guidelines](docs/ui-guidelines.md)
- [Security](docs/security.md) · [Security policy](SECURITY.md)
- [Architecture decisions](docs/adr/)
- [Changelog](CHANGELOG.md)

## Status

Early development.

## Build

```
dotnet build
dotnet test
```

## License

Copyright 2026 Jan Kurtz GmbH. Licensed under the [Apache License 2.0](LICENSE).
