using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The preview of the corrected invoice on the synthetic sample invoices: it is the file the export writes, and it writes nothing itself.</summary>
public sealed class SampleCorrectionPreviewTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleCorrectionPreviewTests()
    {
        var config = Path.Combine(root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        // The sample tenant writes below the documents folder of the user; the tests use a folder of their own.
        var tenantFile = Path.Combine(config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        File.WriteAllText(tenantFile, json);
        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
        Directory.CreateDirectory(OutputFolder);
    }

    private string OutputFolder => Path.Combine(root, "xml");

    private string InvoiceFolder => Path.Combine(root, "invoices");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private InvoiceCorrectionPreviewer Previewer() =>
        new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    [Theory]
    [InlineData("standard-single-invoice")]
    [InlineData("consolidated-two-invoices")]
    [InlineData("freight-item")]
    [InlineData("non-eu-origin")]
    public async Task ThePreviewIsByteIdenticalToTheFileTheExportWrites(string sample)
    {
        var manual = sample switch
        {
            "consolidated-two-invoices" => new ManualInput { Packages = 5, LoadCarriers = 2 },
            "freight-item" => new ManualInput { Freight = 85m },
            "non-eu-origin" => new ManualInput { Packages = 3, LoadCarriers = 1 },
            _ => ManualInput.None,
        };
        // The date chosen in the window goes to the preview as to the export: it fixes the exchange rate and with it the preference statement.
        var date = new DateOnly(2026, 3, 10);
        var preview = await Previewer().PreviewAsync("MUSTER", Pdf(sample), manual, date, TestContext.Current.CancellationToken);
        preview.Problem.ShouldBeNull();
        var content = preview.Content.ShouldNotBeNull();

        var input = manual.ToExportInput() with { PresentationDate = date, CheckPresentationDate = false, AcceptWarnings = true };
        var exported = await services.GetRequiredService<DeclarationExportService>().ExportAsync(
            TenantId.TryCreate("MUSTER").Value, Pdf(sample), input, TestContext.Current.CancellationToken);

        exported.IsSuccess.ShouldBeTrue();
        var written = await File.ReadAllBytesAsync(exported.Value.InvoiceFile.ShouldNotBeNull(), TestContext.Current.CancellationToken);
        content.ShouldBe(written);
    }

    [Fact]
    public async Task ThePreviewWritesNothingAndLogsNothing()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };

        var preview = await Previewer().PreviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        preview.Content.ShouldNotBeNull();
        Directory.EnumerateFileSystemEntries(OutputFolder).ShouldBeEmpty();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        Directory.Exists(Path.Combine(root, "config", "tenants", "MUSTER", "data")).ShouldBeFalse();
    }

    [Fact]
    public async Task EveryChangeIsMarkedOnTheOriginalOrTheCorrectedFileAndNamedInGerman()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };

        var preview = await Previewer().PreviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        preview.Rows.ShouldNotBeEmpty();
        preview.Pages.ShouldNotBeEmpty();
        foreach (var row in preview.Rows)
        {
            row.What.ShouldNotBeNullOrWhiteSpace();
            var field = CorrectionPreview.FieldOf(row.Id);
            var marks = preview.OriginalMarks.Concat(preview.CorrectedMarks).Where(mark => mark.Field == field).ToList();
            marks.ShouldNotBeEmpty(row.What);
            marks.ShouldAllBe(mark => mark.Width > 0 && mark.Height > 0 && mark.Page >= 1 && mark.Page <= preview.Pages.Count);
            (row.Before.Length + row.After.Length).ShouldBeGreaterThan(0);
        }

        preview.Rows.Select(row => row.What).ShouldContain(InvoiceCorrectionPreviewer.KindText(CorrectionKind.TotalGrossMass));
    }

    [Fact]
    public async Task ADocumentThatLacksDataGivesAGermanReasonInsteadOfAFile()
    {
        var preview = await Previewer().PreviewAsync("MUSTER", Pdf("unknown-destination"), ManualInput.None, null, TestContext.Current.CancellationToken);

        preview.Content.ShouldBeNull();
        preview.Problem.ShouldNotBeNull().ShouldContain("Fehler");
        preview.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task AFileThatIsNoPdfGivesAGermanReason()
    {
        var path = Path.Combine(root, "kaputt.pdf");
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(path, "kein PDF", TestContext.Current.CancellationToken);

        var preview = await Previewer().PreviewAsync("MUSTER", path, ManualInput.None, null, TestContext.Current.CancellationToken);

        preview.Content.ShouldBeNull();
        preview.Problem.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void EveryKindOfCorrectionHasAGermanName()
    {
        foreach (var kind in Enum.GetValues<CorrectionKind>())
        {
            InvoiceCorrectionPreviewer.KindText(kind).ShouldNotBeNullOrWhiteSpace();
        }
    }
}
