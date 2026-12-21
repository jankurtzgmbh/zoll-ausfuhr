using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Reviews and exports invented documents; nothing is written. For the pictures of „Alle bereiten exportieren“.</summary>
internal sealed class CannedBatchExporter : IDocumentExporter
{
    /// <summary>The names of the documents of the batch, in the order of the list.</summary>
    public static readonly string[] Names = ["Rechnung_900101.pdf", "Rechnung_900301.pdf", "Rechnung_900401.pdf", "Rechnung_900501.pdf", "Rechnung_900601.pdf"];

    public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken)
    {
        var name = System.IO.Path.GetFileName(path);
        var number = name["Rechnung_".Length..^".pdf".Length];
        var warning = new ExportFinding(0, FindingLevel.Warning, "▲", "Warnung", "INV301", "Die Ursprungsangabe weicht vom Artikelgedächtnis ab.");
        var duplicate = new ExportFinding(1, FindingLevel.Warning, "▲", "Warnung", "EXP013", "Die Rechnung wurde schon am 18.12.2026 von A. Muster exportiert.");
        var findings = number switch
        {
            "900301" => new[] { warning },
            "900401" => new[] { warning, duplicate },
            _ => [],
        };
        return Task.FromResult(new ExportReviewView
        {
            Findings = findings,
            Declarations =
            [
                new DeclarationSummary(
                    string.Empty,
                    [
                        new SummaryLine("Rechnung(en)", number + "-12012027"),
                        new SummaryLine("Empfänger", number == "900501" ? "Beispiel Handels GmbH, Salzburg" : "Muster Handel AG, Wien"),
                        new SummaryLine("Bestimmungsland", "AT"),
                        new SummaryLine("Warenwert", "1.250,00 EUR"),
                        new SummaryLine("Colli", "4"),
                        new SummaryLine("Ladungsträger", "1"),
                        new SummaryLine("Rohmasse", "333,92 kg"),
                        new SummaryLine("Präferenz", "Ausführererklärung (REX)"),
                    ]),
            ],
            Stamp = "stamp-" + number,
        });
    }

    public Task<ExportResultView> ExportAsync(
        string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
    {
        // The fourth document ends open (the log could not be written): the batch stops there.
        var open = path.Contains("900501", StringComparison.Ordinal);
        var name = System.IO.Path.GetFileName(path);
        var files = new[] { new ExportedFile("E_EXP_DAT_" + name[..^4] + ".xml", @"C:\Zoll\out\" + name[..^4] + ".xml") };
        return Task.FromResult(new ExportResultView
        {
            Kind = open ? ExportResultKind.Open : ExportResultKind.Created,
            Title = open ? "Nachverarbeitung fehlgeschlagen – nicht erneut exportieren" : "Export erzeugt.",
            Files = files,
            Folder = @"C:\Zoll\out",
        });
    }
}
