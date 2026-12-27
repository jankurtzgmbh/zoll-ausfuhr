using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Invented settings that are never saved. For the pictures of „Einstellungen“.</summary>
internal sealed class CannedSettings(Tenant? tenant) : ITenantRepository, IGlobalSettingsRepository, ISettingsAuditLog, ITenantLogoSource, IFolderProbe, IDocumentTextReader
{
    private static readonly GoodsLocation Main = new()
    {
        Name = "Hauptlager",
        Street = "Musterstraße 1",
        PostalCode = "70000",
        City = "Musterstadt",
        ExportCustomsOffice = "DE000000",
        HolidayRegion = "DE-BW",
        IsDefault = true,
    };

    public static SettingsPresenter Normal() => Presenter(Tenant(
        [Main, Main with { Name = "Lager Nord", Addition = "Halle 2, Zufahrt über Nordweg", Street = "Nordweg 5", City = "Musterdorf", IsDefault = false }]));

    public static SettingsPresenter Many() => Presenter(Tenant(
        [Main, .. Enumerable.Range(2, 24).Select(number => Main with { Name = $"Lieferant {number} mit einem langen Namen und Zusatz", IsDefault = false })]));

    public static SettingsPresenter WithLogo() => Presenter(Tenant([Main]) with { Logo = "logo.png" });

    public static SettingsPresenter Unreadable() => Presenter(null);

    public bool HasFolder(string folderPattern, string tenantId) => true;

    public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken) =>
        Task.FromResult<Result<StoredDocument<Tenant>>>(tenant is null
            ? OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "tenants/MUSTER/tenant.json")
            : new StoredDocument<Tenant>(tenant, 1, []));

    public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Result<byte[]?>> ReadAsync(Tenant tenant, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Ok<byte[]?>(tenant.Logo is null ? null : SampleLogos.Wide().Content.ToArray()));

    public Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

    Task<Result<StoredDocument<GlobalSettings>>> IGlobalSettingsRepository.LoadAsync(CancellationToken cancellationToken) =>
        Task.FromResult<Result<StoredDocument<GlobalSettings>>>(new StoredDocument<GlobalSettings>(
            new GlobalSettings
            {
                EuMemberStates = ["DE", "DK", "FR", "SE"],
                CountryNames = new Dictionary<string, string> { ["Frankreich"] = "FR", ["Norwegen"] = "NO", ["Schweiz"] = "CH" },
                CustomsOffices = new Dictionary<string, string>
                {
                    ["DE000000"] = "Musterzollamt (fiktiv)",
                    ["DE004055"] = "Weil am Rhein-Autobahn",
                    ["SE060340"] = "Ausgangszollstelle Schweden (Beispiel)",
                },
            },
            1,
            []));

    Task<Result<long>> IGlobalSettingsRepository.SaveAsync(GlobalSettings settings, long expectedRevision, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<Result> CheckWritableAsync(TenantId tenant, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Result> AppendAsync(TenantId tenant, IReadOnlyList<SettingsAuditEntry> entries, CancellationToken cancellationToken) => throw new NotSupportedException();

    private static SettingsPresenter Presenter(Tenant? tenant)
    {
        var store = new CannedSettings(tenant);
        return new SettingsPresenter(
            new TenantSettingsService(store, store, store, new ExportLogContext("mustermann", "PC-VERSAND-1", "0.3.0-dev"), TimeProvider.System, store), new MessageCatalog(), store, store, "MUSTER");
    }

    private static Tenant Tenant(IReadOnlyList<GoodsLocation> locations) => new(TenantId.TryCreate("MUSTER").Value)
    {
        DisplayName = "Muster Möbel GmbH",
        MarkerTexts = ["Muster Möbel GmbH"],
        Letterheads = ["0123456789ABCDEF Rechnung-Muster.pdf"],
        CustomsSoftware = new CustomsSoftwareSettings { CompanyNumber = "999", PartnerNumber = "12345", CustomerNumber = "54321", Eori = "DE0000000", Branch = "0000" },
        Contact = new ContactSettings { Name = "Max Mustermann", Phone = "0711000000", Email = "zoll@example.com" },
        Storage = new StorageSettings { DeclarationsFolder = @"%DOCUMENTS%\Zoll\XML", InvoicesFolder = @"%DOCUMENTS%\Zoll\HR" },
        GoodsLocations = locations,
        DestinationCountries =
        [
            new DestinationCountry
            {
                Country = "CH", ExitCustomsOffice = "DE004055", TransportMode = "3", Remark = "Beispiel-Grenzübergang",
                Preference = new DestinationPreference(PreferenceMode.WithoutAuthorisation, "de"),
            },
            new DestinationCountry { Country = "NO", ExitCustomsOffice = "SE060340", Transit = ["DK", "SE"], TransportMode = "3" },
        ],
        Preference = new PreferenceSettings
        {
            ValueThresholdEur = 6000m,
            Statements = new Dictionary<string, string>
            {
                ["WithoutAuthorisation.de"] = "Der Ausführer der Waren, auf die sich dieses Handelspapier bezieht, erklärt, dass diese Waren, soweit nicht anders angegeben, präferenzbegünstigte EU Ursprungswaren sind.",
            },
        },
        Layouts = ["standard-invoice-v1"],
        Rules = new TenantRules { PackagesText = "Colli: {0} Col.", PackagesTextRepacked = "Colli: umverpackt in {0} Col.", DefaultFederalStateOfOrigin = "08", IncotermFallback = "DAP" },
    };
}
