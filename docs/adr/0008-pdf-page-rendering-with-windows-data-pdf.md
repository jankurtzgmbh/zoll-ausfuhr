# 0008 PDF page rendering with Windows.Data.Pdf

## Context
The desktop application shows the invoice next to the data read from it and marks where every value was read (plan of phase 4, step D4). For that it needs a picture of each page in any size. ADR 0001 named PDFtoImage (PDFium) for page rendering; it was never added. The marks themselves are drawn by the application from the places the reading records (`ValueSource`: page, left and right edge, baseline, in points), so the renderer only has to draw the page.

Options:

| Option | What it brings | Cost |
|---|---|---|
| `Windows.Data.Pdf` (PDF renderer of Windows 10 and 11) | No PDF library and no native file; the same renderer as the PDF view of Windows | The project targets the Windows SDK (`net10.0-windows10.0.19041.0`); the .NET SDK then ships the projection assemblies `Microsoft.Windows.SDK.NET.dll` (about 25 MB, licence of the Windows SDK) and `WinRT.Runtime.dll` (MIT) next to the program |
| PDFtoImage with PDFium (MIT, BSD/Apache) | Same renderer as Chrome, well known | A native PDFium library (about 5 MB per platform) plus SkiaSharp with its native library; licence and security updates of native code to follow |
| Embedded browser (WebView2) | Shows PDFs with the PDF viewer of Edge | No own marks on the page possible; ruled out |

## Decision
Pages are drawn with `Windows.Data.Pdf`. Only `WindowsPdfRenderer` in `ZollAusfuhr.Desktop/PdfView` uses it, behind the interface `IPdfRenderer` (an architecture test checks this), so that PDFtoImage can replace it in one class if a page is shown wrongly.

- The file is read into memory and handed to Windows as a stream: the file stays free for other programs and paths on network shares need no file broker.
- Windows gives page sizes in device-independent pixels (1/96 inch); they are converted to points.
- The presenter (`PdfViewPresenter`) draws marks only on a page whose size as rendered equals the size the reading saw (crop box, rotation). Otherwise the page shows no marks and a note instead, so that a mark never lies beside the value.
- 100 % is the printed size on every screen (scaling taken into account); the start setting is the width of the view. A page is rendered at most 4000 pixels wide; larger zoom stretches it.

## Consequences
- The desktop project and every project that references it (desktop tests, architecture tests, screenshot tool) target `net10.0-windows10.0.19041.0` (Windows 10 2004 or later). The command line and the libraries keep `net10.0-windows`.
- No native code and no PDF library come with the desktop application. The projection assembly `Microsoft.Windows.SDK.NET.dll` does, and it is under the licence of the Windows SDK, not a permissive open source licence; whether that licence allows shipping it with the application must be cleared before the first release of the desktop application (the release builds only the command line today). If it is not cleared, the way out is PDFtoImage behind the same interface.
- Tests do not need Windows for the geometry: a test compares every mark of the eight sample invoices with the glyph boxes of PdfPig. Rendering itself is checked by the screenshots of the CI and on a laptop at 100 % and 150 %.
- Pages turned by `/Rotate` or cut by a crop box smaller than the media box show no marks (note on the page). This is rare for invoices; if it is needed, the marks can be turned and moved in the presenter.

## Status
Proposed
