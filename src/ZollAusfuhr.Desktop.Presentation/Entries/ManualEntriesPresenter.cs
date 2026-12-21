using System.Globalization;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Entries;

/// <summary>
/// The dialog „Angaben ergänzen“ (plan D6): works out which entries to ask for from the check of a document, and turns what the user typed into a
/// <see cref="ManualInput"/> or a list of problems. The check itself runs again after „Übernehmen“; nothing is decided here beyond the format of
/// the values.
/// </summary>
public static class ManualEntriesPresenter
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Works out what the dialog shows for a document.</summary>
    /// <param name="fileName">The file name of the document.</param>
    /// <param name="check">What the check of the document found; it carries the hints.</param>
    /// <param name="current">What was given before.</param>
    public static ManualEntriesLayout Layout(string fileName, DocumentCheck check, ManualInput current)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(current);
        var hints = check.Hints ?? new ManualEntryHints();
        var locations = new List<string> { DesktopText.Get("Entries_DefaultLocation") };
        locations.AddRange(hints.GoodsLocations);
        var locationIndex = string.IsNullOrEmpty(current.GoodsLocation) ? 0 : Math.Max(0, locations.FindIndex(1, name => name == current.GoodsLocation));
        var multiple = hints.Invoices.Count > 1;

        var statements = new List<StatementRow>();
        var masses = new List<NetMassRow>();
        foreach (var invoice in hints.Invoices)
        {
            var own = current.PreferenceStatements.LastOrDefault(entry => entry.Invoice == invoice.Number) ?? current.PreferenceStatements.LastOrDefault(entry => entry.Invoice is null);
            statements.Add(new StatementRow(invoice.Number, invoice.Destination ?? string.Empty, invoice.DefaultStatement ?? string.Empty, own?.Text ?? string.Empty));
            foreach (var item in invoice.Items)
            {
                var given = current.NetMasses.LastOrDefault(entry => entry.Position == item.Position && (entry.Invoice is null ? !multiple : entry.Invoice == invoice.Number));
                if (!item.HasNetMass || given is not null)
                {
                    masses.Add(new NetMassRow(invoice.Number, item.Position, item.Description ?? string.Empty, given is null ? string.Empty : Number(given.Kilograms)));
                }
            }
        }

        var declarations = new List<DeclarationRow>();
        if (hints.DeclarationPerInvoice)
        {
            foreach (var invoice in hints.Invoices)
            {
                var given = current.PerInvoice.LastOrDefault(entry => entry.Invoice == invoice.Number);
                declarations.Add(new DeclarationRow(
                    invoice.Number,
                    given?.Packages?.ToString(German) ?? string.Empty,
                    given?.LoadCarriers?.ToString(German) ?? string.Empty,
                    given?.Freight is { } amount ? amount.ToString("0.##", German) : string.Empty,
                    invoice.PackagesMissing && given?.Packages is null,
                    invoice.LoadCarriersMissing && given?.LoadCarriers is null));
            }
        }

        var focus = declarations.Count > 0
            ? declarations.Any(row => row.PackagesMissing) || !declarations.Any(row => row.LoadCarriersMissing) ? EntryField.DeclarationPackages : EntryField.DeclarationLoadCarriers
            : hints.PackagesMissing || (!hints.LoadCarriersMissing && !hints.ExitCustomsOfficeMissing && masses.Count == 0)
            ? EntryField.Packages
            : hints.LoadCarriersMissing ? EntryField.LoadCarriers
            : hints.ExitCustomsOfficeMissing ? EntryField.ExitCustomsOffice : EntryField.NetMass;
        return new ManualEntriesLayout
        {
            Title = DesktopText.Format("Entries_Title", fileName),
            PackagesMissing = declarations.Count == 0 && hints.PackagesMissing && current.Packages is null,
            LoadCarriersMissing = declarations.Count == 0 && hints.LoadCarriersMissing && current.LoadCarriers is null,
            ExitCustomsOfficeMissing = hints.ExitCustomsOfficeMissing && string.IsNullOrEmpty(current.ExitCustomsOffice),
            Packages = current.Packages?.ToString(German) ?? string.Empty,
            Repacked = current.Repacked,
            LoadCarriers = current.LoadCarriers?.ToString(German) ?? string.Empty,
            Freight = current.Freight is { } freight ? freight.ToString("0.##", German) : string.Empty,
            ExitCustomsOffice = current.ExitCustomsOffice ?? string.Empty,
            GoodsLocations = locations,
            GoodsLocationIndex = locationIndex,
            Declarations = declarations,
            Statements = statements,
            NetMasses = masses,
            FirstFocus = focus,
        };
    }

    /// <summary>Checks the format of what the user typed and turns it into the input of the document.</summary>
    /// <param name="layout">What the dialog showed.</param>
    /// <param name="draft">What the fields held.</param>
    public static ManualEntriesResult Validate(ManualEntriesLayout layout, ManualEntriesDraft draft)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(draft);
        var problems = new List<EntryProblem>();
        var packages = ParseCount(draft.Packages, EntryField.Packages, 0, atLeast: 1, problems);
        var carriers = ParseCount(draft.LoadCarriers, EntryField.LoadCarriers, 0, atLeast: 0, problems);

        decimal? freight = null;
        if (!string.IsNullOrWhiteSpace(draft.Freight))
        {
            if (TryParseDecimal(draft.Freight, out var amount) && amount >= 0m)
            {
                freight = amount;
            }
            else
            {
                problems.Add(new EntryProblem(EntryField.Freight, 0, DesktopText.Get("Entries_FreightInvalid")));
            }
        }

        var perInvoice = new List<InvoiceEntry>();
        for (var row = 0; row < layout.Declarations.Count; row++)
        {
            var typed = row < draft.Declarations.Count ? draft.Declarations[row] : new DeclarationDraft(string.Empty, string.Empty, string.Empty);
            var rowPackages = ParseCount(typed.Packages, EntryField.DeclarationPackages, row, atLeast: 1, problems);
            var rowCarriers = ParseCount(typed.LoadCarriers, EntryField.DeclarationLoadCarriers, row, atLeast: 0, problems);
            decimal? rowFreight = null;
            if (!string.IsNullOrWhiteSpace(typed.Freight))
            {
                if (TryParseDecimal(typed.Freight, out var amount) && amount >= 0m)
                {
                    rowFreight = amount;
                }
                else
                {
                    problems.Add(new EntryProblem(EntryField.DeclarationFreight, row, DesktopText.Get("Entries_FreightInvalid")));
                }
            }

            if (rowPackages is not null || rowCarriers is not null || rowFreight is not null)
            {
                perInvoice.Add(new InvoiceEntry(layout.Declarations[row].Invoice, rowPackages, rowCarriers, rowFreight));
            }
        }

        string? office = null;
        if (!string.IsNullOrWhiteSpace(draft.ExitCustomsOffice))
        {
            var parsed = CustomsOfficeNumber.TryCreate(draft.ExitCustomsOffice);
            if (parsed.IsSuccess)
            {
                office = parsed.Value.Value;
            }
            else
            {
                problems.Add(new EntryProblem(EntryField.ExitCustomsOffice, 0, DesktopText.Get("Entries_OfficeInvalid")));
            }
        }

        var statements = new List<PreferenceStatementEntry>();
        for (var row = 0; row < layout.Statements.Count; row++)
        {
            var text = row < draft.Statements.Count ? draft.Statements[row] : string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (!ManualPreferenceStatement.IsUsable(text))
            {
                problems.Add(new EntryProblem(EntryField.Statement, row, DesktopText.Format("Entries_StatementInvalid", ManualPreferenceStatement.MaxLength)));
                continue;
            }

            // The default text typed in again is no entry: the destination's text stays the one the settings give.
            var normal = ManualPreferenceStatement.Normalize(text);
            if (!string.Equals(normal, ManualPreferenceStatement.Normalize(layout.Statements[row].DefaultText), StringComparison.Ordinal))
            {
                statements.Add(new PreferenceStatementEntry(layout.Statements[row].Invoice, normal));
            }
        }

        var masses = new List<ItemNetMassEntry>();
        for (var row = 0; row < layout.NetMasses.Count; row++)
        {
            var text = row < draft.NetMasses.Count ? draft.NetMasses[row] : string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (TryParseDecimal(text, out var kilograms) && kilograms > 0m)
            {
                masses.Add(new ItemNetMassEntry(layout.NetMasses[row].Invoice, layout.NetMasses[row].Position, kilograms));
            }
            else
            {
                problems.Add(new EntryProblem(EntryField.NetMass, row, DesktopText.Get("Entries_NetMassInvalid")));
            }
        }

        if (problems.Count > 0)
        {
            return new ManualEntriesResult(null, problems);
        }

        var location = draft.GoodsLocationIndex > 0 && draft.GoodsLocationIndex < layout.GoodsLocations.Count ? layout.GoodsLocations[draft.GoodsLocationIndex] : null;
        return new ManualEntriesResult(
            new ManualInput
            {
                Packages = packages,
                Repacked = draft.Repacked,
                LoadCarriers = carriers,
                Freight = freight,
                NetMasses = masses,
                ExitCustomsOffice = office,
                GoodsLocation = location,
                PreferenceStatements = statements,
                PerInvoice = perInvoice,
            },
            []);
    }

    private static int? ParseCount(string text, EntryField field, int index, int atLeast, List<EntryProblem> problems)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (int.TryParse(text.Trim(), NumberStyles.None, German, out var value) && value >= atLeast && value <= 99999)
        {
            return value;
        }

        problems.Add(new EntryProblem(
            field, index, DesktopText.Get(field is EntryField.Packages or EntryField.DeclarationPackages ? "Entries_PackagesInvalid" : "Entries_CarriersInvalid")));
        return null;
    }

    // German input: the comma is the decimal sign. A dot counts as a decimal point (like on the command line) only if it is the only one and
    // not followed by exactly three digits: "1.234" could be 1,234 or 1234, and a wrong mass must not pass silently, so it is refused.
    private static bool TryParseDecimal(string text, out decimal value)
    {
        var trimmed = text.Trim();
        value = 0m;
        if (trimmed.Contains(',', StringComparison.Ordinal))
        {
            // With a comma, dots can only be thousands separators.
            return decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, German, out value);
        }

        var dot = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (dot < 0)
        {
            return decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint, German, out value);
        }

        var unambiguous = trimmed.Count(c => c == '.') == 1 && trimmed.Length - dot - 1 != 3;
        return unambiguous && decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    private static string Number(decimal value) => value.ToString("0.###", German);
}
