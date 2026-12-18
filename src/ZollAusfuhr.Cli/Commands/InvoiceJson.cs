using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Writes the invoices read from a document as JSON for automation and golden-file tests.</summary>
internal static class InvoiceJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Write(InvoiceReadResult result, MessageCatalog messages, bool withSources) =>
        JsonSerializer.Serialize(
            new
            {
                Layout = result.Layout.Value,
                Invoices = result.Document.Invoices.Select(invoice => Invoice(invoice, withSources)),
                Issues = result.Document.Issues.Select(issue => Issue(issue, messages)),
            },
            Options);

    private static object Invoice(ExtractedInvoice extracted, bool withSources)
    {
        var invoice = extracted.Invoice;
        return new
        {
            Number = invoice.Number.Value,
            extracted.FirstPage,
            invoice.DeliveryNoteNumber,
            Date = invoice.Date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            Incoterm = invoice.Incoterm?.Value,
            Importer = Address(invoice.Importer),
            DeliveryAddress = Address(invoice.DeliveryAddress),
            TotalValue = invoice.TotalValue?.Amount,
            Currency = invoice.TotalValue?.Currency ?? invoice.Items.FirstOrDefault(item => item.Value is not null)?.Value?.Currency,
            Freight = invoice.Freight?.Amount,
            TotalGrossMassKg = invoice.TotalGrossMass?.Kilograms,
            TotalNetMassKg = invoice.TotalNetMass?.Kilograms,
            GrossMassIncludingLoadCarriersKg = invoice.GrossMassIncludingLoadCarriers?.Kilograms,
            invoice.Packages,
            PreferenceStatement = extracted.PrintedPreferenceStatement,
            Items = invoice.Items.Select(Item),
            Sources = withSources ? extracted.Sources.Select(Source) : null,
        };
    }

    private static object? Address(Address? address) => address is null
        ? null
        : new
        {
            address.Name,
            address.Addition,
            address.Street,
            address.PostalCode,
            address.City,
            Country = address.Country?.Value,
        };

    private static object Item(LineItem item) => new
    {
        item.Position,
        item.ItemNumber,
        item.Description,
        Quantity = item.Quantity?.Amount,
        item.Quantity?.Unit,
        Value = item.Value?.Amount,
        item.Value?.Currency,
        NetMassKg = item.NetMass?.Kilograms,
        GrossMassKg = item.GrossMass?.Kilograms,
        HsCode = item.HsCode?.Value,
        Origin = item.Origin?.Value,
        FederalStateOfOrigin = item.FederalStateOfOrigin?.Value,
        item.PreferenceMark,
    };

    // Positions are rounded so that the output does not depend on the last digits of floating-point arithmetic.
    private static object Source(ValueSource source) => new
    {
        source.Field,
        source.Page,
        Left = Math.Round(source.Left, 1),
        Right = Math.Round(source.Right, 1),
        Top = Math.Round(source.Top, 1),
        source.Text,
    };

    private static object Issue(ValidationIssue issue, MessageCatalog messages) => new
    {
        issue.Severity,
        issue.Code,
        issue.Field,
        Message = messages.Format(issue),
    };
}
