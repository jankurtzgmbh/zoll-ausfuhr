using System.Globalization;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Currency;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Exports a document: checks the invoices, puts the declarations together, corrects the invoice file and writes both.
/// Nothing is written if an invoice lacks data, a finding of severity error remains, a warning has not been accepted on
/// purpose, a file does not conform to the target format, or the corrected invoice does not read as the declaration says;
/// the declaration files and the corrected invoice are written as one unit, so either all of them exist or none (the corrected
/// invoice is published first and the declaration files last).
/// Before writing, each declaration is entered in the export log of the tenant as begun; after writing as published (or as rolled
/// back if writing failed and every file was removed), so that an export interrupted in between is found open by the next export
/// of the invoice (EXP020/EXP021). Then the items of the invoices are remembered and an exit customs office typed in for a country
/// without settings is remembered for that country.
/// </summary>
/// <param name="checker">Reads and validates the document.</param>
/// <param name="serializer">Creates the file content.</param>
/// <param name="store">Writes the files.</param>
/// <param name="presentation">Proposes and checks the presentation date.</param>
/// <param name="time">The clock; the local time is part of the file name and of the log entries.</param>
/// <param name="log">The export log of the tenants.</param>
/// <param name="logContext">Who exports, for the log entries.</param>
/// <param name="memory">Remembers the items of the exported invoices.</param>
/// <param name="tenants">Stores the exit customs offices that are remembered.</param>
/// <param name="messages">Formats the accepted warnings for the export log.</param>
/// <param name="correction">Makes the corrected invoice file; without it only the declarations are written.</param>
public sealed class DeclarationExportService(
    InvoiceCheckService checker,
    IDeclarationSerializer serializer,
    IDeclarationFileStore store,
    PresentationDateService presentation,
    TimeProvider time,
    IExportLog log,
    ExportLogContext logContext,
    ItemMemoryService memory,
    ITenantRepository tenants,
    MessageCatalog messages,
    InvoiceCorrectionService? correction = null)
{
    /// <summary>Exports the declaration(s) of a document.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The outcome (with no files if the export is blocked by findings), or an error.</returns>
    /// <exception cref="ExportNotBegunException">An unexpected failure before anything was entered in the log or published.</exception>
    public async Task<Result<DeclarationExportOutcome>> ExportAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        var begun = false;
        try
        {
            return await ExportStepsAsync(tenantId, path, input, () => begun = true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!begun && exception is not OperationCanceledException)
        {
            throw new ExportNotBegunException(exception);
        }
    }

    private async Task<Result<DeclarationExportOutcome>> ExportStepsAsync(
        TenantId tenantId, string path, ExportInput input, Action begin, CancellationToken cancellationToken)
    {
        // From the check of the export log to the entry in it only one export of the tenant runs: two exports of the same invoice
        // cannot both find the log empty.
        var reserved = await log.ReserveAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!reserved.IsSuccess)
        {
            return reserved.Error!;
        }

        await using var reservation = reserved.Value;
        var prepared = await PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        if (preparation.Files.Count == 0)
        {
            // Released after a review that could be released: an error that is new since then is a change, too.
            return new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, [], preparation.WarningsUnconfirmed)
            {
                ReviewChanged = input.ReviewStamp is not null && !preparation.WarningsUnconfirmed,
            };
        }

        CorrectedInvoice? invoice = null;
        if (correction is not null)
        {
            var made = await correction.CorrectAsync(preparation, path, input, cancellationToken).ConfigureAwait(false);
            if (!made.IsSuccess)
            {
                return made.Error!;
            }

            invoice = made.Value;
            preparation = preparation with { BuildIssues = [.. preparation.BuildIssues, .. invoice.Issues] };
            if (invoice.Issues.Any(issue => issue.Severity == Severity.Warning) && !input.AcceptWarnings)
            {
                return new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, [], WarningsUnconfirmed: true);
            }
        }

        // Released after a review: what would be written now is compared with what the user saw, under the reservation of the log, so
        // that nothing can change between the comparison and the entry as begun. A difference writes nothing; the dialog shows the new state.
        if (input.ReviewStamp is { } reviewed
            && !string.Equals(reviewed, Stamp(preparation, invoice, preparation.Check.Check.Issues.Concat(preparation.BuildIssues)), StringComparison.Ordinal))
        {
            return new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, []) { ReviewChanged = true };
        }

        // Before any file is published, every declaration is entered as begun: if the program ends before the export is complete
        // (crash, power failure, the log cannot be written afterwards) the next export of the invoice finds it open and stops (EXP020).
        var operationId = Guid.NewGuid().ToString("N");
        begin();
        var started = await AppendAsync(preparation, input, string.Empty, invoice?.Fonts ?? [], ExportLogStatus.Started, operationId, cancellationToken).ConfigureAwait(false);
        if (started is not null)
        {
            return started;
        }

        var written = await WriteAsync(preparation, invoice, cancellationToken).ConfigureAwait(false);
        if (!written.IsSuccess)
        {
            // Every file was removed again: nothing was published, and the declarations are entered as rolled back. A file that could
            // not be removed may be a published declaration file, and a file that was already gone may have been imported: the export
            // stays open.
            if (written.Error!.MessageKey is not (ExportMessageKeys.RollbackFailed or ExportMessageKeys.RollbackFileGone))
            {
                var undone = await AppendAsync(preparation, input, string.Empty, invoice?.Fonts ?? [], ExportLogStatus.RolledBack, operationId, CancellationToken.None).ConfigureAwait(false);
                if (undone is not null)
                {
                    // Nothing was published, but the log still says "begun": the next export of the invoice will be stopped until it is cleared.
                    return OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.RolledBackNotLogged, messages.Format(written.Error!)) with { Detail = written.Error!.Detail };
                }
            }

            return written.Error!;
        }

        // The files are written and stay; what follows is reported, not undone, and no longer cancelled: a cancelled entry would leave a
        // complete export open.
        var files = written.Value;
        // The order is fixed by WriteAsync: the corrected invoice (if any), the archive copies, then the declaration files.
        var skip = invoice is null ? 0 : 1;
        var count = preparation.Files.Count;
        var outcome = new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, [.. files.Skip(skip + count)])
        {
            InvoiceFile = invoice is null ? null : files[0],
            ArchiveFiles = [.. files.Skip(skip).Take(count)],
            Corrections = invoice?.Kinds ?? [],
            EmbeddedFonts = invoice?.Fonts ?? [],
        };
        return await RecordAsync(outcome, preparation, input, invoice is null ? string.Empty : LastSegment(files[0]), operationId, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Corrects the invoice file of a document and writes only that file: the same check, declarations and correction as the export,
    /// but no declaration file, no entry in the export log, no learning of items or exit customs offices and no reservation of the log.
    /// It is for trying the correction on invoices that another program declares (parallel operation). The file is written to the
    /// invoice folder of the tenant under the name the export would use; an existing file is never overwritten.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="input">What the user confirmed; the export log is not consulted.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The outcome (nothing written if the document is blocked by findings), or an error.</returns>
    public async Task<Result<InvoiceCorrectionOutcome>> CorrectInvoiceAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        if (correction is null)
        {
            throw new InvalidOperationException("The correction of the invoice file is not available.");
        }

        // No log: the invoice may have been declared before; a given date is taken as it is (it only fixes the customs exchange rate).
        input = input with { CheckExportLog = false, CheckPresentationDate = false };
        var prepared = await PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        if (preparation.Declarations.Count == 0)
        {
            return new InvoiceCorrectionOutcome(preparation.Check, preparation.BuildIssues) { WarningsUnconfirmed = preparation.WarningsUnconfirmed };
        }

        var made = await correction.CorrectAsync(preparation, path, input, cancellationToken).ConfigureAwait(false);
        if (!made.IsSuccess)
        {
            return made.Error!;
        }

        var invoice = made.Value;
        var issues = preparation.BuildIssues.Concat(invoice.Issues).ToList();
        if (invoice.Issues.Any(issue => issue.Severity == Severity.Warning) && !input.AcceptWarnings)
        {
            return new InvoiceCorrectionOutcome(preparation.Check, issues) { WarningsUnconfirmed = true };
        }

        var tenant = preparation.Check.Read.Tenant;
        var first = preparation.Check.Read.Document.Invoices[0].Invoice.Number.Value;
        var file = new NewFile(tenant.Storage.InvoicesFolder, tenant.Id.Value, InvoiceFileName(tenant, first), invoice.Content, MakeNameUnique: true);
        var written = await store.SaveAllNewAsync([file], cancellationToken).ConfigureAwait(false);
        if (!written.IsSuccess)
        {
            return written.Error!;
        }

        return new InvoiceCorrectionOutcome(preparation.Check, issues)
        {
            InvoiceFile = written.Value[0],
            Corrections = invoice.Kinds,
            EmbeddedFonts = invoice.Fonts,
        };
    }

    /// <summary>
    /// Makes the corrected invoice file of a document as the export would write it, but only in memory: no declaration files, no log entry,
    /// no learning, no file. It is for showing the correction before the export. The file is made by the same code as for the export, so
    /// the bytes are the ones the export writes for the same input.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the invoice file.</param>
    /// <param name="input">What the user gave; the export log is not consulted and a given date is taken as it is.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The corrected file with its changes (nothing if the document is blocked by findings), or an error.</returns>
    public async Task<Result<CorrectionPreviewOutcome>> PreviewCorrectionAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        if (correction is null)
        {
            throw new InvalidOperationException("The correction of the invoice file is not available.");
        }

        input = input with { CheckExportLog = false, CheckPresentationDate = false };
        var prepared = await PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        if (preparation.Declarations.Count == 0)
        {
            return new CorrectionPreviewOutcome(preparation.Check, preparation.BuildIssues) { WarningsUnconfirmed = preparation.WarningsUnconfirmed };
        }

        var made = await correction.CorrectAsync(preparation, path, input, cancellationToken).ConfigureAwait(false);
        if (!made.IsSuccess)
        {
            return made.Error!;
        }

        var invoice = made.Value;
        return new CorrectionPreviewOutcome(preparation.Check, preparation.BuildIssues.Concat(invoice.Issues).ToList())
        {
            WarningsUnconfirmed = invoice.Issues.Any(issue => issue.Severity == Severity.Warning) && !input.AcceptWarnings,
            Content = invoice.Content,
            Corrections = invoice.Kinds,
            Changes = invoice.Changes,
            EmbeddedFonts = invoice.Fonts,
        };
    }

    /// <summary>
    /// Finds out what <see cref="ExportAsync"/> would do for the same input, writing nothing and holding no reservation of the export log:
    /// the same check, the same declarations, the same look at the export log (an earlier export of an invoice, <c>EXP013</c>, or an open one,
    /// <c>EXP020</c>) and the same planning of the correction. Warnings are listed, never a reason to stop: the export dialog asks for each one.
    /// The review carries the stamp of what the export would write (<see cref="ExportReview.Stamp"/>); an export released with it
    /// (<see cref="ExportInput.ReviewStamp"/>) writes only if it would write exactly that.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="input">What the user confirmed; <see cref="ExportInput.AcceptWarnings"/> is ignored here.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The review (without declarations if the document is blocked by findings), or an error.</returns>
    public async Task<Result<ExportReview>> ReviewAsync(
        TenantId tenantId, string path, ExportInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(input);
        input = input with { AcceptWarnings = true };
        var prepared = await PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        var issues = preparation.Check.Check.Issues.Concat(preparation.BuildIssues).ToList();
        if (preparation.Declarations.Count == 0)
        {
            return new ExportReview(preparation.Check, issues, preparation.Declarations);
        }

        if (correction is null)
        {
            return new ExportReview(preparation.Check, issues, preparation.Declarations) { Preferences = PreferencesOf(preparation), Stamp = Stamp(preparation, null, issues) };
        }

        var made = await correction.CorrectAsync(preparation, path, input, cancellationToken).ConfigureAwait(false);
        if (!made.IsSuccess)
        {
            return made.Error!;
        }

        var invoice = made.Value;
        List<ValidationIssue> all = [.. issues, .. invoice.Issues];
        return new ExportReview(preparation.Check, all, preparation.Declarations)
        {
            Corrections = invoice.Kinds,
            Preferences = PreferencesOf(preparation),
            Stamp = Stamp(preparation, invoice, all),
        };
    }

    // The preference of each declaration, by the same rule as the export log and the correction plan (country rule, or above the value limit).
    private static List<Domain.Tenants.PreferenceMode> PreferencesOf(DeclarationPreparation preparation)
    {
        var read = preparation.Check.Read;
        return [.. preparation.Declarations.Select(declaration =>
        {
            var members = read.Document.Invoices
                .Where(extracted => declaration.InvoiceNumbers.Contains(extracted.Invoice.Number.Value, StringComparer.OrdinalIgnoreCase))
                .ToList();
            var value = TotalsRules.OriginValueInEuro(new Declaration([], members), preparation.Check.Converter, read.Global);
            return PreferenceRules.Resolve(read.Tenant, declaration.Destination.Value, value).Mode;
        })];
    }

    private string Stamp(DeclarationPreparation preparation, CorrectedInvoice? invoice, IEnumerable<ValidationIssue> issues)
    {
        // Where the files go and how the invoice file is called: a tenant changed since the review must not redirect a released export.
        var tenant = preparation.Check.Read.Tenant;
        string[] targets =
        [
            .. new[] { tenant.Storage.DeclarationsFolder, tenant.Storage.InvoicesFolder, tenant.Storage.XmlArchiveFolder }
                .Select(folder => store.ResolveFolder(folder, tenant.Id.Value) ?? folder),
            InvoiceFileName(tenant, preparation.Check.Read.Document.Invoices[0].Invoice.Number.Value),
        ];
        return ExportStamp.Of(preparation.Files, invoice?.Content, preparation.Check.Converter, issues, targets, PreferencesOf(preparation));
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

        // The customs exchange rate is the one of the day the goods are presented (unless a day is given): the presentation date is
        // worked out as soon as the tenant is read and used again below.
        Result<(DateOnly Date, List<ValidationIssue> Issues)>? resolved = null;
        var checkedDocument = await checker.CheckAsync(
            tenantId,
            path,
            input.Manual,
            tenant =>
            {
                resolved = ResolvePresentationDate(tenant, input);
                return input.RateDay ?? (resolved.IsSuccess ? resolved.Value.Date : null);
            },
            cancellationToken).ConfigureAwait(false);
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
        if (input.OnlyDeclaration is { } only)
        {
            groups = [.. groups.Where(group => string.Equals(group[0].Number.Value, only, StringComparison.Ordinal))];
            if (groups.Count == 0)
            {
                return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayReferenceNotFound, only);
            }

            // The same number twice: which of the invoices is meant cannot be told (the check left the document whole for this case).
            if (groups.Count > 1)
            {
                return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayReferenceAmbiguous, only);
            }
        }

        if (groups.Count > 1 && (input.Packages is not null || input.LoadCarriers is not null || input.Freight is not null))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.InputForOneDeclaration);
        }

        // Values given per invoice name a declaration by its first invoice; any other number would be silently ignored.
        var unknown = input.PerInvoice.FirstOrDefault(entry => !groups.Any(group => string.Equals(group[0].Number.Value, entry.Invoice, StringComparison.Ordinal)));
        if (unknown is not null)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.EntryInvoiceUnknown, unknown.Invoice);
        }

        if (IsBlocked(report.Check))
        {
            return new DeclarationPreparation(report, [], []);
        }

        var dated = resolved ?? ResolvePresentationDate(tenant, input);
        if (!dated.IsSuccess)
        {
            return dated.Error!;
        }

        var (date, issues) = dated.Value;
        AddRateMonthNotice(report.Converter, issues);
        if (issues.Any(issue => issue.Severity == Severity.Error))
        {
            return new DeclarationPreparation(report, issues, []);
        }

        input = input with { PresentationDate = date };
        var declarations = new List<ExportDeclaration>();
        foreach (var group in groups)
        {
            var built = DeclarationBuilder.Build(group, tenant, report.Read.Global, input.ForDeclaration(group[0].Number.Value), report.Converter);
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

        if (input.CheckExportLog)
        {
            CheckArchiveFolder(tenant, issues);
            CheckImportFolder(tenant, issues);
            var known = await FindEarlierExportsAsync(tenant, declarations, issues, cancellationToken).ConfigureAwait(false);
            if (!known.IsSuccess)
            {
                return known.Error!;
            }

            // An open export of the same invoice (EXP020) stops here; accepting warnings does not lift it.
            if (issues.Any(issue => issue.Severity == Severity.Error))
            {
                return new DeclarationPreparation(report, issues, []);
            }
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

        return new DeclarationPreparation(report, issues, files) { Declarations = declarations };
    }

    // The rate of a month other than the month of the export (goods presented in the following month, or a day given by hand) is
    // shown, so that nobody is surprised by a rate that does not match the one on the customs page today.
    private void AddRateMonthNotice(EuroConverter converter, List<ValidationIssue> issues)
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        if (converter.Rates.Any() && (converter.ReferenceDay.Year, converter.ReferenceDay.Month) != (today.Year, today.Month))
        {
            issues.Add(ExportLogIssues.RateMonthDiffers.For("declaration.rateDay", converter.ReferenceDay, today));
        }
    }

    // An invoice number in the export log means the invoice was declared before: a warning, accepted on purpose or not at all.
    // An export of the invoice that began and never ended is an error: its declaration may be with the customs software or not.
    private async Task<Result> FindEarlierExportsAsync(
        Tenant tenant, List<ExportDeclaration> declarations, List<ValidationIssue> issues, CancellationToken cancellationToken)
    {
        var read = await log.ReadAsync(tenant.Id, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return ExportLogErrors.Unreadable(tenant.Id, read.Error!);
        }

        var known = ExportLogStates.Declarations(read.Value.Entries);
        var current = known.Select(declaration => declaration.Current).ToList();
        if (read.Value.Problems.Count > 0)
        {
            issues.Add(ExportLogIssues.LogIncomplete.For("declaration.invoiceNumbers", string.Join("; ", read.Value.Problems)));
        }

        foreach (var declaration in declarations)
        {
            foreach (var open in current.Where(entry => entry.Status == ExportLogStatus.Started && ExportLogStates.Names(entry, declaration.InvoiceNumbers)))
            {
                var presence = OpenExportService.Presence(store, open, tenant, logContext.Machine);
                var definition = presence switch
                {
                    FilePresence.Present => ExportLogIssues.ExportOpenFileWaiting,
                    FilePresence.Unknown => ExportLogIssues.ExportOpenFolderUnknown,
                    _ => ExportLogIssues.ExportOpen,
                };
                issues.Add(definition.For(
                    "declaration.invoiceNumbers", string.Join(", ", open.InvoiceNumbers), open.Timestamp.DateTime, open.User, open.FileName));
            }

            issues.AddRange(EarlierExports(declaration, known));
        }

        return Result.Success;
    }

    // One warning per earlier export, with the invoices it is about: a shipment may hold invoices of different exports and new ones. The time
    // of the export belongs to the identity of the warning (ExportStamp): another export since the review is another warning, also on the
    // same day by the same user. An export entered by hand as not in the customs software is named with that entry, because the entry may be
    // a mistake (decision 2026-12-27); an export that counts, or an open one (an error of its own), says more and goes first.
    private static IEnumerable<ValidationIssue> EarlierExports(ExportDeclaration declaration, IReadOnlyList<LoggedDeclaration> known) =>
        declaration.InvoiceNumbers
            .Select(number => (Number: number, Earlier: EarlierExport(number, known)))
            .Where(found => found.Earlier is not null)
            .GroupBy(found => found.Earlier!)
            .Select(export => EarlierExportIssue(string.Join(", ", export.Select(found => found.Number)), export.Key));

    private static LoggedDeclaration? EarlierExport(string number, IReadOnlyList<LoggedDeclaration> known)
    {
        var named = known.Where(entry => ExportLogStates.Names(entry.Current, [number])).ToList();
        return named.LastOrDefault(entry => ExportLogStates.CountsAsExported(entry.Current.Status))
            ?? (named.Exists(entry => entry.Current.Status == ExportLogStatus.Started)
                ? null
                : named.LastOrDefault(entry => entry.Current.Status == ExportLogStatus.ResolvedNotImported));
    }

    private static ValidationIssue EarlierExportIssue(string numbers, LoggedDeclaration earlier) =>
        earlier.Current.Status == ExportLogStatus.ResolvedNotImported
            ? ExportLogIssues.ExportedAndNotImported.For(
                "declaration.invoiceNumbers", numbers, earlier.Export.Timestamp.DateTime, earlier.Export.User, earlier.Current.Timestamp.DateTime, earlier.Current.User)
            : ExportLogIssues.AlreadyExported.For(
                "declaration.invoiceNumbers", numbers, earlier.Export.Timestamp.DateTime, earlier.Export.User);

    // Enters every declaration of the export in the log with the state; returns the first error, or null if all lines were written.
    // If a line of "started" cannot be written the export stops before anything is published; the lines already written are entered
    // as rolled back (if that fails too, the next export finds them open, which is the safe side).
    private async Task<OperationError?> AppendAsync(
        DeclarationPreparation preparation,
        ExportInput input,
        string invoiceFileName,
        IReadOnlyList<string> embeddedFonts,
        ExportLogStatus status,
        string operationId,
        CancellationToken cancellationToken)
    {
        var tenant = preparation.Check.Read.Tenant;
        var entries = LogEntries(preparation, input, invoiceFileName, embeddedFonts, status, operationId);
        for (var index = 0; index < entries.Count; index++)
        {
            var appended = await log.AppendAsync(tenant.Id, entries[index], cancellationToken).ConfigureAwait(false);
            if (!appended.IsSuccess)
            {
                if (status == ExportLogStatus.Started)
                {
                    foreach (var begun in entries.Take(index))
                    {
                        await log.AppendAsync(tenant.Id, begun with { Status = ExportLogStatus.RolledBack, Timestamp = time.GetLocalNow() }, cancellationToken).ConfigureAwait(false);
                    }
                }

                return OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LogNotStarted, tenant.Id.Value) with { Detail = appended.Error!.MessageKey };
            }
        }

        return null;
    }

    private List<ExportLogEntry> LogEntries(
        DeclarationPreparation preparation, ExportInput input, string invoiceFileName, IReadOnlyList<string> embeddedFonts, ExportLogStatus status, string operationId)
    {
        var tenant = preparation.Check.Read.Tenant;
        var warnings = input.AcceptWarnings
            ? preparation.Check.Check.Issues.Concat(preparation.BuildIssues).Where(issue => issue.Severity == Severity.Warning).ToList()
            : [];
        var invoices = preparation.Check.Read.Document.Invoices;
        var entries = new List<ExportLogEntry>();
        for (var index = 0; index < preparation.Declarations.Count; index++)
        {
            var declaration = preparation.Declarations[index];
            var accepted = AcceptedFor(declaration, invoices, warnings);
            var members = invoices.Where(extracted => declaration.InvoiceNumbers.Contains(extracted.Invoice.Number.Value, StringComparer.OrdinalIgnoreCase)).ToList();
            var entry = LogEntry(declaration, members, preparation.Files[index], tenant, preparation.Check.Read.Global, preparation.Check.Converter, accepted, invoiceFileName, embeddedFonts);
            entries.Add(entry with { Status = status, OperationId = operationId });
        }

        return entries;
    }

    private async Task<DeclarationExportOutcome> RecordAsync(
        DeclarationExportOutcome outcome, DeclarationPreparation preparation, ExportInput input, string invoiceFileName, string operationId, CancellationToken cancellationToken)
    {
        var tenant = preparation.Check.Read.Tenant;
        var errors = new List<OperationError>();
        var entries = LogEntries(preparation, input, invoiceFileName, outcome.EmbeddedFonts, ExportLogStatus.Published, operationId);
        for (var index = 0; index < entries.Count; index++)
        {
            // The archive copies are in the order of the declarations (see WriteAsync); their names are final only after writing.
            var entry = index < outcome.ArchiveFiles.Count ? entries[index] with { ArchiveFileName = LastSegment(outcome.ArchiveFiles[index]) } : entries[index];
            var appended = await log.AppendAsync(tenant.Id, entry, cancellationToken).ConfigureAwait(false);
            if (!appended.IsSuccess)
            {
                errors.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LogNotWritten, entry.FileName) with { Detail = appended.Error!.MessageKey });
            }
        }

        var forgotten = new List<OperationError>();
        LearnResult? items = null;
        var learned = await LearnSafelyAsync(() => memory.LearnAsync(tenant.Id, preparation.Check, cancellationToken)).ConfigureAwait(false);
        if (learned.IsSuccess)
        {
            items = learned.Value;
        }
        else
        {
            forgotten.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LearningFailed, "Artikelgedächtnis") with { Detail = learned.Error!.MessageKey });
        }

        var countries = await LearnSafelyAsync(() => LearnExitOfficesAsync(tenant.Id, preparation.Declarations, input, cancellationToken)).ConfigureAwait(false);
        if (!countries.IsSuccess)
        {
            forgotten.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LearningFailed, "Ausgangszollstelle") with { Detail = countries.Error!.MessageKey });
        }

        return outcome with
        {
            FollowUpErrors = errors,
            LearningErrors = forgotten,
            LearnedItems = items,
            LearnedExitCountries = countries.IsSuccess ? countries.Value : [],
        };
    }

    // The export is complete and recorded when something is learned: whatever goes wrong here is a note and must not make it look open.
    private static async Task<Result<T>> LearnSafelyAsync<T>(Func<Task<Result<T>>> learn)
    {
        try
        {
            return await learn().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Reported as a note (LearningErrors), see above.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return OperationError.Create(ErrorKind.StorageFailure, exception.GetType().Name);
        }
    }

    // A warning about an invoice belongs to the declaration of that invoice; a warning about the document or a declaration as a whole
    // (no invoice in its field) is entered for every declaration of the document.
    private List<ExportLogWarning> AcceptedFor(ExportDeclaration declaration, IReadOnlyList<Extraction.ExtractedInvoice> invoices, List<ValidationIssue> warnings)
    {
        return [.. warnings
            .Select(issue => new ExportLogWarning(issue.Code, InvoicesOf(issue, declaration, invoices), messages.Format(issue)))
            .Where(warning => warning.InvoiceNumbers.Count > 0)
            .DistinctBy(warning => (warning.Code, string.Join(',', warning.InvoiceNumbers), warning.Text))
            .OrderBy(warning => warning.Code, StringComparer.Ordinal)];
    }

    // The invoices of the declaration that a warning is about; none if it belongs to another declaration of the document.
    private static IReadOnlyList<string> InvoicesOf(ValidationIssue issue, ExportDeclaration declaration, IReadOnlyList<Extraction.ExtractedInvoice> invoices)
    {
        if (issue.Field.StartsWith("invoices[", StringComparison.Ordinal))
        {
            return [.. invoices
                .Where((_, index) => issue.Field.StartsWith(FormattableString.Invariant($"invoices[{index}]."), StringComparison.Ordinal))
                .Select(extracted => extracted.Invoice.Number.Value)
                .Where(number => declaration.InvoiceNumbers.Contains(number, StringComparer.OrdinalIgnoreCase))];
        }

        // "Exported before" names its invoices itself: a part of the shipment, or invoices of another declaration of the document.
        if ((issue.Code == ExportLogIssues.AlreadyExported.Code || issue.Code == ExportLogIssues.ExportedAndNotImported.Code) && issue.Arguments is [string named, ..])
        {
            var numbers = named.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            return [.. declaration.InvoiceNumbers.Where(number => numbers.Contains(number, StringComparer.OrdinalIgnoreCase))];
        }

        return declaration.InvoiceNumbers;
    }

    private ExportLogEntry LogEntry(
        ExportDeclaration declaration,
        IReadOnlyList<ExtractedInvoice> members,
        SerializedDeclaration file,
        Tenant tenant,
        GlobalSettings global,
        EuroConverter converter,
        IReadOnlyList<ExportLogWarning> accepted,
        string invoiceFileName,
        IReadOnlyList<string> embeddedFonts)
    {
        // The rate and its validity are part of the record: the value in euros can be reproduced later.
        var rates = members
            .SelectMany(member => CurrencyConversionService.CurrenciesOf(member.Invoice))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(converter.RateOf)
            .OfType<ExchangeRate>()
            .Select(rate => new ExportLogRate(rate.Currency, rate.UnitsPerEuro, rate.ValidFrom, rate.ValidTo))
            .ToList();
        return new ExportLogEntry
        {
            Timestamp = time.GetLocalNow(),
            User = logContext.User,
            Machine = logContext.Machine,
            ApplicationVersion = logContext.ApplicationVersion,
            InvoiceNumbers = declaration.InvoiceNumbers,
            DeliveryNoteReference = declaration.DeliveryNoteReference,
            Destination = declaration.Destination.Value,
            Value = declaration.InvoiceValue.Amount,
            Currency = declaration.InvoiceValue.Currency,
            GrossMassKilograms = declaration.GrossMass.Kilograms,
            // The mode in effect: above the value threshold of the originating goods the configured mode of the country applies (REX or EUR.1).
            PreferenceMode = PreferenceRules.Resolve(
                tenant, declaration.Destination.Value, TotalsRules.OriginValueInEuro(new Declaration([], members), converter, global)).Mode.ToString(),
            FileName = file.FileName,
            InvoiceFileName = invoiceFileName,
            DeclarationFolder = store.ResolveFolder(tenant.Storage.DeclarationsFolder, tenant.Id.Value) ?? string.Empty,
            InvoiceFolder = store.ResolveFolder(tenant.Storage.InvoicesFolder, tenant.Id.Value) ?? string.Empty,
            ArchiveFolder = store.ResolveFolder(ArchiveFolder(tenant), tenant.Id.Value) ?? string.Empty,
            EmbeddedFonts = embeddedFonts,
            RateDay = rates.Count == 0 ? null : converter.ReferenceDay,
            Rates = rates,
            AcceptedWarnings = [.. accepted.Select(warning => warning.Code).Distinct(StringComparer.Ordinal)],
            AcceptedWarningDetails = accepted,
        };
    }

    // An exit customs office typed in for a destination that has none yet is the answer for that country from now on (as in the
    // previous solution). A country that has an office configured is never changed this way: the entry is then a one-time exception.
    private async Task<Result<IReadOnlyList<string>>> LearnExitOfficesAsync(
        TenantId tenantId, IReadOnlyList<ExportDeclaration> declarations, ExportInput input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.ExitCustomsOffice))
        {
            return Array.Empty<string>();
        }

        var loaded = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        var tenant = loaded.Value.Value;
        var destinations = tenant.DestinationCountries.ToList();
        var learned = new List<string>();
        foreach (var declaration in declarations)
        {
            var country = declaration.Destination.Value;
            var index = destinations.FindIndex(entry => string.Equals(entry.Country, country, StringComparison.OrdinalIgnoreCase));
            if (index >= 0 && !string.IsNullOrWhiteSpace(destinations[index].ExitCustomsOffice))
            {
                continue;
            }

            var office = declaration.ExitCustomsOffice.Value;
            if (index >= 0)
            {
                destinations[index] = destinations[index] with { ExitCustomsOffice = office };
            }
            else
            {
                destinations.Add(new DestinationCountry { Country = country, ExitCustomsOffice = office, TransportMode = PartyReader.DefaultTransportMode });
            }

            learned.Add(country);
        }

        if (learned.Count == 0)
        {
            return Array.Empty<string>();
        }

        var saved = await tenants.SaveAsync(tenant with { DestinationCountries = destinations }, loaded.Value.Revision, cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess ? learned : saved.Error!;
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

    // The declaration files and the corrected invoice are one unit: all are prepared on disk first and only then given their names.
    private async Task<Result<IReadOnlyList<string>>> WriteAsync(DeclarationPreparation preparation, CorrectedInvoice? invoice, CancellationToken cancellationToken)
    {
        var tenant = preparation.Check.Read.Tenant;

        // The order is the order of publishing: the corrected invoice first, the declaration file (what the customs software picks
        // up) last. If something fails in between, no declaration exists for an invoice that was not written.
        var files = new List<NewFile>();
        var first = preparation.Check.Read.Document.Invoices[0].Invoice.Number.Value;
        var invoiceName = InvoiceFileName(tenant, first);

        // The copy of each declaration file carries the name of the invoice file, with the ending .xml: the customs software removes
        // its file after the import, and the pair invoice + declaration is what a reference case for the replay needs. The invoice
        // file (if written) decides the final name; without it the name is the one the export would give.
        if (invoice is not null)
        {
            files.Add(new NewFile(tenant.Storage.InvoicesFolder, tenant.Id.Value, invoiceName, invoice.Content, MakeNameUnique: true));
        }

        var archiveFolder = ArchiveFolder(tenant);
        // The Application layer does not use System.IO: the name ends with .pdf by construction (InvoiceFileName).
        var stem = invoiceName[..^".pdf".Length];
        var several = preparation.Files.Count > 1;
        for (var index = 0; index < preparation.Files.Count; index++)
        {
            // One declaration per invoice: the copies are numbered by declaration (_Anmeldung01, …), a number of their own that cannot
            // meet the _2, _3, … of a repeated export of the invoice file.
            var suffix = several ? string.Create(CultureInfo.InvariantCulture, $"_Anmeldung{index + 1:00}") : string.Empty;
            files.Add(invoice is not null
                ? new NewFile(archiveFolder, tenant.Id.Value, stem + ".xml", preparation.Files[index].Content, NameFollows: 0, NameSuffix: suffix)
                : new NewFile(archiveFolder, tenant.Id.Value, stem + suffix + ".xml", preparation.Files[index].Content, MakeNameUnique: true));
        }

        files.AddRange(preparation.Files.Select(file => new NewFile(tenant.Storage.DeclarationsFolder, tenant.Id.Value, file.FileName, file.Content, PickedUp: true)));

        return await store.SaveAllNewAsync(files, cancellationToken).ConfigureAwait(false);
    }

    // Without a folder of their own the archive copies lie beside the corrected invoices.
    private static string ArchiveFolder(Tenant tenant) =>
        tenant.Storage.XmlArchiveFolder.Length > 0 ? tenant.Storage.XmlArchiveFolder : tenant.Storage.InvoicesFolder;

    // A copy in the folder the customs software reads would be imported as a second declaration. Other paths to the same folder (a drive
    // letter and the share behind it) are found when the files are written, see IDeclarationFileStore.SaveAllNewAsync.
    private void CheckArchiveFolder(Tenant tenant, List<ValidationIssue> issues)
    {
        var archive = store.ResolveFolder(ArchiveFolder(tenant), tenant.Id.Value)?.TrimEnd('/', '\\');
        var output = store.ResolveFolder(tenant.Storage.DeclarationsFolder, tenant.Id.Value)?.TrimEnd('/', '\\');
        if (archive is not null && string.Equals(archive, output, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(ExportLogIssues.ArchiveInOutputFolder.For("tenant.storage.xmlArchive", archive));
        }
    }

    // Found before anything is entered in the log. A folder that is no full path is left to the writing, which names it as such.
    private void CheckImportFolder(Tenant tenant, List<ValidationIssue> issues)
    {
        if (store.ResolveFolder(tenant.Storage.DeclarationsFolder, tenant.Id.Value) is { } folder
            && !store.HasFolder(tenant.Storage.DeclarationsFolder, tenant.Id.Value))
        {
            issues.Add(ExportLogIssues.ImportFolderMissing.For("tenant.storage.declarations", folder));
        }
    }

    internal static string LastSegment(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];

    // The name of the corrected invoice follows the pattern of the tenant; a document of several invoices carries the number of the first.
    private static string InvoiceFileName(Tenant tenant, string invoiceNumber)
    {
        var name = tenant.Storage.InvoiceFileNamePattern.Replace("{InvoiceNo}", FileNames.Safe(invoiceNumber), StringComparison.Ordinal) + ".pdf";
        return FileNames.AvoidDeviceName(name);
    }
}
