namespace ZollAusfuhr.Application.Corrections;

/// <summary>What a <see cref="CorrectionStep"/> changes on the invoice.</summary>
public enum CorrectionKind
{
    /// <summary>The printed total gross mass is 0,00 and is replaced by the sum of the lines.</summary>
    TotalGrossMass,

    /// <summary>The printed total net mass is 0,00 and is replaced by the sum of the lines.</summary>
    TotalNetMass,

    /// <summary>The gross mass including load carriers is written (into the blank of its line, or as a new line).</summary>
    GrossMassWithLoadCarriers,

    /// <summary>The number of packages is written as a new line.</summary>
    Packages,

    /// <summary>The printed preference statement is replaced by the text that applies.</summary>
    ReplaceStatement,

    /// <summary>The preference statement is added below the totals.</summary>
    AddStatement,

    /// <summary>The printed preference statement is removed (a movement certificate replaces it).</summary>
    RemoveStatement,
}
