using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>Writes the result of <c>invoice check</c> as JSON: the status of every invoice and all findings.</summary>
internal static class InvoiceCheckJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Write(InvoiceCheckReport report, MessageCatalog messages)
    {
        var invoices = report.Read.Document.Invoices;
        return JsonSerializer.Serialize(
            new
            {
                Layout = report.Read.Layout.Value,
                Invoices = invoices.Select((extracted, index) => new
                {
                    Number = extracted.Invoice.Number.Value,
                    extracted.FirstPage,
                    Status = report.Check.Statuses[index],
                }),
                Issues = report.Check.Issues.Select(issue => Issue(issue, messages)),
            },
            Options);
    }

    private static object Issue(ValidationIssue issue, MessageCatalog messages) => new
    {
        issue.Severity,
        issue.Code,
        issue.Field,
        Message = messages.Format(issue),
        issue.Suggestion,
    };
}
