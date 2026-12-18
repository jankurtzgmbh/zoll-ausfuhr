using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Exports the declaration(s) of a document: checks the invoices, puts the declarations together and writes the files.
/// Nothing is written if an invoice lacks data, a finding of severity error remains, a warning has not been accepted on
/// purpose, or a file does not conform to the target format; if writing fails halfway, the files already written are removed.
/// </summary>
/// <param name="checker">Reads and validates the document.</param>
/// <param name="serializer">Creates the file content.</param>
/// <param name="store">Writes the files.</param>
/// <param name="presentation">Proposes and checks the presentation date.</param>
/// <param name="time">The clock; the local time is part of the file name.</param>
public sealed class DeclarationExportService(
    InvoiceCheckService checker,
    IDeclarationSerializer serializer,
    IDeclarationFileStore store,
    PresentationDateService presentation,
    TimeProvider time)
{
    /// <summary>Exports the declaration(s) of a document.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The outcome (with no files if the export is blocked by findings), or an error.</returns>
    public async Task<Result<DeclarationExportOutcome>> ExportAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        if (preparation.Files.Count == 0)
        {
            return new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, [], preparation.WarningsUnconfirmed);
        }

        var written = await WriteAsync(preparation.Check.Read.Tenant, [.. preparation.Files], cancellationToken).ConfigureAwait(false);
        return written.IsSuccess ? new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, written.Value) : written.Error!;
    }

    /// <summary>
    /// Checks a document and creates the files of its declaration(s) without writing them. The files are empty if an invoice lacks
    /// data, a finding of severity error remains, or the declarations cannot be put together.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The check, the findings and the files, or an error.</returns>
    public async Task<Result<DeclarationPreparation>> PrepareAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        var checkedDocument = await checker.CheckAsync(tenantId, path, input.Manual, cancellationToken).ConfigureAwait(false);
        if (!checkedDocument.IsSuccess)
        {
            return checkedDocument.Error!;
        }

        var report = checkedDocument.Value;
        var tenant = report.Read.Tenant;
        var invoices = report.Read.Document.Invoices.Select(extracted => extracted.Invoice).ToList();
        var groups = tenant.Rules.ShipmentDeclaration == ShipmentDeclarationMode.OneDeclarationPerInvoice
            ? invoices.Select(invoice => (IReadOnlyList<Domain.Invoices.Invoice>)[invoice]).ToList()
            : [invoices];
        if (groups.Count > 1 && (input.Packages is not null || input.LoadCarriers != 0))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.InputForOneDeclaration);
        }

        if (IsBlocked(report.Check))
        {
            return new DeclarationPreparation(report, [], []);
        }

        var dated = ResolvePresentationDate(tenant, input);
        if (!dated.IsSuccess)
        {
            return dated.Error!;
        }

        var (date, issues) = dated.Value;
        if (issues.Any(issue => issue.Severity == Severity.Error))
        {
            return new DeclarationPreparation(report, issues, []);
        }

        input = input with { PresentationDate = date };
        var declarations = new List<ExportDeclaration>();
        foreach (var group in groups)
        {
            var built = DeclarationBuilder.Build(group, tenant, report.Read.Global, input);
            issues.AddRange(built.Issues);
            if (built.Declaration is not null)
            {
                declarations.Add(built.Declaration);
            }
        }

        if (declarations.Count != groups.Count)
        {
            return new DeclarationPreparation(report, issues, []);
        }

        // A warning needs a decision: the declaration is complete, but the user has to accept what is doubtful on purpose.
        var warned = report.Check.Issues.Concat(issues).Any(issue => issue.Severity == Severity.Warning);
        if (warned && !input.AcceptWarnings)
        {
            return new DeclarationPreparation(report, issues, [], WarningsUnconfirmed: true);
        }

        var files = new List<SerializedDeclaration>();
        var createdAt = time.GetLocalNow().DateTime;
        foreach (var declaration in declarations)
        {
            var serialized = serializer.Serialize(declaration, createdAt);
            if (!serialized.IsSuccess)
            {
                return serialized.Error!;
            }

            files.Add(serialized.Value);
        }

        return new DeclarationPreparation(report, issues, files);
    }

    // The same rule as "invoice check": a skipped invoice (EXT002) has no status of its own, so the findings count as well.
    private static bool IsBlocked(InvoiceCheckResult check) =>
        check.Statuses.Contains(InvoiceStatus.DataMissing) || check.Issues.Any(issue => issue.Severity == Severity.Error);

    // Without a date the next working day is proposed from the current time; a date given by the user is checked
    // (in the past: error; no working day or far ahead: warning). Without a goods location the builder reports the missing location.
    private Result<(DateOnly Date, List<ValidationIssue> Issues)> ResolvePresentationDate(Tenant tenant, ExportInput input)
    {
        var location = PartyReader.SelectLocation(tenant, input);
        if (location is null)
        {
            return (input.PresentationDate ?? DateOnly.FromDateTime(time.GetLocalNow().DateTime), []);
        }

        // A replay recreates the file of an earlier day; the date was valid then.
        if (!input.CheckPresentationDate && input.PresentationDate is { } fixedDate)
        {
            return (fixedDate, []);
        }

        if (input.PresentationDate is null)
        {
            var proposed = presentation.Propose(tenant, location);
            return proposed.IsSuccess ? (proposed.Value, []) : proposed.Error!;
        }

        var checkedDate = presentation.Validate(input.PresentationDate.Value, tenant, location);
        return checkedDate.IsSuccess ? (input.PresentationDate.Value, [.. checkedDate.Value]) : checkedDate.Error!;
    }

    private async Task<Result<IReadOnlyList<string>>> WriteAsync(Tenant tenant, List<SerializedDeclaration> files, CancellationToken cancellationToken)
    {
        var written = new List<string>();
        foreach (var file in files)
        {
            var saved = await store
                .SaveNewAsync(tenant.Storage.DeclarationsFolder, tenant.Id.Value, file.FileName, file.Content, cancellationToken).ConfigureAwait(false);
            if (!saved.IsSuccess)
            {
                written.ForEach(store.Remove);
                return saved.Error!;
            }

            written.Add(saved.Value);
        }

        return written;
    }
}
