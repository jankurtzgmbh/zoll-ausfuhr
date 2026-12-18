namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>How a value differs between the expected and the actual file.</summary>
public enum ExpDatDifferenceKind
{
    /// <summary>Both files have the element, with different values.</summary>
    Changed,

    /// <summary>The element is in the expected file only.</summary>
    MissingInActual,

    /// <summary>The element is in the actual file only.</summary>
    OnlyInActual,
}

/// <summary>One difference between two <c>E_EXP_DAT</c> files.</summary>
/// <param name="Path">The place of the element, e.g. <c>ExpDatDataSet/ExpDatKopfListe/im80ExpDatKopf/ja10Bestimmungsland</c>; repeated list entries carry a 1-based index.</param>
/// <param name="Kind">How the value differs.</param>
/// <param name="Expected">The value in the expected file; <see langword="null"/> if the element is missing there.</param>
/// <param name="Actual">The value in the actual file; <see langword="null"/> if the element is missing there.</param>
/// <param name="DeviationCode">The code of the intended deviation (see <c>docs/xml-deviations.md</c>) that explains the difference; <see langword="null"/> if none does.</param>
public sealed record ExpDatDifference(string Path, ExpDatDifferenceKind Kind, string? Expected, string? Actual, string? DeviationCode)
{
    /// <summary>Gets a value indicating whether a decided deviation explains the difference.</summary>
    public bool IsIntended => DeviationCode is not null;
}
