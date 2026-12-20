using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The export dialog's code on the synthetic sample invoices: it writes what <c>declaration export</c> writes, and the review writes nothing.</summary>
public sealed class SampleExportTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;

    public SampleExportTests()
    {
        var config = Path.Combine(root, "config");
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(config, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var tenantFile = Path.Combine(config, "tenants", "MUSTER", "tenant.json");
        var json = File.ReadAllText(tenantFile)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\XML", OutputFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("%DOCUMENTS%\\\\Zoll\\\\%TENANT%\\\\HR", InvoiceFolder.Replace("\\", "\\\\", StringComparison.Ordinal), StringComparison.Ordinal);
        File.WriteAllText(tenantFile, json);
        services = new ServiceCollection().AddZollAusfuhr(config).BuildServiceProvider();
    }

    private string OutputFolder => Path.Combine(root, "xml");

    private string InvoiceFolder => Path.Combine(root, "invoices");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private static string Pdf(string sample) => Path.Combine(AppContext.BaseDirectory, "samples", "invoices", sample + ".pdf");

    private DocumentExporter Exporter() => new(services.GetRequiredService<DeclarationExportService>(), services.GetRequiredService<MessageCatalog>());

    [Fact]
    public async Task TheReviewShowsTheSummaryAndWritesNothing()
    {
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldBeNull();
        review.IsBlocked.ShouldBeFalse();
        var summary = review.Declarations.ShouldHaveSingleItem();
        summary.Title.ShouldBeEmpty();
        summary.Lines.Select(line => line.Label).ShouldBe(
            ["Rechnung(en)", "Empfänger", "Bestimmungsland", "Ausgangszollstelle", "Warenort", "Warenwert", "Rohmasse", "Colli", "Ladungsträger", "Gestellung"]);
        summary.Lines.ShouldAllBe(line => line.Value.Length > 0);
        Directory.Exists(OutputFolder).ShouldBeFalse();
        Directory.Exists(InvoiceFolder).ShouldBeFalse();
        Directory.Exists(Path.Combine(root, "config", "tenants", "MUSTER", "data")).ShouldBeFalse();
    }

    [Fact]
    public async Task TheDeclarationFileIsTheOneTheCommandLineWouldWrite()
    {
        var manual = ManualInput.None;
        var expected = await services.GetRequiredService<DeclarationExportService>().PrepareAsync(
            TenantId.TryCreate("MUSTER").Value, Pdf("standard-single-invoice"), manual.ToExportInput() with { AcceptWarnings = true }, TestContext.Current.CancellationToken);
        expected.IsSuccess.ShouldBeTrue();
        var file = expected.Value.Files.ShouldHaveSingleItem();

        var result = await Exporter().ExportAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, warningsAccepted: false, TestContext.Current.CancellationToken);

        result.Kind.ShouldBe(ExportResultKind.Created, string.Join(" ", result.Details));
        var written = result.Files.Single(candidate => candidate.Name.EndsWith(".xml", StringComparison.Ordinal) && candidate.Path.StartsWith(OutputFolder, StringComparison.Ordinal));
        (await File.ReadAllBytesAsync(written.Path, TestContext.Current.CancellationToken)).ShouldBe(file.Content);
        result.Folder.ShouldBe(OutputFolder);
        result.Files.Any(candidate => candidate.Name.EndsWith(".pdf", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public async Task AWarningThatIsNotAcceptedWritesNothingAndAcceptingItWritesTheFiles()
    {
        var manual = new ManualInput { Packages = 3, LoadCarriers = 1 };
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("non-eu-origin"), manual, null, TestContext.Current.CancellationToken);
        review.IsBlocked.ShouldBeFalse();
        review.Findings.ShouldContain(finding => finding.Level == FindingLevel.Warning);

        var refused = await Exporter().ExportAsync("MUSTER", Pdf("non-eu-origin"), manual, null, warningsAccepted: false, TestContext.Current.CancellationToken);
        refused.Kind.ShouldBe(ExportResultKind.NotCreated);
        refused.Files.ShouldBeEmpty();
        Directory.Exists(OutputFolder).ShouldBeFalse();

        var accepted = await Exporter().ExportAsync("MUSTER", Pdf("non-eu-origin"), manual, null, warningsAccepted: true, TestContext.Current.CancellationToken);
        accepted.Kind.ShouldBe(ExportResultKind.Created);
        accepted.Files.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task ADocumentThatLacksDataIsBlockedWithItsFindings()
    {
        var review = await Exporter().ReviewAsync("MUSTER", Pdf("unknown-destination"), ManualInput.None, null, TestContext.Current.CancellationToken);

        review.IsBlocked.ShouldBeTrue();
        review.Declarations.ShouldBeEmpty();
        review.Findings.ShouldContain(finding => finding.Level == FindingLevel.Error);
        review.Findings.Select(finding => finding.Level).ShouldBe(review.Findings.Select(finding => finding.Level).OrderByDescending(level => level));
    }

    [Fact]
    public async Task ASecondExportOfTheSameInvoiceIsAWarningInTheReview()
    {
        var manual = ManualInput.None;
        (await Exporter().ExportAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, false, TestContext.Current.CancellationToken))
            .Kind.ShouldBe(ExportResultKind.Created);

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("standard-single-invoice"), manual, null, TestContext.Current.CancellationToken);

        review.Findings.ShouldContain(finding => finding.Code == "EXP013" && finding.Level == FindingLevel.Warning);
    }

    [Fact]
    public async Task ADocumentOfSeveralInvoicesShowsTheCorrectionAndOneBlockPerDeclaration()
    {
        var manual = new ManualInput { Packages = 5, LoadCarriers = 2 };

        var review = await Exporter().ReviewAsync("MUSTER", Pdf("consolidated-two-invoices"), manual, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldBeNull();
        review.Corrections.ShouldNotBeEmpty();
        review.Declarations.ShouldAllBe(declaration => declaration.Lines.Count > 0);
    }

    [Fact]
    public async Task AFileThatIsNoPdfGivesAGermanProblemInTheReview()
    {
        var path = Path.Combine(root, "kaputt.pdf");
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(path, "kein PDF", TestContext.Current.CancellationToken);

        var review = await Exporter().ReviewAsync("MUSTER", path, ManualInput.None, null, TestContext.Current.CancellationToken);

        review.Problem.ShouldNotBeNullOrWhiteSpace();
        review.IsBlocked.ShouldBeTrue();
    }

    [Fact]
    public async Task TheProposedDateHasAWindowAndADateInThePastIsRefused()
    {
        var dates = new PresentationDates(
            services.GetRequiredService<ITenantRepository>(), services.GetRequiredService<PresentationDateService>(), services.GetRequiredService<MessageCatalog>());

        var proposal = await dates.ProposeAsync("MUSTER", TestContext.Current.CancellationToken);
        var past = await dates.CheckAsync("MUSTER", new DateOnly(2020, 1, 7), TestContext.Current.CancellationToken);

        proposal.Problem.ShouldBeEmpty();
        proposal.Date.ShouldNotBeNull().ShouldBeGreaterThan(new DateOnly(2026, 12, 20));
        proposal.Window.ShouldContain("–");
        past.ShouldContain(finding => finding.IsError && finding.Text.Contains("PRES001", StringComparison.Ordinal));
        (await dates.CheckAsync("MUSTER", proposal.Date.Value, TestContext.Current.CancellationToken)).ShouldAllBe(finding => !finding.IsError);
    }
}
