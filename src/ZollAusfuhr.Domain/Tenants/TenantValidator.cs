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

        foreach (var (line, index) in tenant.Letterheads.Select((l, i) => (l, i)))
        {
            if (!string.IsNullOrWhiteSpace(line) && issues.CheckText(line, $"letterheads[{index}]"))
            {
                issues.AddIf(LetterheadEntry.FingerprintOf(line) is null, TenantIssues.LetterheadInvalid, $"letterheads[{index}]", line);
            }
        }

        issues.AddIf(!tenant.MarkerTexts.Concat(tenant.Letterheads).Any(t => !string.IsNullOrWhiteSpace(t)), TenantIssues.MarkerTextsMissing, "markerTexts");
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

    private static bool CheckFolder(string folder, string field, IssueCollector issues)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            issues.Add(TenantIssues.StorageFolderMissing.For(field));
            return false;
        }

        if (!issues.CheckText(folder, field))
        {
            return false;
        }

        var full = IsFullPath(folder);
        issues.AddIf(!full, TenantIssues.StorageFolderNotFull, field, folder);
        return full;
    }

    // A relative folder would depend on the working folder of the process. The domain does no I/O, so this looks at the text only: a drive with
    // its root, a share, the documents folder, or a path from the root of a system without drives.
    private static bool IsFullPath(string folder)
    {
        var path = folder.Trim();
        return path.StartsWith("%DOCUMENTS%", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith('/')
            || (path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/');
    }

    private static string Comparable(string folder) => folder.Trim().Replace('\\', '/').TrimEnd('/');

    private static void ValidateStorage(StorageSettings storage, IssueCollector issues)
    {
        var usable = CheckFolder(storage.DeclarationsFolder, "storage.declarations", issues);
        usable &= CheckFolder(storage.InvoicesFolder, "storage.invoices", issues);
        if (storage.XmlArchiveFolder.Length > 0)
        {
            usable &= CheckFolder(storage.XmlArchiveFolder, "storage.xmlArchive", issues);
        }

        // Without a folder of their own the copies lie beside the corrected invoices. Only the same path is found here; the export also
        // finds the same folder by another path.
        var (copies, field) = storage.XmlArchiveFolder.Length > 0
            ? (storage.XmlArchiveFolder, "storage.xmlArchive")
            : (storage.InvoicesFolder, "storage.invoices");
        issues.AddIf(
            usable && string.Equals(Comparable(copies), Comparable(storage.DeclarationsFolder), StringComparison.OrdinalIgnoreCase),
            TenantIssues.ArchiveIsImportFolder,
            field);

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
