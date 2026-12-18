using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonItemMemoryRepositoryTests : IDisposable
{
    private const string File = "tenants/MUSTER/data/item-customs-data.json";

    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private readonly TempFolder _folder = TempFolder.WithSamples();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task MissingFileGivesAnEmptyMemoryWithRevisionZero()
    {
        var stored = (await Repository().LoadAsync(Muster, CancellationToken.None)).Value;

        stored.Value.Count.ShouldBe(0);
        stored.Revision.ShouldBe(0);
    }

    [Fact]
    public async Task SavedMemoryIsLoadedAgainAndTheRevisionCountsUp()
    {
        var repository = Repository();
        var memory = ItemMemory.Empty.Remember(Entry("A-1", "08")).Value.Remember(Entry("B-1", null)).Value;

        (await repository.SaveAsync(Muster, memory, 0, CancellationToken.None)).Value.ShouldBe(1);
        (await repository.SaveAsync(Muster, memory, 1, CancellationToken.None)).Value.ShouldBe(2);
        var loaded = (await repository.LoadAsync(Muster, CancellationToken.None)).Value;

        loaded.Revision.ShouldBe(2);
        loaded.Value.Entries.ShouldBe(memory.Entries);
        System.IO.File.Exists(System.IO.Path.Combine(_folder.Path, File)).ShouldBeTrue();
    }

    [Fact]
    public async Task FileUsesReadableCamelCaseNames()
    {
        var memory = ItemMemory.Empty.Remember(Entry("A-1", "08")).Value;

        await Repository().SaveAsync(Muster, memory, 0, CancellationToken.None);
        var text = await System.IO.File.ReadAllTextAsync(System.IO.Path.Combine(_folder.Path, File), TestContext.Current.CancellationToken);

        text.ShouldContain("\"schemaVersion\": 1");
        text.ShouldContain("\"itemNumber\": \"A-1\"");
        text.ShouldContain("\"hsCode\": \"94036090\"");
        text.ShouldContain("\"federalStateOfOrigin\": \"08\"");
        text.ShouldContain("\"learnedOn\": \"2026-12-18\"");
    }

    [Fact]
    public async Task SavingWithAStaleRevisionIsAConflict()
    {
        var repository = Repository();
        await repository.SaveAsync(Muster, ItemMemory.Empty, 0, CancellationToken.None);

        var result = await repository.SaveAsync(Muster, ItemMemory.Empty, 0, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Conflict);
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"itemNumber":"A","hsCode":"123","origin":"DE","learnedOn":"2026-12-18"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"itemNumber":"A","hsCode":"94036090","origin":"Deutschland","learnedOn":"2026-12-18"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"itemNumber":"A","hsCode":"94036090","origin":"DE","federalStateOfOrigin":"99","learnedOn":"2026-12-18"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"itemNumber":"A","hsCode":"94036090","origin":"DE","learnedOn":"18.12.2026"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"hsCode":"94036090","origin":"DE","learnedOn":"2026-12-18"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[{"itemNumber":"A","hsCode":"94036090","origin":"DE","learnedOn":"2026-12-18"},{"itemNumber":"a","hsCode":"94036090","origin":"DE","learnedOn":"2026-12-18"}]}""")]
    [InlineData("""{"schemaVersion":1,"revision":1,"items":[],"extra":1}""")]
    public async Task InvalidContentIsRejected(string json)
    {
        _folder.Write(File, json);

        var result = await Repository().LoadAsync(Muster, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    public async Task NewerSchemaVersionIsRefused()
    {
        _folder.Write(File, """{"schemaVersion":2,"revision":1,"items":[]}""");

        (await Repository().LoadAsync(Muster, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Unsupported);
    }

    [Fact]
    public async Task FileMayHoldMoreThanTheSettingsFileLimit()
    {
        var entries = Enumerable.Range(0, 3000).Select(i => Entry("ARTICLE-" + i, "08"));
        var memory = ItemMemory.TryCreate(entries).Value;
        var repository = Repository();

        (await repository.SaveAsync(Muster, memory, 0, CancellationToken.None)).IsSuccess.ShouldBeTrue();

        (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value.Count.ShouldBe(3000);
    }

    private JsonItemMemoryRepository Repository() => new(Stores.Options(_folder), TimeProvider.System);

    private static ItemMemoryEntry Entry(string number, string? state) => new()
    {
        ItemNumber = number,
        HsCode = HsCode.TryCreate("94036090").Value,
        Origin = CountryCode.TryCreate("DE").Value,
        FederalStateOfOrigin = state is null ? null : FederalStateCode.TryCreate(state).Value,
        LearnedOn = new DateOnly(2026, 12, 18),
    };
}
