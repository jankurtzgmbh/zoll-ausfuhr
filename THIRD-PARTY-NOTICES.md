# Third-party notices

| Package | Version | Licence | Purpose |
|---------|---------|---------|---------|
| xunit.v3 | 4.0.4 | Apache-2.0 | Test framework (tests only) |
| Shouldly | 4.3.0 | BSD-3-Clause | Test assertions (tests only) |
| coverlet.MTP | 10.1.1 | MIT | Code coverage (tests only) |
| NetArchTest.Rules | 1.3.2 | MIT | Architecture tests (tests only) |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | 5.6.0 | MIT | Build-time analyzer for banned APIs (not shipped) |
| Microsoft.Extensions.Hosting | 10.0.16 | MIT | Dependency injection and hosting in the composition roots |
| System.CommandLine | 2.0.16 | MIT | Command line parsing |

The table lists direct dependencies. Transitive dependencies are pinned in the committed `packages.lock.json` files; their licences are checked on every pull request by the dependency review (allowed: MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, MS-PL).
