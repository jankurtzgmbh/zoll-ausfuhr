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
| PdfPig | 0.1.16 | Apache-2.0 (`src/ZollAusfuhr.Pdf/Licenses/PdfPig-LICENSE.txt`, shipped as `licenses/PdfPig-LICENSE.txt`) | Reads invoice PDFs and is the base of the PDF writer in the application (shipped); writes the synthetic sample invoices (tool) |

The table lists direct dependencies. Transitive dependencies are pinned in the committed `packages.lock.json` files; their licences are checked on every pull request by the dependency review (allowed: MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, MS-PL).

## Windows SDK projection (desktop application only)

The desktop application targets the Windows SDK to draw PDF pages with `Windows.Data.Pdf`, a part of Windows (ADR 0008). The .NET SDK then puts `WinRT.Runtime.dll` (C#/WinRT, MIT) and `Microsoft.Windows.SDK.NET.dll` (from `Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57, licence of the Windows SDK) into its build output. The command line does not use them. `Microsoft.Windows.SDK.NET.dll` is shipped unmodified as Distributable Code under the REDIST list of the Windows SDK (https://learn.microsoft.com/en-us/legal/windows-sdk/redist, entry "Microsoft.Windows.SDK.NET.Ref") and the Microsoft Software License Terms for the Windows SDK (https://aka.ms/WinSDKLicenseURL).

Terms for `Microsoft.Windows.SDK.NET.dll`: this file is © Microsoft Corporation. Whoever receives or passes on the desktop application may use the file only together with this application and only on Windows, may not modify it or alter its copyright, trademark or patent notices, and may not pass it on separately from the application. Microsoft provides the file "as is"; any further rights in it are only those granted by the Microsoft Software License Terms for the Windows SDK.

## Fonts

| Font | Licence | Purpose |
|------|---------|---------|
| Noto Sans Regular (Copyright 2022 The Noto Project Authors) | SIL Open Font License 1.1 (`src/ZollAusfuhr.Pdf/Fonts/OFL.txt`, shipped as `licenses/NotoSans-OFL.txt`) | Replacement font for text written into corrected invoices (embedded in `ZollAusfuhr.Pdf` and as a subset in the corrected PDF); also used for the synthetic sample invoices. The font is not modified, only subset. |

## What is shipped with the application

The folder `licenses` next to the program holds: `LICENSE.txt` and `NOTICE.txt` of this project, `PdfPig-LICENSE.txt` (Apache-2.0 with the notices PdfPig carries for the Adobe glyph list), `NotoSans-OFL.txt` (SIL Open Font License 1.1), `MIT-LICENSES.txt` (MIT texts of the shipped MIT packages: Microsoft.Extensions.Hosting and System.CommandLine, and for the desktop application `WinRT.Runtime.dll` with its own copyright line, © Microsoft Corporation) and this file. A test (`ShippedLicensesTests`) fails if one of them is missing from the build output; a second test (`ShippedLibrariesTests`, desktop) fails if a library in the desktop output has no licence assigned.
