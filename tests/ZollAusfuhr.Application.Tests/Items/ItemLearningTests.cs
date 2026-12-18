using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;
using static ZollAusfuhr.Application.Tests.Validation.ValidationFixtures;

namespace ZollAusfuhr.Application.Tests.Items;

public sealed class ItemLearningTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    [Fact]
    public void NewItemsOfACleanInvoiceAreAdded()
    {
        var (memory, result) = Learn(ItemMemory.Empty, Doc(Invoice()));

        result.ShouldBe(new LearnResult(1, 0, 0, 0));
        result.Changed.ShouldBeTrue();
        var entry = memory.Find("A-1")!;
        entry.HsCode.Value.ShouldBe("94036090");
        entry.Origin.Value.ShouldBe("DE");
        entry.FederalStateOfOrigin!.Value.ShouldBe("08");
        entry.LearnedOn.ShouldBe(Today);
    }

    [Fact]
    public void KnownItemsWithTheSameDataStayUntouched()
    {
        var known = Learn(ItemMemory.Empty, Doc(Invoice())).Memory;

        var (memory, result) = Learn(known, Doc(Invoice()), today: Today.AddDays(5));

        result.ShouldBe(new LearnResult(0, 0, 1, 0));
        result.Changed.ShouldBeFalse();
        memory.Find("A-1")!.LearnedOn.ShouldBe(Today);
    }

    [Fact]
    public void ChangedDataUpdatesTheEntry()
    {
        var known = Learn(ItemMemory.Empty, Doc(Invoice())).Memory;
        var changed = Invoice() with { Items = [Item() with { HsCode = HsCode.TryCreate("94036010").Value }] };

        var (memory, result) = Learn(known, Doc(changed), today: Today.AddDays(5));

        result.ShouldBe(new LearnResult(0, 1, 0, 0));
        memory.Find("A-1")!.HsCode.Value.ShouldBe("94036010");
        memory.Find("A-1")!.LearnedOn.ShouldBe(Today.AddDays(5));
    }

    [Fact]
    public void ItemsWithoutHsCodeOrOriginAreNotLearned()
    {
        var invoice = Invoice() with
        {
            Items = [Item("1") with { HsCode = null }, Item("2") with { Origin = null, FederalStateOfOrigin = null }, Item("3") with { ItemNumber = " " }],
        };

        var (memory, result) = Learn(ItemMemory.Empty, Doc(invoice));

        memory.Count.ShouldBe(0);
        result.ShouldBe(new LearnResult(0, 0, 0, 0));
    }

    [Theory]
    [InlineData(InvoiceStatus.DataMissing)]
    [InlineData(InvoiceStatus.Review)]
    public void InvoicesThatAreNotReadyAreNotUsed(InvoiceStatus status)
    {
        var (memory, result) = Learn(ItemMemory.Empty, Doc(Invoice()), status);

        memory.Count.ShouldBe(0);
        result.Changed.ShouldBeFalse();
    }

    [Fact]
    public void ConflictingDataForOneItemNumberIsSkipped()
    {
        var invoice = Invoice() with
        {
            Items = [Item("1"), Item("2") with { ItemNumber = "a-1", HsCode = HsCode.TryCreate("94036010").Value }, Item("3")],
        };

        var (memory, result) = Learn(ItemMemory.Empty, Doc(invoice));

        memory.Find("A-1").ShouldBeNull();
        memory.Find("A-3")!.HsCode.Value.ShouldBe("94036090");
        result.ShouldBe(new LearnResult(1, 0, 0, 1));
    }

    [Fact]
    public void UnusableItemNumberIsSkippedAndTheRestIsKept()
    {
        var invoice = Invoice() with { Items = [Item("1") with { ItemNumber = "A\u0007B" }, Item("2")] };

        var (memory, result) = Learn(ItemMemory.Empty, Doc(invoice));

        memory.Count.ShouldBe(1);
        result.ShouldBe(new LearnResult(1, 0, 0, 1));
    }

    [Fact]
    public void OnlyReadyInvoicesOfADocumentAreUsed()
    {
        var other = Invoice("1002") with { Items = [Item("1") with { ItemNumber = "B-1" }] };
        var document = Document(Extracted(Invoice()), Extracted(other));
        var check = new InvoiceCheckResult([], [InvoiceStatus.Ready, InvoiceStatus.DataMissing]);

        var learned = ItemLearning.Learn(ItemMemory.Empty, document, check, Today).Value;

        learned.Memory.Entries.Select(entry => entry.ItemNumber).ShouldBe(["A-1"]);
    }

    private static (ItemMemory Memory, LearnResult Result) Learn(
        ItemMemory memory, ExtractedDocument document, InvoiceStatus status = InvoiceStatus.Ready, DateOnly? today = null)
    {
        var check = new InvoiceCheckResult([], [.. document.Invoices.Select(_ => status)]);
        return ItemLearning.Learn(memory, document, check, today ?? Today).Value;
    }

    private static ExtractedDocument Doc(Invoice invoice) => Document(Extracted(invoice));
}
