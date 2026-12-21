using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// Makes the corrected invoice file for an export: plans the correction of every invoice of the document, carries it out,
/// verifies the file (the writer and a second verifier) and reads the invoices from the corrected file again to compare them with
/// the declarations. Nothing is written to disk; the export writes the file together with the declarations.
/// </summary>
/// <param name="engine">Opens the invoice file.</param>
public sealed class InvoiceCorrectionService(IPdfCorrectionEngine engine)
{
    /// <summary>Makes the corrected file of a document whose declarations were prepared.</summary>
    /// <param name="preparation">The checked invoices and their declarations; the declarations must not be empty.</param>
    /// <param name="path">The path of the invoice file that was checked.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The corrected file and the findings of the planning, or an error.</returns>
    public async Task<Result<CorrectedInvoice>> CorrectAsync(
        DeclarationPreparation preparation, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(input);
        var read = preparation.Check.Read;
        if (read.Profile is null || read.Text is null || preparation.Declarations.Count == 0)
        {
            throw new InvalidOperationException("The correction needs the layout profile and text of the document and its declarations.");
        }

        var name = DeclarationExportService.LastSegment(path);
        var opened = await engine.OpenAsync(path, cancellationToken).ConfigureAwait(false);
        if (!opened.IsSuccess)
        {
            return opened.Error!;
        }

        using var session = opened.Value;

        // The file was read once for the check and once now: it must still be the same file, or the plan would not fit it.
        if (!read.Text.IsSameFileAs(session.Text))
        {
            return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.DocumentChanged, name);
        }

        var planned = Plan(preparation, read, input, session, name);
        if (!planned.IsSuccess)
        {
            return planned.Error!;
        }

        var plans = planned.Value;
        var plan = new CorrectionPlan([.. plans.SelectMany(entry => entry.Plan.Steps)], [.. plans.SelectMany(entry => entry.Plan.Issues)]);
        var corrected = await session.ApplyAsync(plan, cancellationToken).ConfigureAwait(false);
        if (!corrected.IsSuccess)
        {
            return corrected.Error!;
        }

        if (!plan.IsEmpty)
        {
            var differs = await CompareReadAgainAsync(session, corrected.Value.Content, read, plans, input.Manual, name, cancellationToken).ConfigureAwait(false);
            if (differs is not null)
            {
                return differs;
            }
        }

        return new CorrectedInvoice(corrected.Value.Content, plan.Issues, [.. plan.Steps.Select(step => step.Kind).Distinct()], corrected.Value.Fonts)
        {
            Changes = ChangesOf(plan, session.Measurer, session.Text),
        };
    }

    // The places for the preview: what goes lies on the original, what comes on the corrected file (its width is measured the way it is written).
    private static List<CorrectionChange> ChangesOf(CorrectionPlan plan, ITextMeasurer measurer, DocumentText original)
    {
        var changes = new List<CorrectionChange>();
        for (var number = 0; number < plan.Steps.Count; number++)
        {
            var step = plan.Steps[number];
            var stepNumber = number;
            changes.AddRange(step.Removals.Select(removal => new CorrectionChange(
                stepNumber, step.Kind, IsInsertion: false, removal.Page, removal.Left, removal.Right, removal.Baseline, PrintedFontSize(original, removal), removal.Text)));
            changes.AddRange(step.Insertions.Select(insertion => new CorrectionChange(
                stepNumber,
                step.Kind,
                IsInsertion: true,
                insertion.Page,
                insertion.Left,
                insertion.Left + measurer.Width(insertion.Page, insertion.StyleLeft, insertion.StyleBaseline, insertion.Text, insertion.FontSize),
                insertion.Baseline,
                insertion.FontSize,
                insertion.Text)));
        }

        return changes;
    }

    private const double DefaultFontSize = 9;

    // The size of the printed word, so that the mark covers the letters; a word that is not found there is marked with the usual size.
    private static double PrintedFontSize(DocumentText original, TextRemoval removal) =>
        original.Pages.FirstOrDefault(page => page.Number == removal.Page)?.Lines
            .Where(line => Math.Abs(line.Top - removal.Baseline) <= 0.5)
            .SelectMany(line => line.Words)
            .FirstOrDefault(word => Math.Abs(word.Left - removal.Left) <= 0.5 && word.FontSize > 0)?.FontSize ?? DefaultFontSize;

    private static Result<IReadOnlyList<PlannedInvoice>> Plan(
        DeclarationPreparation preparation, InvoiceReadResult read, ExportInput input, IPdfCorrectionSession session, string name)
    {
        var invoices = read.Document.Invoices;
        var planner = new CorrectionPlanner(session.Measurer);
        var result = new List<PlannedInvoice>();
        var assigned = new HashSet<int>();
        foreach (var declaration in preparation.Declarations)
        {
            var group = Enumerable.Range(0, invoices.Count)
                .Where(index => declaration.InvoiceNumbers.Contains(invoices[index].Invoice.Number.Value, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (group.Count != declaration.InvoiceNumbers.Count || group.Any(index => !assigned.Add(index)))
            {
                return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.InvoicesNotAssignable, name);
            }

            var members = group.Select(index => invoices[index]).ToList();
            var declarationInput = input.ForDeclaration(declaration.InvoiceNumbers[0]);
            foreach (var index in group)
            {
                // What belongs to the whole declaration (gross mass with load carriers, packages) is written once, on the last invoice.
                var correctionInput = new CorrectionInput
                {
                    Packages = declarationInput.Packages,
                    Repacked = declarationInput.Repacked,
                    LoadCarriers = declarationInput.LoadCarriers ?? 0,
                    Converter = preparation.Check.Converter,
                    Global = read.Global,
                    WriteDeclarationTotals = index == group[^1],
                };
                var plan = planner.Plan(invoices[index], members, PagesOf(read.Text!, invoices, index), read.Tenant, read.Profile!, correctionInput);
                result.Add(new PlannedInvoice(index, declaration.GrossMass.Kilograms, plan, correctionInput, group));
            }
        }

        // An invoice of the document that no declaration names would be left uncorrected and undeclared.
        return assigned.Count == invoices.Count ? result : OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.InvoicesNotAssignable, name);
    }

    // An invoice owns the pages from the one it starts on up to the page before the next invoice starts.
    private static List<TextPage> PagesOf(DocumentText text, IReadOnlyList<ExtractedInvoice> invoices, int index)
    {
        var first = invoices[index].FirstPage;
        var next = index + 1 < invoices.Count ? invoices[index + 1].FirstPage : int.MaxValue;
        return [.. text.Pages.Where(page => page.Number >= first && page.Number < next)];
    }

    private static async Task<OperationError?> CompareReadAgainAsync(
        IPdfCorrectionSession session, byte[] corrected, InvoiceReadResult read, IReadOnlyList<PlannedInvoice> planned, ManualEntries manual, string name, CancellationToken cancellationToken)
    {
        var settings = InvoiceReadService.SettingsFor(read.Tenant, read.Global);
        var text = await session.ReadTextAsync(corrected, cancellationToken).ConfigureAwait(false);
        if (!text.IsSuccess)
        {
            return text.Error!;
        }

        var before = InvoiceExtractor.Extract(session.Text, read.Profile!, settings);
        var after = InvoiceExtractor.Extract(text.Value, read.Profile!, settings);
        if (!before.IsSuccess || !after.IsSuccess)
        {
            var failed = (!before.IsSuccess ? before.Error : after.Error)!;
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.CorrectedInvoiceDiffers, name, failed.MessageKey);
        }

        var findings = CorrectedInvoiceComparison.Compare(before.Value, after.Value, planned, manual);
        return findings.Count == 0
            ? null
            : OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.CorrectedInvoiceDiffers, name, string.Join(" ", findings.Take(5)));
    }
}

/// <summary>The corrected invoice file of an export.</summary>
/// <param name="Content">The bytes of the file; the original bytes if the invoices needed no correction.</param>
/// <param name="Issues">Findings of the planning (<c>COR…</c>); an entry that could not be planned is missing from the file.</param>
/// <param name="Kinds">What was corrected; empty if nothing was.</param>
/// <param name="Fonts">The fonts in which new text was set, see <see cref="CorrectedPdf.Fonts"/>; empty if no text was inserted.</param>
public sealed record CorrectedInvoice(byte[] Content, IReadOnlyList<ValidationIssue> Issues, IReadOnlyList<CorrectionKind> Kinds, IReadOnlyList<string> Fonts)
{
    /// <summary>Gets the places that change: removed text on the original, new text on the corrected file.</summary>
    public IReadOnlyList<CorrectionChange> Changes { get; init; } = [];
}
