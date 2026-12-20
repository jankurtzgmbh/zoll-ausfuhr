using System.Globalization;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>
/// Turns the report of a check into what the data panel shows: the header values, the items and the findings, each finding put at its value.
/// No fachlogik: the values and findings are the ones of <see cref="InvoiceCheckService"/>, only formatted and sorted.
/// </summary>
public static class InvoiceDetailsBuilder
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Builds the details of every invoice and the findings that belong to none.</summary>
    /// <param name="report">The report of the check.</param>
    /// <param name="messages">Gives the German texts of the findings.</param>
    public static (IReadOnlyList<InvoiceDetails> Invoices, IReadOnlyList<FindingView> DocumentFindings) Build(InvoiceCheckReport report, MessageCatalog messages)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(messages);
        var invoices = report.Read.Document.Invoices;
        var perInvoice = Enumerable.Range(0, invoices.Count).Select(_ => new List<(ValidationIssue Issue, FindingView View)>()).ToList();
        var loose = new List<FindingView>();
        foreach (var issue in report.Check.Issues)
        {
            var (invoice, target, path) = FieldResolver.Resolve(issue.Field, index => index < invoices.Count ? invoices[index].Invoice.Items.Count : 0);
            var view = ToView(issue, messages, target, path, invoice);
            if (invoice is { } number && number < invoices.Count)
            {
                perInvoice[number].Add((issue, view));
            }
            else
            {
                loose.Add(view with { Target = FindingTarget.Document, FieldPath = string.Empty, Place = DesktopText.Get("Details_PlaceDocument") });
            }
        }

        var details = new List<InvoiceDetails>(invoices.Count);
        for (var index = 0; index < invoices.Count; index++)
        {
            var findings = perInvoice[index].Select(pair => pair.View).ToList();
            details.Add(new InvoiceDetails(
                index,
                invoices[index].Invoice.Number.Value,
                Header(invoices[index], index, findings),
                [.. FieldResolver.ItemColumnNames.Select(name => DesktopText.Get("Details_Col_" + name))],
                FieldResolver.ItemColumnNames,
                Items(invoices[index].Invoice, index, findings),
                Sorted(findings),
                ItemsSummary(invoices[index].Invoice)));
        }

        return (details, Sorted(loose));
    }

    /// <summary>Gets the symbol of a severity: ✖ error, ▲ warning, ℹ note.</summary>
    /// <param name="severity">The severity.</param>
    public static string Symbol(FindingLevel severity) => DesktopText.Get(severity switch
    {
        FindingLevel.Error => "Documents_SymbolMissing",
        FindingLevel.Warning => "Documents_SymbolReview",
        _ => "Details_SymbolInfo",
    });

    /// <summary>Gets the word of a severity: Fehler, Warnung or Hinweis.</summary>
    /// <param name="severity">The severity.</param>
    public static string Word(FindingLevel severity) => DesktopText.Get(severity switch
    {
        FindingLevel.Error => "Details_WordError",
        FindingLevel.Warning => "Details_WordWarning",
        _ => "Details_WordInfo",
    });

    private static FindingLevel Level(Severity severity) => severity switch
    {
        Severity.Error => FindingLevel.Error,
        Severity.Warning => FindingLevel.Warning,
        _ => FindingLevel.Info,
    };

    private static FindingView ToView(ValidationIssue issue, MessageCatalog messages, FindingTarget target, string path, int? invoice)
    {
        var text = messages.Format(issue);
        if (!string.IsNullOrWhiteSpace(issue.Suggestion))
        {
            text = DesktopText.Format("Details_WithSuggestion", text, issue.Suggestion);
        }

        var place = target switch
        {
            FindingTarget.Field => FieldLabels.Describe(path[(path.IndexOf("].", StringComparison.Ordinal) + 2)..]),
            FindingTarget.ItemTable => DesktopText.Get("Details_PlaceItems"),
            _ => DesktopText.Get("Details_PlaceDocument"),
        };
        return new FindingView(Level(issue.Severity), Symbol(Level(issue.Severity)), Word(Level(issue.Severity)), issue.Code, text, target, path, place);
    }

    // Errors first, then warnings, then notes; inside a severity the order of the check stays.
    private static List<FindingView> Sorted(IEnumerable<FindingView> findings) => [.. findings.OrderByDescending(finding => finding.Severity)];

    private static List<FieldView> Header(ExtractedInvoice extracted, int index, IReadOnlyList<FindingView> findings)
    {
        var invoice = extracted.Invoice;
        string Path(string name) => InvoiceFieldNames.Invoice(index, name);
        return
        [
            Field(Path(InvoiceFieldNames.Number), invoice.Number.Value, findings),
            Field(Path(InvoiceFieldNames.DeliveryNoteNumber), invoice.DeliveryNoteNumber, findings),
            Field(Path(InvoiceFieldNames.Date), invoice.Date?.ToString("dd.MM.yyyy", German), findings),
            Field(Path(InvoiceFieldNames.Incoterm), Join(" ", invoice.Incoterm?.Value, invoice.IncotermPlace), findings),
            Field(Path(InvoiceFieldNames.Importer), AddressText(invoice.Importer), findings),
            Field(Path(InvoiceFieldNames.DeliveryAddress), AddressText(invoice.DeliveryAddress), findings),
            Field(Path(InvoiceFieldNames.Freight), MoneyText(invoice.Freight), findings),
            Field(Path(InvoiceFieldNames.TotalValue), MoneyText(invoice.TotalValue), findings),
            Field(Path(InvoiceFieldNames.TotalGrossMass), MassText(invoice.TotalGrossMass), findings),
            Field(Path(InvoiceFieldNames.TotalNetMass), MassText(invoice.TotalNetMass), findings),
            Field(Path(InvoiceFieldNames.GrossMassIncludingLoadCarriers), MassText(invoice.GrossMassIncludingLoadCarriers), findings),
            Field(Path(InvoiceFieldNames.Packages), invoice.Packages?.ToString("N0", German), findings),
            Field(Path(InvoiceFieldNames.PreferenceStatement), extracted.PrintedPreferenceStatement, findings),
        ];
    }

    private static List<ItemRowView> Items(Invoice invoice, int index, IReadOnlyList<FindingView> findings)
    {
        var rows = new List<ItemRowView>(invoice.Items.Count);
        for (var item = 0; item < invoice.Items.Count; item++)
        {
            var line = invoice.Items[item];
            string Path(string name) => InvoiceFieldNames.Invoice(index, InvoiceFieldNames.Item(item, name));
            rows.Add(new ItemRowView(
                item,
                [
                    Field(Path(InvoiceFieldNames.Position), line.Position, findings),
                    Field(Path(InvoiceFieldNames.ItemNumber), line.ItemNumber, findings),
                    Field(Path(InvoiceFieldNames.Description), line.Description, findings),
                    Field(Path(InvoiceFieldNames.Quantity), line.Quantity is { } quantity ? Join(" ", Number(quantity.Amount), quantity.Unit) : null, findings),
                    Field(Path(InvoiceFieldNames.Value), MoneyText(line.Value), findings),
                    Field(Path(InvoiceFieldNames.NetMass), MassText(line.NetMass), findings),
                    Field(Path(InvoiceFieldNames.GrossMass), MassText(line.GrossMass), findings),
                    Field(Path(InvoiceFieldNames.HsCode), line.HsCode?.Value, findings),
                    Field(Path(InvoiceFieldNames.Origin), OriginText(line), findings),
                    Field(Path(InvoiceFieldNames.PreferenceMark), PreferenceText(line.PreferenceMark), findings),
                ]));
        }

        return rows;
    }

    // The sums of what was read in the items, shown under the heading of the table like in 1.0.3. Only for display: whether they match the
    // totals of the invoice is a finding of the check. Items in different currencies give no value sum.
    private static string ItemsSummary(Invoice invoice)
    {
        var parts = new List<string>(3);
        var values = invoice.Items.Select(item => item.Value).OfType<Money>().ToList();
        if (values.Count > 0 && values.All(value => value.Currency == values[0].Currency))
        {
            parts.Add(DesktopText.Format("Details_SumValue", values.Sum(value => value.Amount).ToString("N2", German) + " " + values[0].Currency));
        }

        var net = invoice.Items.Select(item => item.NetMass).OfType<Mass>().ToList();
        if (net.Count > 0)
        {
            parts.Add(DesktopText.Format("Details_SumNetMass", Number(net.Sum(mass => mass.Kilograms))));
        }

        var gross = invoice.Items.Select(item => item.GrossMass).OfType<Mass>().ToList();
        if (gross.Count > 0)
        {
            parts.Add(DesktopText.Format("Details_SumGrossMass", Number(gross.Sum(mass => mass.Kilograms))));
        }

        return parts.Count == 0 ? string.Empty : DesktopText.Format("Details_Sums", string.Join(DesktopText.Get("Details_SumSeparator"), parts));
    }

    private static FieldView Field(string path, string? value, IReadOnlyList<FindingView> findings)
    {
        var own = findings.Where(finding => finding.Target == FindingTarget.Field && finding.FieldPath == path).ToList();
        var missing = string.IsNullOrWhiteSpace(value);
        var worst = own.Count == 0 ? (FindingLevel?)null : own.Max(finding => finding.Severity);
        var inside = path[(path.IndexOf("].", StringComparison.Ordinal) + 2)..];
        return new FieldView(
            path,
            FieldLabels.Describe(inside),
            missing ? DesktopText.Get("Details_NotRead") : value!.Trim(),
            missing,
            worst,
            worst is { } severity ? Symbol(severity) : string.Empty,
            string.Join(Environment.NewLine, own.Select(finding => DesktopText.Format("Details_FindingToolTip", finding.Symbol, finding.Word, finding.Code, finding.Text))));
    }

    private static string? AddressText(Address? address)
    {
        if (address is null)
        {
            return null;
        }

        var city = Join(" ", address.PostalCode, address.City);
        var parts = new[] { address.Name, address.Addition, address.Street, city, address.Country?.Value }.Where(part => !string.IsNullOrWhiteSpace(part));
        var text = string.Join(DesktopText.Get("Details_AddressSeparator"), parts);
        return text.Length == 0 ? null : text;
    }

    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string Number(decimal value) => value.ToString("#,##0.###", German);

    private static string? MoneyText(Money? money) => money is null ? null : money.Amount.ToString("N2", German) + " " + money.Currency;

    private static string? MassText(Mass? mass) => mass is null ? null : Number(mass.Kilograms) + " kg";

    private static string? OriginText(LineItem item) =>
        item.Origin is null ? null : item.FederalStateOfOrigin is { } state ? $"{item.Origin.Value} ({state.Value})" : item.Origin.Value;

    private static string? PreferenceText(PreferenceMark mark) => mark switch
    {
        PreferenceMark.Preferential => DesktopText.Get("Details_PreferenceEu"),
        PreferenceMark.NonPreferential => DesktopText.Get("Details_PreferenceNone"),
        _ => null,
    };
}
