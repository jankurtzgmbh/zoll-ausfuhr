using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Tenants;

public sealed class TenantSettingsServiceTests
{
    private static readonly OperationError Failure = OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "x");

    private readonly Repository repository = new(Samples.Tenant("MUSTER"));
    private readonly Audit audit = new();
    private readonly Folders folders = new();
    private readonly TenantSettingsService service;

    public TenantSettingsServiceTests() => service = new TenantSettingsService(
        repository,
        new InMemoryGlobalSettingsRepository(new StoredDocument<GlobalSettings>(Samples.Global(), 1, [])),
        audit,
        new ExportLogContext("mustermann", "PC-1", "0.3.0"),
        new FixedTimeProvider(new DateTimeOffset(2027, 1, 5, 9, 0, 0, TimeSpan.Zero)),
        folders);

    private static TenantSettingsEdit Unchanged(LoadedTenantSettings loaded) => new(loaded.Tenant.GoodsLocations, loaded.Tenant.DestinationCountries);

    private static TenantSettingsEdit WithStreet(LoadedTenantSettings loaded, string street) =>
        Unchanged(loaded) with { GoodsLocations = [loaded.Tenant.GoodsLocations[0] with { Street = street }] };

    private async Task<LoadedTenantSettings> LoadAsync() =>
        (await service.LoadAsync(Samples.Id("MUSTER"), TestContext.Current.CancellationToken)).Value;

    [Fact]
    public async Task ASavedChangeIsStoredAndNamedInTheAudit()
    {
        var loaded = await LoadAsync();

        var saved = (await service.SaveAsync(loaded, WithStreet(loaded, " Neue Straße 2 "), TestContext.Current.CancellationToken)).Value;

        saved.AuditError.ShouldBeNull();
        saved.Settings.Revision.ShouldBe(8);
        repository.Stored.GoodsLocations[0].Street.ShouldBe("Neue Straße 2");
        var entry = audit.Entries.ShouldHaveSingleItem();
        (entry.User, entry.Machine, entry.ApplicationVersion, entry.Revision).ShouldBe(("mustermann", "PC-1", "0.3.0", 8L));
        entry.Change.ShouldBe(new SettingsChange(SettingsChangeKind.Changed, "goodsLocations", "Hauptlager", "street", "Musterstraße 1", "Neue Straße 2"));
    }

    [Fact]
    public async Task CodesAreStoredInCanonicalFormAndThatAloneIsNoEdit()
    {
        repository.Stored = repository.Stored with { DestinationCountries = [new DestinationCountry { Country = "ch", ExitCustomsOffice = "de004055", Transit = ["li"], TransportMode = "3" }] };
        var loaded = await LoadAsync();

        TenantSettingsService.Review(loaded, Unchanged(loaded)).IsEdited.ShouldBeFalse();
        (await service.SaveAsync(loaded, WithStreet(loaded, "Weg 2"), TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        var stored = repository.Stored.DestinationCountries[0];
        (stored.Country, stored.ExitCustomsOffice, stored.Transit[0]).ShouldBe(("CH", "DE004055", "LI"));
        audit.Entries.Select(e => e.Change.Field).ShouldBe(["street", "country", "exitCustomsOffice", "transit"]);
    }

    // The share may only be offline: the settings are saved, and the caller is told.
    [Fact]
    public async Task AMissingImportFolderIsReportedAndDoesNotStopSaving()
    {
        folders.Exists = false;
        var loaded = await LoadAsync();

        var saved = (await service.SaveAsync(loaded, WithStreet(loaded, "Weg 2"), TestContext.Current.CancellationToken)).Value;

        saved.ImportFolderMissing.ShouldBeTrue();
        folders.Asked.ShouldBe([loaded.Tenant.Storage.DeclarationsFolder]);
        repository.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task ErrorsOfTheEditedPartsBlockSaving()
    {
        var loaded = await LoadAsync();

        var result = await service.SaveAsync(loaded, WithStreet(loaded, ""), TestContext.Current.CancellationToken);

        result.Error!.MessageKey.ShouldBe(SettingsMessageKeys.NotValid);
        repository.Saves.ShouldBe(0);
        audit.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnErrorThatWasThereBeforeBlocksUntilItIsCorrected()
    {
        repository.Stored = repository.Stored with { Contact = new ContactSettings() };
        var loaded = await LoadAsync();

        TenantSettingsService.Review(loaded, WithStreet(loaded, "Weg 2")).Blocking.Select(i => i.Code).ShouldBe(["TEN008", "TEN009", "TEN010"]);

        var contact = new ContactSettings { Name = "Erika Muster", Phone = "0711", Email = "erika@example.com" };
        var edit = WithStreet(loaded, "Weg 2") with { Values = loaded.Tenant with { Contact = contact } };
        TenantSettingsService.Review(loaded, edit).Blocking.ShouldBeEmpty();
    }

    [Fact]
    public async Task SingleValuesAreSavedAndNamedInTheAuditButTheLayoutsStay()
    {
        var loaded = await LoadAsync();
        var values = loaded.Tenant with { DisplayName = " Muster AG ", Layouts = ["other"] };

        (await service.SaveAsync(loaded, Unchanged(loaded) with { Values = values }, TestContext.Current.CancellationToken)).IsSuccess.ShouldBeTrue();

        repository.Stored.DisplayName.ShouldBe("Muster AG");
        repository.Stored.Layouts.ShouldBe(loaded.Tenant.Layouts);
        audit.Entries.ShouldHaveSingleItem().Change.ShouldBe(
            new SettingsChange(SettingsChangeKind.Changed, "tenant", string.Empty, "displayName", loaded.Tenant.DisplayName, "Muster AG"));
    }

    [Fact]
    public async Task AConflictLeavesNoTraceInTheAudit()
    {
        var loaded = await LoadAsync();
        repository.Revision++;

        var result = await service.SaveAsync(loaded, WithStreet(loaded, "Weg 2"), TestContext.Current.CancellationToken);

        result.Error!.Kind.ShouldBe(ErrorKind.Conflict);
        audit.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithoutAWritableAuditNothingIsSaved()
    {
        audit.CheckError = Failure;
        var loaded = await LoadAsync();

        (await service.SaveAsync(loaded, WithStreet(loaded, "Weg 2"), TestContext.Current.CancellationToken)).Error.ShouldBe(Failure);

        repository.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task AnAuditThatFailsAfterSavingIsReportedWithTheSavedSettings()
    {
        audit.AppendError = Failure;
        var loaded = await LoadAsync();

        var saved = (await service.SaveAsync(loaded, WithStreet(loaded, "Weg 2"), TestContext.Current.CancellationToken)).Value;

        saved.AuditError.ShouldBe(Failure);
        repository.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task WithoutAChangeNothingIsWritten()
    {
        var loaded = await LoadAsync();

        (await service.SaveAsync(loaded, Unchanged(loaded), TestContext.Current.CancellationToken)).Value.Settings.ShouldBe(loaded);

        repository.Saves.ShouldBe(0);
    }

    private sealed class Folders : IFolderProbe
    {
        public bool Exists { get; set; } = true;

        public List<string> Asked { get; } = [];

        public bool FolderExists(string folderPattern, string tenantId)
        {
            Asked.Add(folderPattern);
            return Exists;
        }
    }

    private sealed class Repository(Tenant tenant) : ITenantRepository
    {
        public Tenant Stored { get; set; } = tenant;

        public long Revision { get; set; } = 7;

        public int Saves { get; private set; }

        public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken) =>
            Task.FromResult<Result<StoredDocument<Tenant>>>(new StoredDocument<Tenant>(Stored, Revision, []));

        public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken)
        {
            if (expectedRevision != Revision)
            {
                return Task.FromResult<Result<long>>(OperationError.Create(ErrorKind.Conflict, StorageMessageKeys.Conflict, "x", expectedRevision, Revision));
            }

            Saves++;
            Stored = tenant;
            return Task.FromResult<Result<long>>(++Revision);
        }
    }

    private sealed class Audit : ISettingsAuditLog
    {
        public List<SettingsAuditEntry> Entries { get; } = [];

        public OperationError? CheckError { get; set; }

        public OperationError? AppendError { get; set; }

        public Task<Result> CheckWritableAsync(TenantId tenant, CancellationToken cancellationToken) =>
            Task.FromResult(CheckError is null ? Result.Success : Result.Failure(CheckError));

        public Task<Result> AppendAsync(TenantId tenant, IReadOnlyList<SettingsAuditEntry> entries, CancellationToken cancellationToken)
        {
            Entries.AddRange(entries);
            return Task.FromResult(AppendError is null ? Result.Success : Result.Failure(AppendError));
        }
    }
}
