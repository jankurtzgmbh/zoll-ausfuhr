namespace ZollAusfuhr.Application.Corrections;

/// <summary>What the user confirms before the export and what the correction writes from it (specification 9).</summary>
public sealed record CorrectionInput
{
    /// <summary>Gets the number of packages; used only if the invoice prints none.</summary>
    public int? Packages { get; init; }

    /// <summary>Gets a value indicating whether the goods were repacked; it chooses the text of the packages line.</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the number of load carriers; they add to the gross mass unless the invoice prints it.</summary>
    public int LoadCarriers { get; init; }

    /// <summary>Gets the converter with the customs exchange rates of the export; the value limit of the preference statement is in euros.</summary>
    public Domain.Currency.EuroConverter Converter { get; init; } = Domain.Currency.EuroConverter.EuroOnly;

    /// <summary>Gets the global settings; the value limit of the preference statement counts the goods of EU origin only.</summary>
    public Domain.Configuration.GlobalSettings Global { get; init; } = new();

    /// <summary>
    /// Gets a value indicating whether this invoice carries what belongs to the whole declaration: the gross mass including load
    /// carriers and the packages, and a preference statement that no invoice prints. A declaration of several invoices writes them on
    /// one invoice only (the last, where the totals stand), otherwise the sums of the invoices would count them several times.
    /// </summary>
    public bool WriteDeclarationTotals { get; init; } = true;
}
