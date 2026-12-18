using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Exports the declaration(s) of a document: checks the invoices, puts the declarations together and writes the files.
/// Nothing is written if an invoice lacks data, a finding of severity error remains, or a file does not conform to the
/// target format; if writing fails halfway, the files already written are removed.
/// </summary>
/// <param name="checker">Reads and validates the document.</param>
/// <param name="serializer">Creates the file content.</param>
/// <param name="store">Writes the files.</param>
/// <param name="folders">Where the placeholders of the output folder point.</param>
/// <param name="time">The clock; the local time is part of the file name.</param>
public sealed class DeclarationExportService(
    InvoiceCheckService checker,
    IDeclarationSerializer serializer,
    IDeclarationFileStore store,
    ExportFolderOptions folders,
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
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        var checkedDocument = await checker.CheckAsync(tenantId, path, cancellationToken).ConfigureAwait(false);
        if (!checkedDocument.IsSuccess)
        {
            return checkedDocument.Error!;
        }

        var report = checkedDocument.Value;
        if (IsBlocked(report.Check))
        {
            return new DeclarationExportOutcome(report, [], []);
        }

        var tenant = report.Read.Tenant;
        var invoices = report.Read.Document.Invoices.Select(extracted => extracted.Invoice).ToList();
        var groups = tenant.Rules.ShipmentDeclaration == ShipmentDeclarationMode.OneDeclarationPerInvoice
            ? invoices.Select(invoice => (IReadOnlyList<Domain.Invoices.Invoice>)[invoice]).ToList()
            : [invoices];
        if (groups.Count > 1 && (input.Packages is not null || input.LoadCarriers != 0))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.InputForOneDeclaration);
        }

        var issues = new List<ValidationIssue>();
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
            return new DeclarationExportOutcome(report, issues, []);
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

        var written = await WriteAsync(tenant, files, cancellationToken).ConfigureAwait(false);
        return written.IsSuccess ? new DeclarationExportOutcome(report, issues, written.Value) : written.Error!;
    }

    // The same rule as "invoice check": a skipped invoice (EXT002) has no status of its own, so the findings count as well.
    private static bool IsBlocked(InvoiceCheckResult check) =>
        check.Statuses.Contains(InvoiceStatus.DataMissing) || check.Issues.Any(issue => issue.Severity == Severity.Error);

    private async Task<Result<IReadOnlyList<string>>> WriteAsync(Tenant tenant, List<SerializedDeclaration> files, CancellationToken cancellationToken)
    {
        var folder = ResolveFolder(tenant);
        if (folder is null)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FolderInvalid, tenant.Storage.DeclarationsFolder);
        }

        var written = new List<string>();
        foreach (var file in files)
        {
            var saved = await store.SaveNewAsync(folder, file.FileName, file.Content, cancellationToken).ConfigureAwait(false);
            if (!saved.IsSuccess)
            {
                written.ForEach(store.Remove);
                return saved.Error!;
            }

            written.Add(saved.Value);
        }

        return written;
    }

    /// <summary>Resolves <c>%DOCUMENTS%</c> and <c>%TENANT%</c>; a relative result is not accepted because it would depend on the working folder.</summary>
    private string? ResolveFolder(Tenant tenant)
    {
        var pattern = tenant.Storage.DeclarationsFolder;
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return null;
        }

        var folder = pattern
            .Replace("%DOCUMENTS%", folders.DocumentsFolder, StringComparison.OrdinalIgnoreCase)
            .Replace("%TENANT%", tenant.Id.Value, StringComparison.OrdinalIgnoreCase);
        return Path.IsPathFullyQualified(folder) ? folder : null;
    }
}
