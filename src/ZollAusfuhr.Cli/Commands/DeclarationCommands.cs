using System.Globalization;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Implements the <c>declaration</c> commands. Returns exit codes; writes German text.</summary>
internal sealed class DeclarationCommands(DeclarationExportService service, OpenExportService openExports, MessageCatalog messages, CliConsole console)
{
    public async Task<int> ExportAsync(string path, string tenant, ExportOptions options, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var (input, exitCode) = await ReadInputAsync(options).ConfigureAwait(false);
        if (input is null)
        {
            return exitCode;
        }

        var result = await service.ExportAsync(tenantId.Value, path, input, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);

            // Files that could not be removed after a failed write may include a published declaration file: the export stays open.
            if (result.Error!.MessageKey is ExportMessageKeys.RollbackFailed or ExportMessageKeys.RollbackFileGone)
            {
                await ErrorAsync(CliText.Get("Output_ExportDoNotRepeat")).ConfigureAwait(false);
                return ExitCodes.PublishedIncomplete;
            }

            return ExitCodes.ValidationErrors;
        }

        var outcome = result.Value;
        foreach (var issue in outcome.Check.Check.Issues.Concat(outcome.BuildIssues).OrderByDescending(issue => issue.Severity))
        {
            await OutAsync(CliText.Format(
                "Output_IssueLine", InvoiceCommands.SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue))).ConfigureAwait(false);
        }

        if (!outcome.Exported)
        {
            await ErrorAsync(CliText.Get(outcome.WarningsUnconfirmed ? "Output_ExportWarnings" : "Output_ExportBlocked")).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        foreach (var file in outcome.Files)
        {
            await OutAsync(CliText.Format("Output_ExportWritten", file)).ConfigureAwait(false);
        }

        if (outcome.InvoiceFile is { } invoiceFile)
        {
            await OutAsync(CliText.Format("Output_InvoiceWritten", invoiceFile)).ConfigureAwait(false);
        }

        foreach (var archived in outcome.ArchiveFiles)
        {
            await OutAsync(CliText.Format("Output_ExportArchived", archived)).ConfigureAwait(false);
        }

        if (outcome.LearnedItems is { } learned)
        {
            await OutAsync(CliText.Format("Output_MemoryLearned", learned.Added, learned.Updated, learned.Unchanged, learned.Skipped)).ConfigureAwait(false);
        }

        foreach (var country in outcome.LearnedExitCountries)
        {
            await OutAsync(CliText.Format("Output_ExitOfficeLearned", country)).ConfigureAwait(false);
        }

        // Nothing learned: a note only, the export is complete and recorded.
        foreach (var note in outcome.LearningErrors)
        {
            await ErrorAsync(messages.Format(note)).ConfigureAwait(false);
        }

        // The files are published, but the log is not up to date: say so, and that the export must not be repeated.
        foreach (var error in outcome.FollowUpErrors)
        {
            await ErrorAsync(CliText.Format("Output_ExportFollowUp", messages.Format(error))).ConfigureAwait(false);
        }

        if (outcome.FollowUpErrors.Count == 0)
        {
            return ExitCodes.Ok;
        }

        await ErrorAsync(CliText.Get("Output_ExportDoNotRepeat")).ConfigureAwait(false);
        return ExitCodes.PublishedIncomplete;
    }

    /// <summary>
    /// Without an invoice number lists the open exports of the tenant; with one clears them, saying whether the customs software has
    /// the declaration (exactly one of <paramref name="imported"/> and <paramref name="notImported"/>).
    /// </summary>
    public async Task<int> ResolveAsync(string tenant, string? invoice, bool imported, bool notImported, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        if (string.IsNullOrWhiteSpace(invoice))
        {
            if (imported || notImported)
            {
                await ErrorAsync(CliText.Get("Error_ResolveNeedsInvoice")).ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            var listed = await openExports.ListAsync(tenantId.Value, cancellationToken).ConfigureAwait(false);
            if (!listed.IsSuccess)
            {
                await ErrorAsync(messages.Format(listed.Error!)).ConfigureAwait(false);
                return ExitCodes.ValidationErrors;
            }

            foreach (var problem in listed.Value.Problems)
            {
                await ErrorAsync(messages.Format(ExportLogIssues.LogIncomplete.For("declaration.invoiceNumbers", problem))).ConfigureAwait(false);
            }

            if (listed.Value.Exports.Count == 0)
            {
                await OutAsync(CliText.Get("Output_NoOpenExports")).ConfigureAwait(false);
            }

            foreach (var open in listed.Value.Exports)
            {
                var entry = open.Entry;
                await OutAsync(CliText.Format(
                    open.Presence switch
                    {
                        FilePresence.Present => "Output_OpenExportWaiting",
                        FilePresence.Unknown => open.ForeignServer is null ? "Output_OpenExportUnknown" : "Output_OpenExportForeignServer",
                        _ => "Output_OpenExport",
                    },
                    string.Join(", ", entry.InvoiceNumbers),
                    entry.Timestamp.DateTime,
                    entry.User,
                    entry.FileName)).ConfigureAwait(false);
            }

            return ExitCodes.Ok;
        }

        if (imported == notImported)
        {
            await ErrorAsync(CliText.Get("Error_ResolveNeedsAnswer")).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var result = await openExports.ResolveAsync(tenantId.Value, invoice, imported, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        foreach (var entry in result.Value)
        {
            await OutAsync(CliText.Format(imported ? "Output_ResolvedImported" : "Output_ResolvedNotImported", string.Join(", ", entry.InvoiceNumbers), entry.FileName)).ConfigureAwait(false);
        }

        return ExitCodes.Ok;
    }

    /// <summary>Corrects the invoice file only: no declaration file, no export log entry, no learning.</summary>
    public async Task<int> CorrectAsync(string path, string tenant, ExportOptions options, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var (input, exitCode) = await ReadInputAsync(options).ConfigureAwait(false);
        if (input is null)
        {
            return exitCode;
        }

        var result = await service.CorrectInvoiceAsync(tenantId.Value, path, input, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        var outcome = result.Value;
        foreach (var issue in outcome.Check.Check.Issues.Concat(outcome.Issues).OrderByDescending(issue => issue.Severity))
        {
            await OutAsync(CliText.Format(
                "Output_IssueLine", InvoiceCommands.SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue))).ConfigureAwait(false);
        }

        if (!outcome.Written)
        {
            await ErrorAsync(CliText.Get(outcome.WarningsUnconfirmed ? "Output_CorrectWarnings" : "Output_CorrectBlocked")).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        await OutAsync(CliText.Format("Output_InvoiceWritten", outcome.InvoiceFile!)).ConfigureAwait(false);
        if (outcome.Corrections.Count == 0)
        {
            await OutAsync(CliText.Get("Output_CorrectUnchanged")).ConfigureAwait(false);
        }

        return ExitCodes.Ok;
    }

    // Reads what the user typed into the input of the export; an error is written and its exit code returned.
    private async Task<(ExportInput? Input, int ExitCode)> ReadInputAsync(ExportOptions options)
    {
        // Without --date the service proposes the next working day (cut-off time, holidays); a date given is checked there.
        DateOnly? date = null;
        if (options.Date is not null)
        {
            if (!DateOnly.TryParseExact(options.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                await ErrorAsync(CliText.Format("Error_DateInvalid", options.Date)).ConfigureAwait(false);
                return (null, ExitCodes.Usage);
            }

            date = parsed;
        }

        DateOnly? rateDay = null;
        if (options.RateDay is not null)
        {
            if (!DateOnly.TryParseExact(options.RateDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedRate))
            {
                await ErrorAsync(CliText.Format("Error_DateInvalid", options.RateDay)).ConfigureAwait(false);
                return (null, ExitCodes.Usage);
            }

            rateDay = parsedRate;
        }

        var netMasses = new List<ItemNetMassEntry>();
        foreach (var text in options.NetMasses ?? [])
        {
            if (!TryParseNetMass(text, out var entry))
            {
                await ErrorAsync(CliText.Format("Error_NetMassInvalid", text)).ConfigureAwait(false);
                return (null, ExitCodes.Usage);
            }

            netMasses.Add(entry);
        }

        if (options.PreferenceText is { } preferenceText && !ManualPreferenceStatement.IsUsable(preferenceText))
        {
            await ErrorAsync(CliText.Format("Error_PreferenceTextInvalid", ManualPreferenceStatement.MaxLength)).ConfigureAwait(false);
            return (null, ExitCodes.Usage);
        }

        var input = new ExportInput
        {
            PreferenceStatements = options.PreferenceText is null ? [] : [new PreferenceStatementEntry(null, ManualPreferenceStatement.Normalize(options.PreferenceText))],
            ItemNetMasses = netMasses,
            PresentationDate = date,
            RateDay = rateDay,
            Packages = options.Packages,
            Repacked = options.Repacked,
            LoadCarriers = options.LoadCarriers,
            Freight = options.Freight,
            GoodsLocation = options.GoodsLocation,
            ExitCustomsOffice = options.ExitCustomsOffice,
            AcceptWarnings = options.AcceptWarnings,
        };

        return (input, ExitCodes.Ok);
    }

    /// <summary>Parses <c>[invoice/]position=kilograms</c>; the number uses a decimal point.</summary>
    internal static bool TryParseNetMass(string text, out ItemNetMassEntry entry)
    {
        entry = null!;
        var equals = text.LastIndexOf('=');
        if (equals <= 0 || !decimal.TryParse(text.AsSpan(equals + 1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var kilograms) || kilograms <= 0m)
        {
            return false;
        }

        var left = text[..equals].Trim();
        var slash = left.LastIndexOf('/');
        var invoice = slash > 0 ? left[..slash].Trim() : null;
        var position = (slash >= 0 ? left[(slash + 1)..] : left).Trim();
        if (position.Length == 0 || (slash >= 0 && string.IsNullOrEmpty(invoice)))
        {
            return false;
        }

        entry = new ItemNetMassEntry(invoice, position, kilograms);
        return true;
    }

    // Document text is printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(Printable(line));

    internal static string Printable(string line) =>
        line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? '\uFFFD' : c)) : line;
}

/// <summary>What the user gave on the command line for an export.</summary>
internal sealed record ExportOptions(
    string? Date, int? Packages, bool Repacked, int? LoadCarriers, string? GoodsLocation, string? ExitCustomsOffice, bool AcceptWarnings, string? RateDay = null, decimal? Freight = null, IReadOnlyList<string>? NetMasses = null, string? PreferenceText = null);
