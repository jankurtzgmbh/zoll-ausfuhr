using System.Globalization;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Implements the <c>items</c> commands for the item memory of a tenant.</summary>
internal sealed class ItemCommands(ItemMemoryService service, MessageCatalog messages, CliConsole console)
{
    public async Task<int> ListAsync(string tenant, CancellationToken cancellationToken)
    {
        if (!TryTenant(tenant, out var id, out var usage))
        {
            return await UsageAsync(usage).ConfigureAwait(false);
        }

        var result = await service.ListAsync(id, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return await FailAsync(result.Error!).ConfigureAwait(false);
        }

        if (result.Value.Count == 0)
        {
            await OutAsync(CliText.Get("Output_NoItems")).ConfigureAwait(false);
        }

        foreach (var entry in result.Value)
        {
            var origin = entry.FederalStateOfOrigin is null ? entry.Origin.Value : $"{entry.Origin.Value}/{entry.FederalStateOfOrigin.Value}";
            await OutAsync(CliText.Format(
                "Output_MemoryLine", entry.ItemNumber, entry.HsCode.Value, origin, entry.LearnedOn.ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE")))).ConfigureAwait(false);
        }

        return ExitCodes.Ok;
    }

    public async Task<int> SetAsync(
        string tenant, string itemNumber, string hs, string origin, string? state, CancellationToken cancellationToken)
    {
        if (!TryTenant(tenant, out var id, out var usage))
        {
            return await UsageAsync(usage).ConfigureAwait(false);
        }

        var hsCode = HsCode.TryCreate(hs);
        var country = CountryCode.TryCreate(origin);
        var federalState = state is null ? null : FederalStateCode.TryCreate(state);
        var invalid = !hsCode.IsSuccess ? hsCode.Error : !country.IsSuccess ? country.Error : federalState is { IsSuccess: false } ? federalState.Error : null;
        if (invalid is not null)
        {
            return await UsageAsync(invalid).ConfigureAwait(false);
        }

        var result = await service
            .SetAsync(id, itemNumber, hsCode.Value, country.Value, federalState?.Value, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return await FailAsync(result.Error!).ConfigureAwait(false);
        }

        await OutAsync(CliText.Format("Output_MemorySet", itemNumber.Trim())).ConfigureAwait(false);
        return ExitCodes.Ok;
    }

    public async Task<int> ForgetAsync(string tenant, string itemNumber, CancellationToken cancellationToken)
    {
        if (!TryTenant(tenant, out var id, out var usage))
        {
            return await UsageAsync(usage).ConfigureAwait(false);
        }

        var result = await service.ForgetAsync(id, itemNumber, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return await FailAsync(result.Error!).ConfigureAwait(false);
        }

        await OutAsync(CliText.Format("Output_MemoryForgotten", itemNumber.Trim())).ConfigureAwait(false);
        return ExitCodes.Ok;
    }

    private static bool TryTenant(string tenant, out TenantId id, out OperationError? error)
    {
        var parsed = TenantId.TryCreate(tenant);
        id = parsed.IsSuccess ? parsed.Value : null!;
        error = parsed.Error;
        return parsed.IsSuccess;
    }

    private async Task<int> UsageAsync(OperationError? error)
    {
        await ErrorAsync(messages.Format(error!)).ConfigureAwait(false);
        return ExitCodes.Usage;
    }

    private async Task<int> FailAsync(OperationError error)
    {
        await ErrorAsync(messages.Format(error)).ConfigureAwait(false);
        return ExitCodes.ValidationErrors;
    }

    // Item numbers come from invoices and are printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(Printable(line));

    private static string Printable(string line) =>
        line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? '\uFFFD' : c)) : line;
}
