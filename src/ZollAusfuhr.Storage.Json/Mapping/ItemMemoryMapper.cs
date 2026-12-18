using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

internal static class ItemMemoryMapper
{
    public static ItemMemory ToDomain(ItemMemoryDto dto)
    {
        var entries = new List<ItemMemoryEntry>();
        var items = dto.Items ?? [];
        for (var index = 0; index < items.Count; index++)
        {
            entries.Add(ToEntry(items[index], $"items[{index}]"));
        }

        var memory = ItemMemory.TryCreate(entries);
        return memory.IsSuccess ? memory.Value : throw new MappingException("items");
    }

    public static ItemMemoryDto ToDto(ItemMemory memory, int schemaVersion, long revision) => new()
    {
        SchemaVersion = schemaVersion,
        Revision = revision,
        Items =
        [
            .. memory.Entries.Select(entry => new ItemMemoryEntryDto
            {
                ItemNumber = entry.ItemNumber,
                HsCode = entry.HsCode.Value,
                Origin = entry.Origin.Value,
                FederalStateOfOrigin = entry.FederalStateOfOrigin?.Value,
                LearnedOn = TextValues.Format(entry.LearnedOn),
            }),
        ],
    };

    private static ItemMemoryEntry ToEntry(ItemMemoryEntryDto dto, string field)
    {
        var hs = HsCode.TryCreate(dto.HsCode);
        var origin = CountryCode.TryCreate(dto.Origin);
        var state = dto.FederalStateOfOrigin is null ? null : FederalStateCode.TryCreate(dto.FederalStateOfOrigin);
        return new ItemMemoryEntry
        {
            ItemNumber = dto.ItemNumber ?? throw new MappingException($"{field}.itemNumber"),
            HsCode = hs.IsSuccess ? hs.Value : throw new MappingException($"{field}.hsCode"),
            Origin = origin.IsSuccess ? origin.Value : throw new MappingException($"{field}.origin"),
            FederalStateOfOrigin = state is null ? null : state.IsSuccess ? state.Value : throw new MappingException($"{field}.federalStateOfOrigin"),
            LearnedOn = TextValues.Date(dto.LearnedOn ?? throw new MappingException($"{field}.learnedOn"), $"{field}.learnedOn"),
        };
    }
}
