using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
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
/// the declaration files and the corrected invoice are written as one unit, so either all of them exist or none.
/// After writing, each declaration is entered in the export log of the tenant, the items of the invoices are remembered and an
/// exit customs office typed in for a country without settings is remembered for that country.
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
    InvoiceCorrectionService? correction = null)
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

        var written = await WriteAsync(preparation, invoice, cancellationToken).ConfigureAwait(false);
        if (!written.IsSuccess)
        {
            return written.Error!;
        }

        // The files are written and stay; what follows is reported, not undone.
        var files = written.Value;
        var outcome = new DeclarationExportOutcome(preparation.Check, preparation.BuildIssues, [.. files.Take(preparation.Files.Count)])
        {
            InvoiceFile = invoice is null ? null : files[^1],
            Corrections = invoice?.Kinds ?? [],
            EmbeddedFonts = invoice?.Fonts ?? [],
        };
        return await RecordAsync(outcome, preparation, input, invoice is null ? string.Empty : LastSegment(files[^1]), cancellationToken).ConfigureAwait(false);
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
        var checkedDocument = await checker.CheckAsync(tenantId, path, input.Manual, input.RateDay, cancellationToken).ConfigureAwait(false);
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
        if (groups.Count > 1 && (input.Packages is not null || input.LoadCarriers is not null))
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
            var built = DeclarationBuilder.Build(group, tenant, report.Read.Global, input, report.Converter);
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
            var known = await FindEarlierExportsAsync(tenant.Id, declarations, issues, cancellationToken).ConfigureAwait(false);
            if (!known.IsSuccess)
            {
                return known.Error!;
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

    // An invoice number in the export log means the invoice was declared before: a warning, accepted on purpose or not at all.
    private async Task<Result> FindEarlierExportsAsync(
        TenantId tenant, List<ExportDeclaration> declarations, List<ValidationIssue> issues, CancellationToken cancellationToken)
    {
        var entries = await log.ReadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!entries.IsSuccess)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.LogUnreadable, tenant.Value) with { Detail = entries.Error!.MessageKey };
        }

        foreach (var declaration in declarations)
        {
            var earlier = entries.Value.LastOrDefault(entry =>
                entry.InvoiceNumbers.Any(number => declaration.InvoiceNumbers.Contains(number, StringComparer.OrdinalIgnoreCase)));
            if (earlier is not null)
            {
                issues.Add(ExportLogIssues.AlreadyExported.For(
                    "declaration.invoiceNumbers", string.Join(", ", declaration.InvoiceNumbers), DateOnly.FromDateTime(earlier.Timestamp.DateTime), earlier.User));
            }
        }

        return Result.Success;
    }

    private async Task<DeclarationExportOutcome> RecordAsync(
        DeclarationExportOutcome outcome, DeclarationPreparation preparation, ExportInput input, string invoiceFileName, CancellationToken cancellationToken)
    {
        var tenant = preparation.Check.Read.Tenant;
        var errors = new List<OperationError>();
        var warnings = input.AcceptWarnings
            ? preparation.Check.Check.Issues.Concat(preparation.BuildIssues).Where(issue => issue.Severity == Severity.Warning).ToList()
            : [];
        var invoices = preparation.Check.Read.Document.Invoices;
        for (var index = 0; index < preparation.Declarations.Count; index++)
        {
            var declaration = preparation.Declarations[index];
            var accepted = AcceptedFor(declaration, invoices, warnings);
            var members = invoices.Where(extracted => declaration.InvoiceNumbers.Contains(extracted.Invoice.Number.Value, StringComparer.OrdinalIgnoreCase)).ToList();
            var entry = LogEntry(declaration, members, preparation.Files[index], tenant, preparation.Check.Read.Global, preparation.Check.Converter, accepted, invoiceFileName, outcome.EmbeddedFonts);
            var appended = await log.AppendAsync(tenant.Id, entry, cancellationToken).ConfigureAwait(false);
            if (!appended.IsSuccess)
            {
                errors.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LogNotWritten, entry.FileName) with { Detail = appended.Error!.MessageKey });
            }
        }

        LearnResult? items = null;
        var learned = await memory.LearnAsync(tenant.Id, preparation.Check, cancellationToken).ConfigureAwait(false);
        if (learned.IsSuccess)
        {
            items = learned.Value;
        }
        else
        {
            errors.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LearningFailed, "Artikelgedächtnis") with { Detail = learned.Error!.MessageKey });
        }

        var countries = await LearnExitOfficesAsync(tenant.Id, preparation.Declarations, input, cancellationToken).ConfigureAwait(false);
        if (!countries.IsSuccess)
        {
            errors.Add(OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.LearningFailed, "Ausgangszollstelle") with { Detail = countries.Error!.MessageKey });
        }

        return outcome with
        {
            FollowUpErrors = errors,
            LearnedItems = items,
            LearnedExitCountries = countries.IsSuccess ? countries.Value : [],
        };
    }

    // A warning about an invoice belongs to the declaration of that invoice; a warning about the document or a declaration as a whole
    // (no invoice in its field) is entered for every declaration of the document.
    private static List<string> AcceptedFor(ExportDeclaration declaration, IReadOnlyList<Extraction.ExtractedInvoice> invoices, List<ValidationIssue> warnings)
    {
        var own = Enumerable.Range(0, invoices.Count)
            .Where(index => declaration.InvoiceNumbers.Contains(invoices[index].Invoice.Number.Value, StringComparer.OrdinalIgnoreCase))
            .Select(index => FormattableString.Invariant($"invoices[{index}]."))
            .ToList();
        return [.. warnings
            .Where(issue => !issue.Field.StartsWith("invoices[", StringComparison.Ordinal) || own.Any(prefix => issue.Field.StartsWith(prefix, StringComparison.Ordinal)))
            .Select(issue => issue.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private ExportLogEntry LogEntry(
        ExportDeclaration declaration,
        IReadOnlyList<ExtractedInvoice> members,
        SerializedDeclaration file,
        Tenant tenant,
        GlobalSettings global,
        EuroConverter converter,
        IReadOnlyList<string> accepted,
        string invoiceFileName,
        IReadOnlyList<string> embeddedFonts) => new()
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
            EmbeddedFonts = embeddedFonts,
            AcceptedWarnings = accepted,
        };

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
        var files = preparation.Files
            .Select(file => new NewFile(tenant.Storage.DeclarationsFolder, tenant.Id.Value, file.FileName, file.Content))
            .ToList();
        if (invoice is not null)
        {
            var first = preparation.Check.Read.Document.Invoices[0].Invoice.Number.Value;
            files.Add(new NewFile(tenant.Storage.InvoicesFolder, tenant.Id.Value, InvoiceFileName(tenant, first), invoice.Content, MakeNameUnique: true));
        }

        return await store.SaveAllNewAsync(files, cancellationToken).ConfigureAwait(false);
    }

    internal static string LastSegment(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];

    // The name of the corrected invoice follows the pattern of the tenant; a document of several invoices carries the number of the first.
    private static string InvoiceFileName(Tenant tenant, string invoiceNumber)
    {
        var safe = string.Concat(invoiceNumber.Select(character => char.IsControl(character) || "\\/:*?\"<>|".Contains(character, StringComparison.Ordinal) ? '_' : character));
        return tenant.Storage.InvoiceFileNamePattern.Replace("{InvoiceNo}", safe, StringComparison.Ordinal) + ".pdf";
    }
}
