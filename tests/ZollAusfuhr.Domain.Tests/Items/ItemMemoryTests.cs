using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.Items;

public sealed class ItemMemoryTests
{
    private static readonly DateOnly Day = new(2026, 12, 18);

    [Fact]
    public void EmptyMemoryFindsNothing()
    {
        ItemMemory.Empty.Count.ShouldBe(0);
        ItemMemory.Empty.Find("A-1").ShouldBeNull();
        ItemMemory.Empty.Find(null).ShouldBeNull();
    }

    [Fact]
    public void RememberedItemIsFoundWithoutRegardToCaseAndSpaces()
    {
        var memory = ItemMemory.Empty.Remember(Entry("  Ab-1 ")).Value;

        memory.Find("ab-1")!.ItemNumber.ShouldBe("Ab-1");
        memory.Find(" AB-1 ").ShouldNotBeNull();
        memory.Find("AB-2").ShouldBeNull();
    }

    [Fact]
    public void RememberingAgainReplacesTheEntryAndKeepsTheOthers()
    {
        var first = ItemMemory.Empty.Remember(Entry("A")).Value.Remember(Entry("B")).Value;

        var next = first.Remember(Entry("a", hs: "94036010")).Value;

        next.Count.ShouldBe(2);
        next.Find("A")!.HsCode.Value.ShouldBe("94036010");
        first.Find("A")!.HsCode.Value.ShouldBe("94036090");
    }

    [Fact]
    public void EntriesAreOrderedByItemNumber()
    {
        var memory = ItemMemory.Empty.Remember(Entry("b")).Value.Remember(Entry("A")).Value.Remember(Entry("C")).Value;

        memory.Entries.Select(entry => entry.ItemNumber).ShouldBe(["A", "b", "C"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A\nB")]
    public void InvalidItemNumbersAreRejected(string number)
    {
        var result = ItemMemory.Empty.Remember(Entry(number));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.MessageKey.ShouldBe(ItemMemory.ItemNumberInvalidMessageKey);
    }

    [Fact]
    public void TooLongItemNumberIsRejected()
    {
        ItemMemory.Empty.Remember(Entry(new string('x', ItemMemory.ItemNumberMaxLength))).IsSuccess.ShouldBeTrue();
        ItemMemory.Empty.Remember(Entry(new string('x', ItemMemory.ItemNumberMaxLength + 1))).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void ForgetRemovesOneEntryOrReturnsNull()
    {
        var memory = ItemMemory.Empty.Remember(Entry("A")).Value.Remember(Entry("B")).Value;

        memory.Forget("a")!.Entries.Select(entry => entry.ItemNumber).ShouldBe(["B"]);
        memory.Forget("C").ShouldBeNull();
        memory.Count.ShouldBe(2);
    }

    [Fact]
    public void CreateRejectsDuplicatesWithDifferentCase()
    {
        var result = ItemMemory.TryCreate([Entry("A"), Entry("a")]);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    public void CreateRejectsMoreEntriesThanTheLimit()
    {
        var entries = Enumerable.Range(0, ItemMemory.MaxEntries + 1).Select(i => Entry("N" + i));

        ItemMemory.TryCreate(entries).Error!.MessageKey.ShouldBe(ItemMemory.FullMessageKey);
    }

    [Fact]
    public void SameCustomsDataIgnoresNumberAndDate()
    {
        var entry = Entry("A");

        entry.HasSameCustomsData(entry with { ItemNumber = "B", LearnedOn = Day.AddDays(1) }).ShouldBeTrue();
        entry.HasSameCustomsData(entry with { FederalStateOfOrigin = FederalStateCode.TryCreate("05").Value }).ShouldBeFalse();
        entry.HasSameCustomsData(entry with { Origin = CountryCode.TryCreate("PL").Value }).ShouldBeFalse();
    }

    private static ItemMemoryEntry Entry(string number, string hs = "94036090") => new()
    {
        ItemNumber = number,
        HsCode = HsCode.TryCreate(hs).Value,
        Origin = CountryCode.TryCreate("DE").Value,
        FederalStateOfOrigin = FederalStateCode.TryCreate("08").Value,
        LearnedOn = Day,
    };
}
