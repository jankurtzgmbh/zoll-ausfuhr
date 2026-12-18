using System.Globalization;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Cli.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Implements the <c>invoice</c> commands. Returns exit codes; writes German text or JSON.</summary>
internal sealed class InvoiceCommands(
    InvoiceReadService service, InvoiceCheckService checker, ItemMemoryService memory, MessageCatalog messages, CliConsole console)
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public async Task<int> ReadAsync(string path, string tenant, InvoiceOutput output, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var result = await service.ReadAsync(tenantId.Value, path, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        if (output == InvoiceOutput.Text)
        {
            await WriteTextAsync(result.Value).ConfigureAwait(false);
        }
        else
        {
            // JSON escapes control characters itself, so the text is written as it is.
            var json = InvoiceJson.Write(result.Value, messages, output == InvoiceOutput.JsonWithSources);
            await console.Out.WriteLineAsync(json).ConfigureAwait(false);
        }

        var failed = result.Value.Document.Issues.Any(issue => issue.Severity == Severity.Error);
        return failed ? ExitCodes.ValidationErrors : ExitCodes.Ok;
    }

    public async Task<int> CheckAsync(string path, string tenant, bool json, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var result = await checker.CheckAsync(tenantId.Value, path, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await ErrorAsync(messages.Format(result.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        var report = result.Value;
        if (json)
        {
            await console.Out.WriteLineAsync(InvoiceCheckJson.Write(report, messages)).ConfigureAwait(false);
        }
        else
        {
            await WriteCheckTextAsync(report).ConfigureAwait(false);
        }

        // A skipped invoice (EXT002) has no status of its own, so the findings are checked as well.
        var failed = report.Check.Statuses.Contains(InvoiceStatus.DataMissing) || report.Check.Issues.Any(issue => issue.Severity == Severity.Error);
        return failed ? ExitCodes.ValidationErrors : ExitCodes.Ok;
    }

    public async Task<int> LearnAsync(string path, string tenant, CancellationToken cancellationToken)
    {
        var tenantId = TenantId.TryCreate(tenant);
        if (!tenantId.IsSuccess)
        {
            await ErrorAsync(messages.Format(tenantId.Error!)).ConfigureAwait(false);
            return ExitCodes.Usage;
        }

        var checkedDocument = await checker.CheckAsync(tenantId.Value, path, cancellationToken).ConfigureAwait(false);
        if (!checkedDocument.IsSuccess)
        {
            await ErrorAsync(messages.Format(checkedDocument.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        var learned = await memory.LearnAsync(tenantId.Value, checkedDocument.Value, cancellationToken).ConfigureAwait(false);
        if (!learned.IsSuccess)
        {
            await ErrorAsync(messages.Format(learned.Error!)).ConfigureAwait(false);
            return ExitCodes.ValidationErrors;
        }

        var result = learned.Value;
        await OutAsync(CliText.Format("Output_MemoryLearned", result.Added, result.Updated, result.Unchanged, result.Skipped)).ConfigureAwait(false);
        return ExitCodes.Ok;
    }

    private async Task WriteCheckTextAsync(InvoiceCheckReport report)
    {
        await OutAsync(CliText.Format("Output_Layout", report.Read.Layout.Value)).ConfigureAwait(false);
        var invoices = report.Read.Document.Invoices;
        for (var index = 0; index < invoices.Count; index++)
        {
            await OutAsync(CliText.Format(
                "Output_InvoiceStatus", invoices[index].Invoice.Number.Value, invoices[index].FirstPage, StatusText(report.Check.Statuses[index]))).ConfigureAwait(false);
        }

        if (report.Check.Issues.Count == 0)
        {
            await OutAsync(CliText.Get("Output_NoIssues")).ConfigureAwait(false);
        }

        foreach (var issue in report.Check.Issues.OrderByDescending(issue => issue.Severity))
        {
            await OutAsync(CliText.Format(
                "Output_IssueLine", SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue))).ConfigureAwait(false);
            if (issue.Suggestion is not null)
            {
                await OutAsync(CliText.Format("Output_Suggestion", issue.Suggestion)).ConfigureAwait(false);
            }
        }
    }

    internal static string StatusText(InvoiceStatus status) => status switch
    {
        InvoiceStatus.Ready => CliText.Get("Output_StatusReady"),
        InvoiceStatus.Review => CliText.Get("Output_StatusCheck"),
        _ => CliText.Get("Output_StatusIncomplete"),
    };

    private async Task WriteTextAsync(InvoiceReadResult result)
    {
        await OutAsync(CliText.Format("Output_Layout", result.Layout.Value)).ConfigureAwait(false);
        foreach (var extracted in result.Document.Invoices)
        {
            await WriteInvoiceAsync(extracted).ConfigureAwait(false);
        }

        if (result.Document.Issues.Count == 0)
        {
            await OutAsync(CliText.Get("Output_NoIssues")).ConfigureAwait(false);
        }

        foreach (var issue in result.Document.Issues.OrderByDescending(issue => issue.Severity))
        {
            await OutAsync(CliText.Format(
                "Output_IssueLine", SeverityText(issue.Severity), issue.Code, issue.Field, messages.Format(issue))).ConfigureAwait(false);
        }
    }

    private async Task WriteInvoiceAsync(ExtractedInvoice extracted)
    {
        var invoice = extracted.Invoice;
        await OutAsync(CliText.Format("Output_InvoiceLine", invoice.Number.Value, Text(invoice.Date), extracted.FirstPage)).ConfigureAwait(false);
        await OutAsync(CliText.Format("Output_InvoiceParties", Text(invoice.Importer), Text(invoice.DeliveryAddress))).ConfigureAwait(false);
        await OutAsync(CliText.Format(
            "Output_InvoiceTotals", Text(invoice.TotalValue), Text(invoice.Freight), Text(invoice.TotalGrossMass), Text(invoice.TotalNetMass))).ConfigureAwait(false);
        await OutAsync(CliText.Format(
            "Output_InvoiceShipment",
            invoice.Incoterm?.Value ?? Missing,
            invoice.Packages?.ToString(German) ?? Missing,
            Text(invoice.GrossMassIncludingLoadCarriers),
            invoice.DeliveryNoteNumber ?? Missing)).ConfigureAwait(false);
        foreach (var item in invoice.Items)
        {
            await OutAsync(CliText.Format(
                "Output_ItemLine",
                item.Position,
                item.ItemNumber,
                item.Quantity is null ? Missing : $"{item.Quantity.Amount.ToString("0.###", German)} {item.Quantity.Unit}",
                Text(item.Value),
                Text(item.GrossMass),
                item.HsCode?.Value ?? Missing,
                Origin(item),
                Mark(item.PreferenceMark))).ConfigureAwait(false);
        }
    }

    private static string Missing => CliText.Get("Output_Missing");

    private static string Text(DateOnly? date) => date?.ToString("dd.MM.yyyy", German) ?? Missing;

    private static string Text(Money? money) => money is null ? Missing : $"{money.Amount.ToString("N2", German)} {money.Currency}";

    private static string Text(Mass? mass) => mass is null ? Missing : $"{mass.Kilograms.ToString("N2", German)} kg";

    private static string Text(Address? address) => address is null
        ? Missing
        : $"{address.Name}, {address.Country?.Value}-{address.PostalCode} {address.City}";

    private static string Origin(LineItem item) => item.Origin is null
        ? Missing
        : item.FederalStateOfOrigin is null ? item.Origin.Value : $"{item.Origin.Value}/{item.FederalStateOfOrigin.Value}";

    private static string Mark(PreferenceMark mark) => mark switch
    {
        PreferenceMark.Preferential => "EU",
        PreferenceMark.NonPreferential => "NU",
        _ => Missing,
    };

    internal static string SeverityText(Severity severity) => severity switch
    {
        Severity.Error => CliText.Get("Severity_Error"),
        Severity.Warning => CliText.Get("Severity_Warning"),
        _ => CliText.Get("Severity_Info"),
    };

    // Document text is printed as data: control characters could forge or hide lines (threat T8).
    private Task OutAsync(string line) => console.Out.WriteLineAsync(Printable(line));

    private Task ErrorAsync(string line) => console.Error.WriteLineAsync(Printable(line));

    private static string Printable(string line) =>
        line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? '\uFFFD' : c)) : line;
}
