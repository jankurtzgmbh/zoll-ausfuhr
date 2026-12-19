using System.Globalization;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// Compares the invoices read from the corrected file with the invoices read from the original, on the level of invoice values:
/// what the plan changes has the value that the declaration (or the user's entry) names, and everything else is as before.
/// It is the check that the text check cannot make: the text can stand at its place and still be read as something else.
/// </summary>
public static class CorrectedInvoiceComparison
{
    /// <summary>Compares the invoices of the two files.</summary>
    /// <param name="before">The invoices read from the original file.</param>
    /// <param name="after">The invoices read from the corrected file.</param>
    /// <param name="planned">What was planned for each invoice.</param>
    /// <param name="manual">What the user gave by hand; net masses given for rows count in the totals the plan writes. <see langword="null"/> if nothing was.</param>
    /// <returns>What differs, one sentence each; empty if the corrected file reads as intended.</returns>
    public static IReadOnlyList<string> Compare(ExtractedDocument before, ExtractedDocument after, IReadOnlyList<PlannedInvoice> planned, ManualEntries? manual = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(planned);
        var findings = new List<string>();
        // The totals the plan writes were made from the rows with the net masses given by hand; the file prints none of them.
        var counted = ManualItemNetMass.Apply(before, manual ?? ManualEntries.None);
        if (before.Invoices.Count != after.Invoices.Count)
        {
            findings.Add($"The corrected file holds {after.Invoices.Count} invoices, the original {before.Invoices.Count}.");
            return findings;
        }

        foreach (var entry in planned)
        {
            var original = before.Invoices[entry.Index];
            var corrected = after.Invoices[entry.Index];
            CompareInvoice(original, corrected, entry, counted, findings);
        }

        return findings;
    }

    private static void CompareInvoice(ExtractedInvoice original, ExtractedInvoice corrected, PlannedInvoice entry, ExtractedDocument counted, List<string> findings)
    {
        var a = original.Invoice;
        var b = corrected.Invoice;
        var name = a.Number.Value;
        void Differs(string what, object? was, object? now) =>
            findings.Add(string.Create(CultureInfo.InvariantCulture, $"Invoice {name}: {what} reads {Show(now)} instead of {Show(was)}."));

        if (!string.Equals(a.Number.Value, b.Number.Value, StringComparison.Ordinal))
        {
            Differs("the invoice number", a.Number.Value, b.Number.Value);
            return;
        }

        Same("the delivery note number", a.DeliveryNoteNumber, b.DeliveryNoteNumber, Differs);
        Same("the date", a.Date, b.Date, Differs);
        Same("the Incoterm", a.Incoterm, b.Incoterm, Differs);
        Same("the Incoterm place", a.IncotermPlace, b.IncotermPlace, Differs);
        Same("the importer", a.Importer, b.Importer, Differs);
        Same("the delivery address", a.DeliveryAddress, b.DeliveryAddress, Differs);
        Same("the freight", a.Freight, b.Freight, Differs);
        Same("the total value", a.TotalValue, b.TotalValue, Differs);
        if (!a.Items.SequenceEqual(b.Items))
        {
            findings.Add($"Invoice {name}: the item lines read differently.");
        }

        var kinds = entry.Plan.Steps.Select(step => step.Kind).ToHashSet();
        var lines = entry.Group.SelectMany(index => counted.Invoices[index].Invoice.Items);
        Total(kinds.Contains(CorrectionKind.TotalGrossMass), "the total gross mass", a.TotalGrossMass, b.TotalGrossMass, lines.Sum(item => item.GrossMass?.Kilograms ?? 0m), Differs);
        Total(kinds.Contains(CorrectionKind.TotalNetMass), "the total net mass", a.TotalNetMass, b.TotalNetMass, lines.Sum(item => item.NetMass?.Kilograms ?? 0m), Differs);
        Total(
            kinds.Contains(CorrectionKind.GrossMassWithLoadCarriers),
            "the gross mass including load carriers",
            a.GrossMassIncludingLoadCarriers,
            b.GrossMassIncludingLoadCarriers,
            entry.DeclaredGrossMass,
            Differs);
        if (kinds.Contains(CorrectionKind.Packages))
        {
            if (b.Packages != entry.Input.Packages)
            {
                Differs("the packages", entry.Input.Packages, b.Packages);
            }
        }
        else
        {
            Same("the packages", a.Packages, b.Packages, Differs);
        }

        Statement(original, corrected, entry, name, findings);
    }

    private static void Same<T>(string what, T was, T now, Action<string, object?, object?> differs)
    {
        if (!EqualityComparer<T>.Default.Equals(was, now))
        {
            differs(what, was, now);
        }
    }

    // A value that the plan writes has to read as the value that was meant (the printed number has two decimals).
    private static void Total(bool written, string what, Mass? was, Mass? now, decimal expected, Action<string, object?, object?> differs)
    {
        if (!written)
        {
            Same(what, was, now, differs);
        }
        else if (now is null || CorrectionPlanner.Printed(now.Kilograms) != CorrectionPlanner.Printed(expected))
        {
            differs(what, expected.ToString("0.00", CultureInfo.InvariantCulture) + " kg", now?.Kilograms.ToString("0.00", CultureInfo.InvariantCulture) + " kg");
        }
    }

    private static void Statement(ExtractedInvoice original, ExtractedInvoice corrected, PlannedInvoice entry, string name, List<string> findings)
    {
        var steps = entry.Plan.Steps.Where(step => step.Kind is CorrectionKind.ReplaceStatement or CorrectionKind.AddStatement or CorrectionKind.RemoveStatement).ToList();
        var now = Normalize(corrected.PrintedPreferenceStatement);
        var wanted = steps.Count == 0
            ? Normalize(original.PrintedPreferenceStatement)
            : Normalize(string.Concat(steps.SelectMany(step => step.Insertions).Select(insertion => insertion.Text)));
        if (!string.Equals(now, wanted, StringComparison.Ordinal))
        {
            findings.Add($"Invoice {name}: the preference statement reads \"{Shorten(corrected.PrintedPreferenceStatement)}\" instead of \"{Shorten(steps.Count == 0 ? original.PrintedPreferenceStatement : string.Join(' ', steps.SelectMany(step => step.Insertions).Select(insertion => insertion.Text)))}\".");
        }
    }

    private static string Shorten(string? text) => text is null ? string.Empty : text.Length <= 80 ? text : text[..80] + "…";

    private static string Normalize(string? text) =>
        string.Concat((text ?? string.Empty).Where(character => !char.IsWhiteSpace(character))).ToLowerInvariant();

    private static string Show(object? value) => value switch
    {
        null => "nothing",
        Mass mass => mass.Kilograms.ToString("0.00", CultureInfo.InvariantCulture) + " kg",
        _ => string.Create(CultureInfo.InvariantCulture, $"\"{value}\""),
    };
}
