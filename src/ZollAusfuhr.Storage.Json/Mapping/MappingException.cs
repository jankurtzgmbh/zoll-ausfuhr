namespace ZollAusfuhr.Storage.Json.Mapping;

/// <summary>A value in a file has the wrong format; converted to an error result by the repository.</summary>
internal sealed class MappingException(string field) : Exception(field)
{
    public string Field { get; } = field;
}
