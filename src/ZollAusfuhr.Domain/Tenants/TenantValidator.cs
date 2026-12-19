using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Checks tenant settings for completeness and valid formats (codes TEN*).</summary>
public static class TenantValidator
{
    private static readonly System.Buffers.SearchValues<char> InvalidFileNameCharacters = System.Buffers.SearchValues.Create("<>:\"/\\|?*");

    /// <summary>Validates a tenant against the global settings.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="global">The global settings (EU members, customs office catalogue).</param>
    /// <returns>The issues; empty if the tenant is complete and valid.</returns>
    public static IReadOnlyList<ValidationIssue> Validate(Tenant tenant, GlobalSettings global)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(global);

        var issues = new IssueCollector();
        ValidateIdentity(tenant, issues);
        ValidateCustomsSoftware(tenant.CustomsSoftware, global.Limits, issues);
        ValidateContact(tenant.Contact, global.Limits, issues);
        ValidateStorage(tenant.Storage, issues);
        GoodsLocationRules.Validate(tenant.GoodsLocations, global, issues);
        DestinationRules.Validate(tenant.DestinationCountries, global, issues);
        PreferenceRules.Validate(tenant, issues);
        BusinessRules.Validate(tenant.Presentation, tenant.Rules, issues);
        return issues.Issues;
    }

    private static void ValidateIdentity(Tenant tenant, IssueCollector issues)
    {
        if (issues.CheckText(tenant.DisplayName, "displayName"))
        {
            issues.AddIf(string.IsNullOrWhiteSpace(tenant.DisplayName), TenantIssues.DisplayNameMissing, "displayName");
        }

        issues.CheckText(tenant.LegalName, "legalName");

        foreach (var (text, index) in tenant.MarkerTexts.Select((t, i) => (t, i)))
        {
            issues.CheckText(text, $"markerTexts[{index}]");
        }

        issues.AddIf(!tenant.MarkerTexts.Any(t => !string.IsNullOrWhiteSpace(t)), TenantIssues.MarkerTextsMissing, "markerTexts");
        issues.AddIf(tenant.Layouts.Count == 0, TenantIssues.LayoutMissing, "layouts");
    }

    private static void ValidateCustomsSoftware(CustomsSoftwareSettings settings, FormatLimits limits, IssueCollector issues)
    {
        if (issues.CheckText(settings.CompanyNumber, "customsSoftware.companyNumber"))
        {
            issues.AddIf(
                !IsDigits(settings.CompanyNumber, limits.CompanyNumberMaxDigits),
                TenantIssues.CompanyNumberInvalid,
                "customsSoftware.companyNumber",
                settings.CompanyNumber,
                limits.CompanyNumberMaxDigits);
        }

        if (issues.CheckText(settings.PartnerNumber, "customsSoftware.partnerNumber"))
        {
            issues.AddIf(string.IsNullOrWhiteSpace(settings.PartnerNumber), TenantIssues.PartnerNumberMissing, "customsSoftware.partnerNumber");
        }

        if (issues.CheckText(settings.CustomerNumber, "customsSoftware.customerNumber"))
        {
            issues.AddIf(string.IsNullOrWhiteSpace(settings.CustomerNumber), TenantIssues.CustomerNumberMissing, "customsSoftware.customerNumber");
        }

        if (issues.CheckText(settings.Eori, "customsSoftware.eori"))
        {
            issues.AddIf(!Eori.TryCreate(settings.Eori).IsSuccess, TenantIssues.EoriInvalid, "customsSoftware.eori", settings.Eori);
        }

        if (issues.CheckText(settings.Branch, "customsSoftware.branch"))
        {
            issues.AddIf(
                !IsDigits(settings.Branch, limits.BranchMaxDigits),
                TenantIssues.BranchInvalid,
                "customsSoftware.branch",
                settings.Branch,
                limits.BranchMaxDigits);
        }
    }

    private static void ValidateContact(ContactSettings contact, FormatLimits limits, IssueCollector issues)
    {
        if (issues.CheckText(contact.Name, "contact.name"))
        {
            issues.AddIf(
                !HasLength(contact.Name, limits.ContactNameMaxLength), TenantIssues.ContactNameInvalid, "contact.name", limits.ContactNameMaxLength);
        }

        if (issues.CheckText(contact.Phone, "contact.phone"))
        {
            issues.AddIf(
                !HasLength(contact.Phone, limits.ContactPhoneMaxLength), TenantIssues.ContactPhoneInvalid, "contact.phone", limits.ContactPhoneMaxLength);
        }

        if (issues.CheckText(contact.Email, "contact.email"))
        {
            issues.AddIf(!IsEmail(contact.Email, limits.ContactEmailMaxLength), TenantIssues.ContactEmailInvalid, "contact.email", contact.Email);
        }
    }

    private static void ValidateStorage(StorageSettings storage, IssueCollector issues)
    {
        issues.CheckText(storage.DeclarationsFolder, "storage.declarations");
        issues.CheckText(storage.InvoicesFolder, "storage.invoices");
        if (storage.XmlArchiveFolder.Length > 0)
        {
            issues.CheckText(storage.XmlArchiveFolder, "storage.xmlArchive");
        }

        issues.AddIf(string.IsNullOrWhiteSpace(storage.DeclarationsFolder), TenantIssues.StorageFolderMissing, "storage.declarations");
        issues.AddIf(string.IsNullOrWhiteSpace(storage.InvoicesFolder), TenantIssues.StorageFolderMissing, "storage.invoices");

        var pattern = storage.InvoiceFileNamePattern;
        var valid = pattern.Contains("{InvoiceNo}", StringComparison.Ordinal)
            && pattern.IndexOfAny(InvalidFileNameCharacters) < 0
            && !pattern.Any(char.IsControl);
        issues.AddIf(!valid, TenantIssues.FileNamePatternInvalid, "storage.invoiceFileName", pattern);
    }

    private static bool IsDigits(string value, int maxLength) =>
        value.Length is > 0 && value.Length <= maxLength && value.All(char.IsAsciiDigit);

    private static bool HasLength(string value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;

    private static bool IsEmail(string value, int maxLength)
    {
        var at = value.IndexOf('@', StringComparison.Ordinal);
        return value.Length <= maxLength
            && at > 0
            && at == value.LastIndexOf('@')
            && at < value.Length - 1
            && !value.Any(char.IsWhiteSpace);
    }
}
