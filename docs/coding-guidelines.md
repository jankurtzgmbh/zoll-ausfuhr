# Coding guidelines

These rules are binding for all code in this repository. Deviations need an ADR (`docs/adr/`).

## 1. Platform and build

- .NET 10 (pinned in `global.json`), C# latest, `x64`, Windows.
- `Directory.Build.props` applies to all projects: nullable enabled, implicit usings, `TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`, deterministic builds, NuGet audit.
- Central package management (`Directory.Packages.props`); lock files (`packages.lock.json`) committed; `RestoreLockedMode` in CI.
- `dotnet format --verify-no-changes` must pass.

## 2. Architecture

Clean architecture with dependencies pointing inwards:

```
Desktop, Cli  ->  Application  ->  Domain
Pdf, Export.ZAtlas, Storage.Json  ->  Application (implement ports)  ->  Domain
```

- `Domain`: no dependencies except the BCL. No I/O, no clock, no culture.
- `Application`: use cases and port interfaces (`IInvoiceSource`, `IDeclarationExporter`, `IInvoiceCorrector`, `ITenantRepository`, `IClock`, …).
- Adapters implement ports; they never reference each other.
- `Desktop` and `Cli` are composition roots (Microsoft.Extensions.Hosting + DI). No business logic there.
- Boundaries are enforced by architecture tests (ArchUnitNET or NetArchTest).

## 3. Code style

- One public type per file; file name = type name. File-scoped namespaces matching the folder.
- Classes `sealed` unless designed for inheritance. Prefer `record`/`record struct` for value objects.
- Value objects for domain primitives instead of strings/decimals: `HsCode`, `CountryCode`, `CustomsOfficeNumber`, `Eori`, `InvoiceNumber`, `Money`, `Mass`. Validation happens in their factory methods.
- `decimal` for money and mass, never `double`.
- Methods do one thing; guideline ≤ 30 lines, ≤ 4 parameters (otherwise a parameter object).
- No static mutable state, no service locator, no `DateTime.Now` (use `IClock`/`TimeProvider`).
- Immutable collections in the domain (`IReadOnlyList<T>`).
- Async all the way for I/O, with `CancellationToken`. No `.Result`/`.Wait()`.
- Strings: `StringComparison.Ordinal`/`OrdinalIgnoreCase` for keys and identifiers; `CultureInfo.InvariantCulture` for file formats; `de-DE` only when parsing documents or formatting UI.
- Regular expressions: always with `RegexOptions.CultureInvariant` and a timeout (`TimeSpan.FromMilliseconds(250)` default), source-generated where the pattern is constant.
- Comments explain *why*. XML doc comments on public APIs of `Domain` and `Application`.
- No commented-out code. `TODO` only with an issue number.

## 4. Errors and validation

- Business problems in an invoice (missing data, implausible values) are **not exceptions**. They are `ValidationIssue` objects (`Severity` = Error/Warning/Info, code, German message key, field reference, optional suggestion).
- Expected failures of operations (file not found, locked, invalid PDF) are returned as `Result<T>` with a typed error.
- Exceptions only for programming errors and truly unexpected states. Catch them at the composition root, log them, show a German message.
- Every `ValidationIssue` has a stable code (`INV001` …) documented in `docs/validation-codes.md`.

## 5. Logging

- Serilog via `Microsoft.Extensions.Logging`. Structured messages, no string concatenation.
- No personal data in logs at `Information` level or below: no names, addresses, item descriptions. Invoice numbers and tenant IDs are allowed.
- Log files rotate daily, retention 30 days.

## 6. Localisation

- All user-facing text in `.resx` resources, German as neutral culture. No literal UI strings in code.
- Resource keys in English, describing the purpose (`Validation_DestinationIsEuMember`).
- Formal address ("Sie"), short and concrete. Wording rules in `docs/ui-guidelines.md`.

## 7. Testing

- xUnit v3. Assertions: built-in `Assert` or Shouldly. **No FluentAssertions** (commercial licence since v8).
- Snapshot/golden-file tests with Verify for XML and extracted invoice data.
- Test projects mirror the source projects (`ZollAusfuhr.Domain.Tests` …).
- Test names: `Method_Situation_ExpectedResult` or plain behaviour sentences.
- Every domain rule and every validation code has at least one test. Every bug fix starts with a failing test.
- Coverage target: Domain and Application ≥ 90 % lines, adapters ≥ 70 %. Coverage is reported in CI.
- Tests are deterministic: no clock, culture or file-system dependencies without abstraction or temp folders.
- Local reference tests against real documents use trait `Category=LocalReference` and are skipped when `ZOLLAUSFUHR_REFERENCE_DATA` is not set.

## 8. Dependencies

Allowed licences: MIT, Apache-2.0, BSD-2/3-Clause, MS-PL. Not allowed: GPL/AGPL/LGPL (except dynamic system components), "community"/"non-commercial" licences, unclear licences. Every dependency is listed in `THIRD-PARTY-NOTICES.md` with version and licence.

Planned: PdfPig, PDFsharp 6, PDFtoImage (PDFium), Serilog, Microsoft.Extensions.*, Velopack, xUnit v3, Shouldly, Verify, ArchUnitNET/NetArchTest.

## 9. Git

The rules for all repositories are in [CONTRIBUTING.md](https://github.com/jankurtzgmbh/.github/blob/main/CONTRIBUTING.md) of the organization.

- `main` is always releasable. Work on short-lived branches `feature/…`, `fix/…`; merge via pull request with green CI.
- Imperative English commit messages without a prefix (`Add exit customs office lookup`). One logical change per commit.
- Never rewrite published history, never skip hooks.
- Versioning: SemVer, tags `vX.Y.Z`, `CHANGELOG.md` (Keep a Changelog).
