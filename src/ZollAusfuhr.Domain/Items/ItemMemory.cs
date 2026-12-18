using System.Collections.Frozen;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Items;

/// <summary>
/// The commodity codes and origins a tenant has used per item number. Item numbers are compared without regard
/// to case. The collection is immutable: changes return a new instance.
/// </summary>
public sealed class ItemMemory
{
    /// <summary>The longest item number that is stored.</summary>
    public const int ItemNumberMaxLength = 70;

    /// <summary>The largest number of entries one tenant can store (keeps the file within its size limit).</summary>
    public const int MaxEntries = 20_000;

    /// <summary>Message key: the item number is empty, too long or contains control characters. Argument: the item number.</summary>
    public const string ItemNumberInvalidMessageKey = "ItemMemory_ItemNumberInvalid";

    /// <summary>Message key: the memory is full. Argument: the limit.</summary>
    public const string FullMessageKey = "ItemMemory_Full";

    private readonly FrozenDictionary<string, ItemMemoryEntry> _entries;

    private ItemMemory(IEnumerable<ItemMemoryEntry> entries)
    {
        _entries = entries.ToFrozenDictionary(entry => entry.ItemNumber, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets a memory without entries.</summary>
    public static ItemMemory Empty { get; } = new([]);

    /// <summary>Gets the number of entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets the entries ordered by item number.</summary>
    public IReadOnlyList<ItemMemoryEntry> Entries => [.. _entries.Values.OrderBy(entry => entry.ItemNumber, StringComparer.OrdinalIgnoreCase).ThenBy(entry => entry.ItemNumber, StringComparer.Ordinal)];

    /// <summary>Creates a memory from entries, for example when loading a file.</summary>
    /// <param name="entries">The entries; item numbers must be valid and unique.</param>
    /// <returns>The memory, or an error for the first invalid or duplicate item number.</returns>
    public static Result<ItemMemory> TryCreate(IEnumerable<ItemMemoryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var list = new List<ItemMemoryEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (!IsValidItemNumber(entry.ItemNumber) || !seen.Add(entry.ItemNumber))
            {
                return OperationError.Create(ErrorKind.Invalid, ItemNumberInvalidMessageKey, entry.ItemNumber);
            }

            list.Add(entry);
        }

        return list.Count > MaxEntries
            ? OperationError.Create(ErrorKind.TooLarge, FullMessageKey, MaxEntries)
            : new ItemMemory(list);
    }

    /// <summary>Finds the entry of an item number.</summary>
    /// <param name="itemNumber">The item number; surrounding spaces are ignored.</param>
    /// <returns>The entry, or <see langword="null"/> if nothing is remembered.</returns>
    public ItemMemoryEntry? Find(string? itemNumber) =>
        itemNumber is not null && _entries.TryGetValue(itemNumber.Trim(), out var entry) ? entry : null;

    /// <summary>Stores an entry; an existing entry for the same item number is replaced.</summary>
    /// <param name="entry">The entry. Its item number is trimmed.</param>
    /// <returns>The new memory, or an error if the item number is invalid or the memory is full.</returns>
    public Result<ItemMemory> Remember(ItemMemoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var trimmed = entry with { ItemNumber = entry.ItemNumber.Trim() };
        if (!IsValidItemNumber(trimmed.ItemNumber))
        {
            return OperationError.Create(ErrorKind.Invalid, ItemNumberInvalidMessageKey, trimmed.ItemNumber);
        }

        var others = _entries.Values.Where(other => !string.Equals(other.ItemNumber, trimmed.ItemNumber, StringComparison.OrdinalIgnoreCase));
        var next = new List<ItemMemoryEntry>(others) { trimmed };
        return next.Count > MaxEntries
            ? OperationError.Create(ErrorKind.TooLarge, FullMessageKey, MaxEntries)
            : new ItemMemory(next);
    }

    /// <summary>Removes the entry of an item number.</summary>
    /// <param name="itemNumber">The item number.</param>
    /// <returns>The new memory, or <see langword="null"/> if nothing was remembered for the item number.</returns>
    public ItemMemory? Forget(string? itemNumber)
    {
        var key = itemNumber?.Trim();
        return key is null || !_entries.ContainsKey(key)
            ? null
            : new ItemMemory(_entries.Values.Where(entry => !string.Equals(entry.ItemNumber, key, StringComparison.OrdinalIgnoreCase)));
    }

    private static bool IsValidItemNumber(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= ItemNumberMaxLength
        && value == value.Trim()
        && !value.Any(char.IsControl);
}
