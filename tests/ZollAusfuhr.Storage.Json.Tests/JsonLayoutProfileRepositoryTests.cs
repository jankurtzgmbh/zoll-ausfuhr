using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonLayoutProfileRepositoryTests : IDisposable
{
    private const string SampleFile = "tenants/MUSTER/layouts/standard-invoice-v1.layout.json";

    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private static readonly LayoutProfileId Standard = LayoutProfileId.TryCreate("standard-invoice-v1").Value;
    private readonly TempFolder _folder = TempFolder.WithSamples();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task SampleProfileLoadsAndValidatesClean()
    {
        var stored = (await Repository().LoadAsync(Muster, Standard, CancellationToken.None)).Value;

        stored.Revision.ShouldBe(1);
        stored.StorageIssues.ShouldBeEmpty();
        var profile = stored.Value;
        profile.Id.ShouldBe(Standard);
        profile.DisplayName.ShouldBe("Handelsrechnung Standard");
        profile.HeaderFields.Count.ShouldBe(9);
        profile.AmountSeparator.ShouldBe(DecimalSeparator.Comma);
        profile.ItemWeightSeparator.ShouldBe(DecimalSeparator.Point);
        profile.ItemTable.PreferentialMark.ShouldBe("EU");
        profile.ItemTable.OriginMinLeft.ShouldBe(350);
        LayoutProfileValidator.Validate(profile).ShouldBeEmpty();
    }

    [Fact]
    public async Task SampleTenantRefersToAnExistingProfile()
    {
        var tenant = (await Stores.Tenants(_folder).LoadAsync(Muster, CancellationToken.None)).Value.Value;
        var ids = (await Repository().ListAsync(Muster, CancellationToken.None)).Value;

        ids.Select(id => id.Value).ShouldBe(tenant.Layouts);
    }

    [Fact]
    public async Task ListIgnoresOtherFilesAndUnsafeNames()
    {
        _folder.Write("tenants/MUSTER/layouts/notiz.txt", "x");
        _folder.Write("tenants/MUSTER/layouts/mit leerzeichen.layout.json", "{}");
        _folder.Write("tenants/MUSTER/layouts/zweites.layout.json", "{}");

        var ids = (await Repository().ListAsync(Muster, CancellationToken.None)).Value;

        ids.Select(id => id.Value).ShouldBe(["standard-invoice-v1", "zweites"]);
    }

    [Fact]
    public async Task TenantWithoutLayoutFolderHasNoProfiles()
    {
        var other = TenantId.TryCreate("OHNE").Value;

        (await Repository().ListAsync(other, CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveIncrementsRevisionAndRoundTrips()
    {
        var repository = Repository();
        var profile = (await repository.LoadAsync(Muster, Standard, CancellationToken.None)).Value.Value;
        var changed = profile with
        {
            DisplayName = "Geändert",
            ItemWeightSeparator = DecimalSeparator.Comma,
            ItemTable = profile.ItemTable with { RowStartMaxLeft = 90.5 },
        };

        var revision = await repository.SaveAsync(Muster, changed, 1, CancellationToken.None);
        var reloaded = (await repository.LoadAsync(Muster, Standard, CancellationToken.None)).Value;

        revision.Value.ShouldBe(2);
        reloaded.Revision.ShouldBe(2);
        reloaded.Value.DisplayName.ShouldBe("Geändert");
        reloaded.Value.ItemWeightSeparator.ShouldBe(DecimalSeparator.Comma);
        reloaded.Value.ItemTable.ShouldBe(changed.ItemTable);
        reloaded.Value.Addresses.ShouldBe(profile.Addresses);
        reloaded.Value.Statement.ShouldBe(profile.Statement);
        reloaded.Value.HeaderFields.ShouldBe(profile.HeaderFields);
        reloaded.Value.IgnorePatterns.ShouldBe(profile.IgnorePatterns);
        reloaded.Value.Fingerprint.ShouldBe(profile.Fingerprint);
    }

    [Fact]
    public async Task NewProfileIsCreatedWithRevisionOne()
    {
        var repository = Repository();
        var profile = new LayoutProfile(LayoutProfileId.TryCreate("neu").Value) { DisplayName = "Neu" };

        var revision = await repository.SaveAsync(Muster, profile, 0, CancellationToken.None);

        revision.Value.ShouldBe(1);
        (await repository.LoadAsync(Muster, profile.Id, CancellationToken.None)).Value.Value.DisplayName.ShouldBe("Neu");
    }

    [Fact]
    public async Task SaveWithOutdatedRevisionIsAConflict()
    {
        var repository = Repository();
        var profile = (await repository.LoadAsync(Muster, Standard, CancellationToken.None)).Value.Value;

        var result = await repository.SaveAsync(Muster, profile, 0, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Conflict);
    }

    [Fact]
    public async Task MissingProfileIsNotFound()
    {
        var result = await Repository().LoadAsync(Muster, LayoutProfileId.TryCreate("fehlt").Value, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.NotFound);
        result.Error.Arguments.ShouldBe(["tenants/MUSTER/layouts/fehlt.layout.json"]);
    }

    [Fact]
    public async Task ProfileWhoseIdDiffersFromItsFileNameIsRejected()
    {
        var content = await File.ReadAllTextAsync(Path.Combine(_folder.Path, SampleFile), TestContext.Current.CancellationToken);
        _folder.Write("tenants/MUSTER/layouts/kopie.layout.json", content);

        var result = await Repository().LoadAsync(Muster, LayoutProfileId.TryCreate("kopie").Value, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
        result.Error.MessageKey.ShouldBe(StorageMessageKeys.LayoutIdMismatch);
        result.Error.Arguments.ShouldBe(["tenants/MUSTER/layouts/kopie.layout.json", "standard-invoice-v1"]);
    }

    [Theory]
    [InlineData("\"field\": \"InvoiceNumber\"", "\"field\": \"invoicenumber\"")]
    [InlineData("\"amountSeparator\": \"Comma\"", "\"amountSeparator\": \"Semicolon\"")]
    [InlineData("\"displayName\":", "\"unbekannt\": 1, \"displayName\":")]
    [InlineData("\"maxLines\": 8", "\"maxLines\": \"acht\"")]
    public async Task ProfileWithUnknownValuesOrPropertiesIsRejected(string original, string replacement)
    {
        var path = Path.Combine(_folder.Path, SampleFile);
        var content = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        content.ShouldContain(original);
        await File.WriteAllTextAsync(path, content.Replace(original, replacement, StringComparison.Ordinal), TestContext.Current.CancellationToken);

        var result = await Repository().LoadAsync(Muster, Standard, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    public async Task HeaderFieldWithoutFieldNameIsRejected()
    {
        _folder.Write(
            "tenants/MUSTER/layouts/ohne-feld.layout.json",
            """{ "schemaVersion": 1, "revision": 1, "id": "ohne-feld", "headerFields": [ { "pattern": "x" } ] }""");

        var result = await Repository().LoadAsync(Muster, LayoutProfileId.TryCreate("ohne-feld").Value, CancellationToken.None);

        result.Error!.MessageKey.ShouldBe(StorageMessageKeys.InvalidContent);
        result.Error.Detail.ShouldBe("headerFields[0].field");
    }

    [Fact]
    public async Task MissingOptionalValuesBecomeDefaults()
    {
        _folder.Write(
            "tenants/MUSTER/layouts/minimal.layout.json",
            """{ "schemaVersion": 1, "revision": 4, "id": "minimal" }""");

        var stored = (await Repository().LoadAsync(Muster, LayoutProfileId.TryCreate("minimal").Value, CancellationToken.None)).Value;

        stored.Revision.ShouldBe(4);
        var defaults = new LayoutProfile(stored.Value.Id);
        stored.Value.ItemTable.ShouldBe(defaults.ItemTable);
        stored.Value.Addresses.ShouldBe(defaults.Addresses);
        stored.Value.Statement.ShouldBe(defaults.Statement);
        stored.Value.DateFormat.ShouldBe("dd.MM.yyyy");
        stored.Value.HeaderFields.ShouldBeEmpty();
        stored.Value.IgnorePatterns.ShouldBeEmpty();
    }

    private JsonLayoutProfileRepository Repository() => new(Stores.Options(_folder), TimeProvider.System);
}
