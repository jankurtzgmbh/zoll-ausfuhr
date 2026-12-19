using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.LocalReference;

/// <summary>
/// Removes every word of every real invoice (local only, never committed) one at a time. The PDFs are searched
/// in ZOLLAUSFUHR_REFERENCE_DATA and its subfolders. Failures name file, page and word number, never the word.
/// </summary>
[Trait("Category", "LocalReference")]
public sealed class RealInvoiceRemovalTests
{
    [Fact]
    public async Task EveryWordOfARealInvoiceCanBeRemovedAlone()
    {
        var root = Environment.GetEnvironmentVariable("ZOLLAUSFUHR_REFERENCE_DATA");
        var files = string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)
            ? []
            : Directory.GetFiles(root, "*.pdf", SearchOption.AllDirectories);
        Assert.SkipWhen(files.Length == 0, "ZOLLAUSFUHR_REFERENCE_DATA is not set or contains no PDF.");

        var failures = new List<string>();
        foreach (var file in files)
        {
            failures.AddRange(await RemoveEveryWord(file));
        }

        failures.ShouldBeEmpty();
    }

    private static async Task<IEnumerable<string>> RemoveEveryWord(string file)
    {
        var reader = new PdfTextReader(new PdfReaderOptions(), TimeProvider.System);
        var text = await reader.ReadAsync(file, TestContext.Current.CancellationToken);
        if (!text.IsSuccess)
        {
            // Reported, not skipped: a real invoice that cannot be read is not a passed case.
            return [$"{Path.GetFileName(file)}: text not readable ({text.Error!.MessageKey})"];
        }

        var bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
        var failures = new List<string>();
        using var document = UglyToad.PdfPig.PdfDocument.Open(bytes);
        foreach (var page in text.Value.Pages)
        {
            // The words of a free-text note are read like printed text but are no part of the page content.
            var notes = document.GetPage(page.Number).GetAnnotations()
                .Where(note => note.Type == UglyToad.PdfPig.Annotations.AnnotationType.FreeText).Select(note => note.Rectangle).ToList();
            var words = page.Lines.SelectMany(line => line.Words)
                .Where(word => !notes.Exists(note => word.Left >= note.Left - 1 && word.Right <= note.Right + 1
                    && page.Height - word.Top >= note.Bottom - 1 && page.Height - word.Top <= note.Top + 1))
                .ToList();
            for (var i = 0; i < words.Count; i++)
            {
                var word = words[i];
                var result = PdfTextWriter.Write(
                    bytes, [new TextRemoval(page.Number, word.Left, word.Right, word.Top, word.Text)], [], "invoice.pdf", new PdfReaderOptions());
                if (!result.IsSuccess)
                {
                    failures.Add($"{Path.GetFileName(file)} page {page.Number} word {i + 1}: {result.Error!.MessageKey}");
                }
            }
        }

        return failures;
    }
}
