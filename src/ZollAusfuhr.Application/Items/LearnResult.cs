namespace ZollAusfuhr.Application.Items;

/// <summary>What learning from a document changed in the item memory.</summary>
/// <param name="Added">Item numbers that were new.</param>
/// <param name="Updated">Item numbers whose remembered data changed.</param>
/// <param name="Unchanged">Item numbers that were already remembered with the same data.</param>
/// <param name="Skipped">Item numbers that were not stored because the document prints different data for them.</param>
public sealed record LearnResult(int Added, int Updated, int Unchanged, int Skipped)
{
    /// <summary>Gets a value indicating whether the memory has to be saved.</summary>
    public bool Changed => Added + Updated > 0;
}
