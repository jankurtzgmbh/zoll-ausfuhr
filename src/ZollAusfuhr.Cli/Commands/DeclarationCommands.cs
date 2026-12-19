using System.Globalization;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Implements the <c>declaration</c> commands. Returns exit codes; writes German text.</summary>
internal sealed class DeclarationCommands(DeclarationExportService service, MessageCatalog messages, CliConsole console)
{
    public async Task<int> ExportAsync(string path, string tenant, ExportOptions options, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        // Without --date the service proposes the next working day (cut-off time, holidays); a date given is checked there.
        DateOnly? date = null;
        if (options.Date is not null)
        {
            if (!DateOnly.TryParseExact(options.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                await ErrorAsync(CliText.Format("Error_DateInvalid", options.Date)).ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            date = parsed;
        }

        DateOnly? rateDay = null;
        if (options.RateDay is not null)
        {
            if (!DateOnly.TryParseExact(options.RateDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedRate))
            {
                await ErrorAsync(CliText.Format("Error_DateInvalid", options.RateDay)).ConfigureAwait(false);
                return ExitCodes.Usage;
            }

            rateDay = parsedRate;
        }

        var input = new ExportInput
        {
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
        var result = await service.ExportAsync(tenantId.Value, path, input, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);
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

        if (outcome.LearnedItems is { } learned)
        {
            await OutAsync(CliText.Format("Output_MemoryLearned", learned.Added, learned.Updated, learned.Unchanged, learned.Skipped)).ConfigureAwait(false);
        }

        foreach (var country in outcome.LearnedExitCountries)
        {
            await OutAsync(CliText.Format("Output_ExitOfficeLearned", country)).ConfigureAwait(false);
        }

        // The files are written, but the log or the memory is not up to date: say so and do not report plain success.
        foreach (var error in outcome.FollowUpErrors)
        {
            await ErrorAsync(CliText.Format("Output_ExportFollowUp", messages.Format(error))).ConfigureAwait(false);
        }

        return outcome.FollowUpErrors.Count == 0 ? ExitCodes.Ok : ExitCodes.ValidationErrors;
    }

    // Document text is printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(Printable(line));

    internal static string Printable(string line) =>
        line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? '\uFFFD' : c)) : line;
}

/// <summary>What the user gave on the command line for an export.</summary>
internal sealed record ExportOptions(
    string? Date, int? Packages, bool Repacked, int? LoadCarriers, string? GoodsLocation, string? ExitCustomsOffice, bool AcceptWarnings, string? RateDay = null, decimal? Freight = null);
