using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class TenantSelectionPresenterTests
{
    private readonly FakeTenants _tenants = new();
    private readonly FakeLogos _logos = new();

    [Fact]
    public async Task TilesShowNameAndCodeOrderedByCode()
    {
        _tenants.Add("STERN", "Stern Beispiel AG");
        _tenants.Add("MUSTER", "Muster Möbel GmbH");

        var state = await LoadAsync();

        state.Tiles.Select(t => t.Id).ShouldBe(["MUSTER", "STERN"]);
        state.Tiles[0].DisplayName.ShouldBe("Muster Möbel GmbH");
        state.Tiles[0].ToolTip.ShouldBe("Muster Möbel GmbH (MUSTER)");
        state.Tiles[0].AccessibleName.ShouldBe("Muster Möbel GmbH, Mandant MUSTER");
        state.Message.ShouldBeNull();
        state.Heading.ShouldBe("Mandant wählen");
    }

    [Fact]
    public async Task TenantWithoutNameShowsItsCode()
    {
        _tenants.Add("MUSTER", string.Empty);

        var tile = (await LoadAsync()).Tiles.Single();

        tile.DisplayName.ShouldBe("MUSTER");
        tile.ToolTip.ShouldBe("MUSTER");
        tile.Tenant!.DisplayName.ShouldBe("MUSTER");
    }

    [Fact]
    public async Task LastTenantGetsTheFocusIgnoringCase()
    {
        _tenants.Add("MUSTER", "Muster");
        _tenants.Add("STERN", "Stern");

        (await LoadAsync(last: "stern")).InitialId.ShouldBe("STERN");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("UNBEKANNT")]
    public async Task WithoutAUsableLastTenantTheFirstGetsTheFocus(string? last)
    {
        _tenants.Add("MUSTER", "Muster");
        _tenants.Add("STERN", "Stern");

        (await LoadAsync(last)).InitialId.ShouldBe("MUSTER");
    }

    [Fact]
    public async Task UnreadableTenantStaysVisibleButCannotBeOpenedAndNeverGetsTheFocus()
    {
        _tenants.AddBroken("MUSTER");
        _tenants.Add("STERN", "Stern");

        var state = await LoadAsync(last: "MUSTER");

        var broken = state.Tiles[0];
        broken.IsEnabled.ShouldBeFalse();
        broken.HasProblem.ShouldBeTrue();
        broken.Note.ShouldBe("Nicht lesbar");
        broken.Detail.ShouldNotBeNullOrWhiteSpace();
        broken.AccessibleName.ShouldBe("MUSTER, Mandant MUSTER, Nicht lesbar");
        state.InitialId.ShouldBe("STERN");
    }

    [Fact]
    public async Task OnlyUnreadableTenantsLeaveNoFocus()
    {
        _tenants.AddBroken("MUSTER");

        var state = await LoadAsync();

        state.InitialId.ShouldBeNull();
        state.Tiles.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task NoTenantsAtAllSaysWhatToCheck()
    {
        var state = await LoadAsync();

        state.Tiles.ShouldBeEmpty();
        state.Message.ShouldBe("Im Konfigurationsordner wurde kein Mandant gefunden. Bitte prüfen Sie den Konfigurationsordner.");
        state.MessageIsProblem.ShouldBeTrue();
    }

    [Fact]
    public async Task ListFailureIsShownWithItsReason()
    {
        _tenants.ListError = OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "tenants", "x");

        var state = await LoadAsync();

        state.MessageIsProblem.ShouldBeTrue();
        state.Message.ShouldStartWith("Die Mandanten konnten nicht gelesen werden.");
        state.Message.ShouldContain("tenants");
    }

    [Fact]
    public async Task ValidLogoIsPassedOnWithoutNote()
    {
        _tenants.Add("MUSTER", "Muster", logo: "logo.png");
        _logos.Content["logo.png"] = LogoTestImages.Png(400, 100);

        var tile = (await LoadAsync()).Tiles.Single();

        tile.Logo.ShouldNotBeNull();
        (tile.Logo.Width, tile.Logo.Height).ShouldBe((400, 100));
        tile.HasProblem.ShouldBeFalse();
        tile.Tenant!.LogoProblem.ShouldBeNull();
    }

    [Fact]
    public async Task TenantWithoutLogoHasNoProblem()
    {
        _tenants.Add("MUSTER", "Muster");

        var tile = (await LoadAsync()).Tiles.Single();

        tile.Logo.ShouldBeNull();
        tile.HasProblem.ShouldBeFalse();
    }

    [Theory]
    [InlineData(ErrorKind.NotFound, "Die Logo-Datei „logo.png“ wurde nicht gefunden.")]
    [InlineData(ErrorKind.TooLarge, "Das Logo ist größer als 1 MB.")]
    [InlineData(ErrorKind.StorageFailure, "Die Logo-Datei kann nicht gelesen werden.")]
    public async Task LogoThatCannotBeReadOnlyCostsTheLogoNotTheTenant(ErrorKind kind, string expected)
    {
        _tenants.Add("MUSTER", "Muster", logo: "logo.png");
        _logos.Errors["logo.png"] = OperationError.Create(kind, StorageMessageKeys.Failure, "logo.png");

        var tile = (await LoadAsync()).Tiles.Single();

        tile.IsEnabled.ShouldBeTrue();
        tile.Logo.ShouldBeNull();
        tile.HasProblem.ShouldBeTrue();
        tile.Note.ShouldBe("Logo nicht verwendbar");
        tile.Detail.ShouldBe(expected);
        tile.ToolTip.ShouldBe("Muster (MUSTER)" + Environment.NewLine + expected);
        tile.Tenant!.LogoProblem.ShouldBe(expected);
    }

    [Fact]
    public async Task LogoThatIsNotAnImageIsRejected()
    {
        _tenants.Add("MUSTER", "Muster", logo: "logo.png");
        _logos.Content["logo.png"] = [1, 2, 3];

        var tile = (await LoadAsync()).Tiles.Single();

        tile.IsEnabled.ShouldBeTrue();
        tile.Logo.ShouldBeNull();
        tile.Detail.ShouldBe("Das Logo muss eine PNG- oder JPEG-Datei sein.");
    }

    [Fact]
    public async Task CancelButtonSaysWhatItDoes()
    {
        TenantSelectionPresenter.Loading("0.3.0", switching: false).CancelButton.ShouldBe("Beenden");
        (await LoadAsync(switching: false)).CancelButton.ShouldBe("Beenden");
        (await LoadAsync(switching: true)).CancelButton.ShouldBe("Abbrechen");
    }

    [Fact]
    public async Task NoticeIsKeptWhileLoadingAndAfterwards()
    {
        _tenants.Add("MUSTER", "Muster");

        TenantSelectionPresenter.Loading("0.3.0", switching: false, "Meldung").Notice.ShouldBe("Meldung");
        (await LoadAsync(notice: "Meldung")).Notice.ShouldBe("Meldung");
        (await LoadAsync()).Notice.ShouldBeNull();
    }

    [Fact]
    public void LoadingStateHasNoTilesAndNoProblem()
    {
        var state = TenantSelectionPresenter.Loading("0.3.0", switching: false);

        state.IsLoading.ShouldBeTrue();
        state.Message.ShouldBe("Mandanten werden gelesen …");
        state.MessageIsProblem.ShouldBeFalse();
        state.Tiles.ShouldBeEmpty();
        state.WindowTitle.ShouldBe("Zoll-Ausfuhr 0.3.0 – Mandant wählen");
    }

    [Fact]
    public async Task OpenByCodeGivesTheTenantWithItsLogo()
    {
        _tenants.Add("MUSTER", "Muster Möbel GmbH", logo: "logo.png");
        _logos.Content["logo.png"] = LogoTestImages.Jpeg(100, 100);

        var opening = await Presenter().OpenAsync("MUSTER", CancellationToken.None);

        opening.Problem.ShouldBeNull();
        opening.Tenant!.DisplayName.ShouldBe("Muster Möbel GmbH");
        opening.Tenant.Logo.ShouldNotBeNull();
    }

    [Fact]
    public async Task OpenByCodeIgnoresCase()
    {
        _tenants.Add("MUSTER", "Muster");

        (await Presenter().OpenAsync("muster", CancellationToken.None)).Tenant.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("..\\x")]
    [InlineData("")]
    [InlineData("a b")]
    public async Task InvalidCodeIsRefusedBeforeAnyFileIsTouched(string code)
    {
        var opening = await Presenter().OpenAsync(code, CancellationToken.None);

        opening.Tenant.ShouldBeNull();
        opening.Problem.ShouldBe($"Der Mandantencode „{code}“ ist ungültig.");
        _tenants.Loaded.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownOrUnreadableTenantIsNamedWithItsReason()
    {
        var opening = await Presenter().OpenAsync("MUSTER", CancellationToken.None);

        opening.Tenant.ShouldBeNull();
        opening.Problem.ShouldStartWith("Der Mandant „MUSTER“ kann nicht geöffnet werden: ");
    }

    private Task<TenantSelectionState> LoadAsync(string? last = null, bool switching = false, string? notice = null) =>
        Presenter().LoadAsync("0.3.0", last, switching, notice, CancellationToken.None);

    private TenantSelectionPresenter Presenter() => new(_tenants, _logos, new MessageCatalog());

    private sealed class FakeTenants : ITenantRepository
    {
        private readonly SortedDictionary<string, Tenant?> _items = new(StringComparer.OrdinalIgnoreCase);

        public OperationError? ListError { get; set; }

        public List<string> Loaded { get; } = [];

        public void Add(string code, string name, string? logo = null) =>
            _items[code] = new Tenant(TenantId.TryCreate(code).Value) { DisplayName = name, Logo = logo };

        public void AddBroken(string code) => _items[code] = null;

        public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(ListError is not null
                ? Result.Fail<IReadOnlyList<TenantId>>(ListError)
                : Result.Ok<IReadOnlyList<TenantId>>([.. _items.Keys.Select(k => TenantId.TryCreate(k).Value)]));

        public Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken)
        {
            Loaded.Add(id.Value);
            return Task.FromResult(_items.TryGetValue(id.Value, out var tenant) && tenant is not null
                ? Result.Ok(new StoredDocument<Tenant>(tenant, 1, []))
                : Result.Fail<StoredDocument<Tenant>>(OperationError.Create(
                    ErrorKind.NotFound, StorageMessageKeys.NotFound, $"tenants/{id.Value}/tenant.json")));
        }

        public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class FakeLogos : ITenantLogoSource
    {
        public Dictionary<string, byte[]> Content { get; } = [];

        public Dictionary<string, OperationError> Errors { get; } = [];

        public Task<Result<byte[]?>> ReadAsync(Tenant tenant, CancellationToken cancellationToken)
        {
            if (tenant.Logo is null)
            {
                return Task.FromResult(Result.Ok<byte[]?>(null));
            }

            return Task.FromResult(Errors.TryGetValue(tenant.Logo, out var error)
                ? Result.Fail<byte[]?>(error)
                : Result.Ok<byte[]?>(Content[tenant.Logo]));
        }
    }
}
