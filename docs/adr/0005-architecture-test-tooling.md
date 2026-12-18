# 0005 Architecture test tooling

## Context
The coding guidelines require that layer boundaries are enforced by tests (ArchUnitNET or NetArchTest) and that time is never read directly.

## Decision
- `NetArchTest.Rules` plus reflection over referenced assemblies in `ZollAusfuhr.Architecture.Tests`: allowed project references per layer, the domain references only the framework, domain and application use no I/O, serialization, XML, network or UI namespaces.
- `Microsoft.CodeAnalysis.BannedApiAnalyzers` with `BannedSymbols.txt` for every project: no `DateTime.Now`/`UtcNow`/`Today`, no `DateTimeOffset.Now`/`UtcNow`, no blocking on tasks.
- Architecture tests run without coverage instrumentation, because the instrumentation adds I/O dependencies to the assemblies under test.

## Consequences
NetArchTest is smaller than ArchUnitNET and sufficient for dependency rules. Rules about naming or method size are left to code review.

## Status
Accepted
