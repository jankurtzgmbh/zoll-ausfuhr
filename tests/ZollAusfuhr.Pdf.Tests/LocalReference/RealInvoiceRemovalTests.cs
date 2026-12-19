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
            return [];
        }

        var bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
        var failures = new List<string>();
        foreach (var page in text.Value.Pages)
        {
            var words = page.Lines.SelectMany(line => line.Words).ToList();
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
