using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Checks the header data of one invoice: numbers, consignee, destination and delivery terms.</summary>
internal static class HeaderRules
{
    public static void Check(Invoice invoice, int index, Tenant tenant, GlobalSettings global, ManualEntries manual, Findings findings)
    {
        if (string.IsNullOrWhiteSpace(invoice.DeliveryNoteNumber))
        {
            findings.Add(InvoiceIssues.DeliveryNoteMissing, index, InvoiceFieldNames.DeliveryNoteNumber);
        }

        var maxLength = global.Limits.InvoiceNumberMaxLength;
        if (invoice.Number.Value.Length > maxLength)
        {
            findings.AddWithSuggestion(
                invoice.Number.Value[..maxLength],
                InvoiceIssues.InvoiceNumberTooLong,
                index,
                InvoiceFieldNames.Number,
                invoice.Number.Value.Length,
                maxLength);
        }

        var consignee = Consignee(invoice, tenant);
        CheckConsignee(consignee.Address, consignee.Block, index, findings);
        CheckDestination(consignee.Address, $"{consignee.Block}.country", index, tenant, global, manual, findings);
        CheckIncoterm(invoice, consignee.Address, index, tenant, findings);
        CheckCountriesDiffer(invoice, index, findings);
        if (invoice.Freight is { Amount: < 0m })
        {
            findings.Add(InvoiceIssues.FreightNegative, index, InvoiceFieldNames.Freight);
        }
    }

    /// <summary>Returns the address block used as consignee: the tenant's default, or the other block if that one is missing.</summary>
    /// <param name="invoice">The invoice.</param>
    /// <param name="tenant">The tenant.</param>
    /// <returns>The address (or <see langword="null"/> if the invoice has none) and the name of its field.</returns>
    public static (Address? Address, string Block) Consignee(Invoice invoice, Tenant tenant)
    {
        var preferDelivery = tenant.Rules.DefaultConsignee == ConsigneeSource.DeliveryAddress;
        var (first, firstName, second, secondName) = preferDelivery
            ? (invoice.DeliveryAddress, InvoiceFieldNames.DeliveryAddress, invoice.Importer, InvoiceFieldNames.Importer)
            : (invoice.Importer, InvoiceFieldNames.Importer, invoice.DeliveryAddress, InvoiceFieldNames.DeliveryAddress);
        return first is not null ? (first, firstName) : (second, second is null ? firstName : secondName);
    }

    private static void CheckConsignee(Address? address, string block, int index, Findings findings)
    {
        AddIfEmpty(address?.Name, InvoiceIssues.ConsigneeNameMissing, "name");
        AddIfEmpty(address?.Street, InvoiceIssues.ConsigneeStreetMissing, "street");
        AddIfEmpty(address?.PostalCode, InvoiceIssues.ConsigneePostalCodeMissing, "postalCode");
        AddIfEmpty(address?.City, InvoiceIssues.ConsigneeCityMissing, "city");

        void AddIfEmpty(string? value, Domain.Common.IssueDefinition definition, string part)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                findings.Add(definition, index, $"{block}.{part}");
            }
        }
    }

    private static void CheckDestination(Address? consignee, string field, int index, Tenant tenant, GlobalSettings global, ManualEntries manual, Findings findings)
    {
        var country = consignee?.Country;
        if (country is null)
        {
            findings.Add(InvoiceIssues.DestinationMissing, index, field);
            return;
        }

        if (global.IsEuMember(country))
        {
            findings.Add(InvoiceIssues.DestinationIsEuMember, index, field, country.Value);
            return;
        }

        var configured = tenant.DestinationCountries.FirstOrDefault(d => string.Equals(d.Country, country.Value, StringComparison.OrdinalIgnoreCase));
        // A manual office takes the place of the configured one; if its format is wrong, the declaration reports that.
        if (string.IsNullOrWhiteSpace(configured?.ExitCustomsOffice) && !manual.HasExitCustomsOffice)
        {
            findings.Add(InvoiceIssues.ExitCustomsOfficeMissing, index, field, country.Value);
        }
    }

    private static void CheckIncoterm(Invoice invoice, Address? consignee, int index, Tenant tenant, Findings findings)
    {
        if (invoice.Incoterm is null)
        {
            findings.Add(InvoiceIssues.IncotermFallbackUsed, index, InvoiceFieldNames.Incoterm, tenant.Rules.IncotermFallback);
        }

        // As in the previous solution the place of delivery is the city of the delivery address unless the invoice names one.
        var place = !string.IsNullOrWhiteSpace(invoice.IncotermPlace) ? invoice.IncotermPlace : invoice.DeliveryAddress?.City ?? consignee?.City;
        if (string.IsNullOrWhiteSpace(place))
        {
            findings.Add(InvoiceIssues.IncotermPlaceMissing, index, "incotermPlace");
        }
    }

    private static void CheckCountriesDiffer(Invoice invoice, int index, Findings findings)
    {
        var importer = invoice.Importer?.Country;
        var delivery = invoice.DeliveryAddress?.Country;
        if (importer is not null && delivery is not null && importer != delivery)
        {
            findings.Add(InvoiceIssues.CountriesDiffer, index, InvoiceFieldNames.DeliveryAddress, importer.Value, delivery.Value);
        }
    }
}
