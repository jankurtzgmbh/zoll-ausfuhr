using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Writes synthetic invoices as PDF files with an embedded subset font.</summary>
public static class InvoiceRenderer
{
    private const string FontResource = "NotoSans-Regular.ttf";

    public static byte[] Render(SampleDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        using var builder = new PdfDocumentBuilder { IncludeDocumentInformation = false };
        var font = builder.AddTrueTypeFont(LoadFont());
        foreach (var canvas in InvoiceComposer.Compose(document))
        {
            var page = builder.AddPage(InvoiceLayout.PageWidth, InvoiceLayout.PageHeight);
            foreach (var run in canvas.Runs)
            {
                Draw(page, font, run);
            }
        }

        var pdf = builder.Build();
        DocumentIdentifier.Stabilise(pdf);
        return pdf;
    }

    private static void Draw(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font, TextRun run)
    {
        var x = run.X;
        var y = InvoiceLayout.PageHeight - run.Top;
        if (run.AlignRight)
        {
            var letters = page.MeasureText(run.Text, run.Size, new PdfPoint(0, y), font);
            x -= letters[^1].EndBaseLine.X;
        }

        page.AddText(run.Text, run.Size, new PdfPoint(x, y), font);
    }

    private static byte[] LoadFont()
    {
        using var stream = typeof(InvoiceRenderer).Assembly.GetManifestResourceStream(FontResource)
            ?? throw new InvalidOperationException($"Embedded font '{FontResource}' is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
