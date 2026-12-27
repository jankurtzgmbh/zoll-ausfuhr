using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// The stamp of what an export writes (Prüfstand): a SHA-256 over the content of the declaration files, the corrected invoice file, the
/// customs exchange rates, every warning, the preference of each declaration, and the folders and the invoice file name the files are written to. <see cref="DeclarationExportService.ReviewAsync"/> gives it with the review; an export that is
/// released with it (<see cref="ExportInput.ReviewStamp"/>) works it out again under the reservation of the export log and writes nothing if
/// it differs. So a changed PDF, changed settings, another presentation date or rate, or a warning that the user has not seen (an export of
/// the same invoice by someone else in between, <c>EXP013</c>) stops the export instead of being released with the warnings of the review.
/// The names of the declaration files (which carry the time of the export) are not part of it.
/// </summary>
internal static class ExportStamp
{
    /// <summary>Works out the stamp.</summary>
    /// <param name="files">The declaration files, in the order of the declarations.</param>
    /// <param name="invoice">The content of the corrected invoice file; <see langword="null"/> if the export writes none.</param>
    /// <param name="converter">The customs exchange rates the values were converted with.</param>
    /// <param name="issues">All findings; only the warnings count (errors block the export, notes need no decision).</param>
    /// <param name="targets">The folders the files are written to and the name pattern applied to the invoice file.</param>
    /// <param name="preferences">The preference of each declaration: the review shows it and the export log keeps it, but it need not show in any file.</param>
    /// <returns>The stamp as lower-case hexadecimal digits.</returns>
    public static string Of(
        IReadOnlyList<SerializedDeclaration> files, byte[]? invoice, EuroConverter converter, IEnumerable<ValidationIssue> issues, IReadOnlyList<string> targets,
        IReadOnlyList<PreferenceMode> preferences)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(hash, "declarations", files.Count);
        foreach (var file in files)
        {
            Add(hash, file.Reference);
            Add(hash, file.Content);
        }

        Add(hash, "invoice", invoice is null ? -1 : 1);
        if (invoice is not null)
        {
            Add(hash, invoice);
        }

        var rates = converter.Rates.OrderBy(rate => rate.Currency, StringComparer.Ordinal).ToList();
        Add(hash, "rates", rates.Count);
        Add(hash, converter.ReferenceDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        foreach (var rate in rates)
        {
            Add(hash, FormattableString.Invariant($"{rate.Currency}|{rate.UnitsPerEuro}|{rate.ValidFrom:yyyy-MM-dd}|{rate.ValidTo:yyyy-MM-dd}"));
        }

        // A warning is the same warning if code, field and arguments are the same; the order in which the steps report them does not count.
        var warnings = issues
            .Where(issue => issue.Severity == Severity.Warning)
            .Select(Identity)
            .Order(StringComparer.Ordinal)
            .ToList();
        Add(hash, "warnings", warnings.Count);
        foreach (var warning in warnings)
        {
            Add(hash, warning);
        }

        Add(hash, "targets", targets.Count);
        foreach (var target in targets)
        {
            Add(hash, target);
        }

        Add(hash, "preferences", preferences.Count);
        foreach (var preference in preferences)
        {
            Add(hash, preference.ToString());
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Gives the identity of a finding: code, field and arguments, written without the culture of the machine.</summary>
    /// <param name="issue">The finding.</param>
    public static string Identity(ValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var arguments = issue.Arguments.Select(argument => Convert.ToString(argument, CultureInfo.InvariantCulture) ?? string.Empty);
        return string.Join('\u001f', [issue.Code, issue.Field, .. arguments]);
    }

    private static void Add(IncrementalHash hash, string label, int count) => Add(hash, FormattableString.Invariant($"{label}:{count}"));

    private static void Add(IncrementalHash hash, string text) => Add(hash, Encoding.UTF8.GetBytes(text));

    // Each part is preceded by its length, so that two different lists of parts never give the same bytes.
    private static void Add(IncrementalHash hash, byte[] bytes)
    {
        hash.AppendData(BitConverter.GetBytes(bytes.Length));
        hash.AppendData(bytes);
    }
}
