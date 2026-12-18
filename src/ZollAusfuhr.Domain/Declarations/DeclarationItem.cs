using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>One customs item of a declaration: all invoice lines with the same commodity code, origin and federal state.</summary>
public sealed record DeclarationItem
{
    /// <summary>Federal state code for goods that do not originate in Germany.</summary>
    public const string ForeignFederalState = "99";

    /// <summary>Gets the item number in the declaration, starting at 1.</summary>
    public required int Number { get; init; }

    /// <summary>Gets the commodity code.</summary>
    public required HsCode HsCode { get; init; }

    /// <summary>Gets the country of origin.</summary>
    public required CountryCode Origin { get; init; }

    /// <summary>Gets the federal state of origin (<c>01</c>–<c>16</c>), or <see cref="ForeignFederalState"/> for foreign goods.</summary>
    public required string FederalState { get; init; }

    /// <summary>Gets the goods description: the descriptions of the lines, separated by commas.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the value of the item in the invoice currency.</summary>
    public required Money Value { get; init; }

    /// <summary>Gets the statistical value in whole euros.</summary>
    public required int StatisticalValue { get; init; }

    /// <summary>Gets the previous procedure: <c>00</c> for goods of EU origin, otherwise <c>40</c>.</summary>
    public required string PreviousProcedure { get; init; }

    /// <summary>Gets the net mass, including the lines without a value that belong to the item.</summary>
    public required Mass NetMass { get; init; }

    /// <summary>Gets the gross mass; the total gross mass is declared at item 1, the others have none.</summary>
    public required Mass GrossMass { get; init; }

    /// <summary>Gets the number of packages; all packages are declared at item 1, the others have none.</summary>
    public required int Packages { get; init; }

    /// <summary>Gets the quantity in the special unit, or <see langword="null"/> if the commodity code needs none.</summary>
    public int? SpecialUnitQuantity { get; init; }

    /// <summary>Gets the positions of the invoice lines that make up this item, for tracing.</summary>
    public IReadOnlyList<string> SourcePositions { get; init; } = [];
}
