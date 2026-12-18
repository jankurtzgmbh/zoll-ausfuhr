using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Items;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;
using static ZollAusfuhr.Application.Tests.Validation.ValidationFixtures;

namespace ZollAusfuhr.Application.Tests.Items;

public sealed class ItemMemoryServiceTests
{
    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;

    private readonly InMemoryItemMemoryRepository _repository = new();
    private readonly InMemoryTenantRepository _tenants = new();
    private readonly ItemMemoryService _service;

    public ItemMemoryServiceTests()
    {
        _tenants.Tenants[Muster] = Samples.Tenant("MUSTER");

        // 2026-12-31 23:30 UTC is already January 1st in Germany.
        _service = new ItemMemoryService(_repository, _tenants, new FixedTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task SetStoresTheItemWithGermanDate()
    {
        var result = await Set("A-1");

        result.IsSuccess.ShouldBeTrue();
        var entry = _repository.Stored[Muster].Memory.Find("A-1")!;
        entry.LearnedOn.ShouldBe(new DateOnly(2027, 1, 1));
        entry.FederalStateOfOrigin!.Value.ShouldBe("08");
        _repository.Stored[Muster].Revision.ShouldBe(1);
    }

    [Fact]
    public async Task ListReturnsTheEntriesInOrder()
    {
        await Set("B");
        await Set("A");

        var listed = await _service.ListAsync(Muster, CancellationToken.None);

        listed.Value.Select(entry => entry.ItemNumber).ShouldBe(["A", "B"]);
    }

    [Fact]
    public async Task ForgetRemovesTheItem()
    {
        await Set("A");

        (await _service.ForgetAsync(Muster, "a", CancellationToken.None)).IsSuccess.ShouldBeTrue();

        _repository.Stored[Muster].Memory.Count.ShouldBe(0);
    }

    [Fact]
    public async Task ForgetOfAnUnknownItemFailsWithoutSaving()
    {
        var result = await _service.ForgetAsync(Muster, "A", CancellationToken.None);

        result.Error!.MessageKey.ShouldBe(ItemMemoryMessageKeys.NotRemembered);
        _repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UnknownTenantIsNotTouched()
    {
        var other = TenantId.TryCreate("OTHER").Value;

        (await _service.ListAsync(other, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.NotFound);
        (await _service.SetAsync(other, "A", HsCode.TryCreate("94036090").Value, CountryCode.TryCreate("DE").Value, null, CancellationToken.None))
            .Error!.Kind.ShouldBe(ErrorKind.NotFound);
        _repository.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetRejectsAnInvalidItemNumber()
    {
        var result = await Set(" ");

        result.Error!.MessageKey.ShouldBe(Domain.Items.ItemMemory.ItemNumberInvalidMessageKey);
        _repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task LearnSavesOnlyWhenSomethingChanged()
    {
        var report = Report();

        var first = (await _service.LearnAsync(Muster, report, CancellationToken.None)).Value;
        var second = (await _service.LearnAsync(Muster, report, CancellationToken.None)).Value;

        first.ShouldBe(new LearnResult(1, 0, 0, 0));
        second.ShouldBe(new LearnResult(0, 0, 1, 0));
        _repository.SaveCount.ShouldBe(1);
    }

    private Task<Result> Set(string number) => _service.SetAsync(
        Muster, number, HsCode.TryCreate("94036090").Value, CountryCode.TryCreate("DE").Value, FederalStateCode.TryCreate("08").Value, CancellationToken.None);

    private static InvoiceCheckReport Report()
    {
        var document = Document(Extracted(Invoice()));
        var read = new InvoiceReadResult(Domain.Layouts.LayoutProfileId.TryCreate("standard").Value, document, Tenant(), Global);
        return new InvoiceCheckReport(read, new InvoiceCheckResult([], [InvoiceStatus.Ready]));
    }
}
