using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class SettingsFormTests
{
    private readonly Store store = new();
    private readonly List<string> questions = [];
    private bool answer = true;

    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    // Only inside the message loop does WinForms bring the end of the asynchronous work back to this thread, as in the running application.
    private static void ClickSave(SettingsForm form) => form.BeginInvoke(ControlTree.Find<Button>(form, "saveSettings").PerformClick);

    private SettingsPresenter Presenter() => new(
        new TenantSettingsService(store, store, store, new ExportLogContext("a", "b", "c"), TimeProvider.System, store), new MessageCatalog(), store, store, "MUSTER");

    private SettingsForm Show()
    {
        var form = ControlTree.ShowInvisibly(new SettingsForm(Presenter(), (_, content) =>
        {
            questions.Add(content.Heading);
            return answer;
        }, _ => @"C:\Rechnungen\Muster.pdf"));
        PumpUntil(() => ControlTree.Find<TabControl>(form, "settingsTabs") is { Enabled: true, TabPages.Count: 5 });
        return form;
    }

    // The two tabs share value names only where they do not collide; the controls of a tab are found below its page.
    private static T Input<T>(SettingsForm form, int tab, string name)
        where T : Control => ControlTree.Find<T>(ControlTree.Find<TabControl>(form, "settingsTabs").TabPages[tab], "input_" + name);

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheValuesAreShown() => Sta.Run(() =>
    {
        using var form = Show();

        ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        Input<TextBox>(form, 0, "street").Text.ShouldBe("Musterstraße 1");
        Input<ComboBox>(form, 0, "holidayRegion").Text.ShouldBe("Baden-Württemberg");
        Input<CheckBox>(form, 0, "isDefault").Checked.ShouldBeTrue();
        Input<ComboBox>(form, 1, "country").Text.ShouldBe("CH");
        Input<ComboBox>(form, 1, "transportMode").Text.ShouldBe("3 Straßenverkehr");
        ControlTree.Find<Button>(form, "saveSettings").Enabled.ShouldBeFalse();
    });

    [Fact]
    public void TypingIsCheckedAtOnceAndTheTextInTheBoxStaysAsTyped() => Sta.Run(() =>
    {
        using var form = Show();
        var transit = Input<TextBox>(form, 1, "transit");
        var save = ControlTree.Find<Button>(form, "saveSettings");

        transit.Text = "DK, ";
        transit.Text.ShouldBe("DK, ");
        save.Enabled.ShouldBeTrue();

        transit.Text = "DK, S";
        save.Enabled.ShouldBeFalse();
        ControlTree.Find<ListView>(form, "settingsFindings").Items[0].SubItems[1].Text.ShouldBe("CH – Schweiz, Transitländer");
    });

    [Fact]
    public void SavingAsksFirstAndStoresTheValues() => Sta.Run(() =>
    {
        using var form = Show();
        Input<TextBox>(form, 0, "street").Text = "Weg 2";
        var save = ControlTree.Find<Button>(form, "saveSettings");

        answer = false;
        ClickSave(form);
        PumpUntil(() => questions.Count == 1);
        store.Tenant.GoodsLocations[0].Street.ShouldBe("Musterstraße 1");

        answer = true;
        ClickSave(form);
        PumpUntil(() => ControlTree.Find<Label>(form, "settingsStatus").Text.StartsWith("Gespeichert.", StringComparison.Ordinal));

        store.Tenant.GoodsLocations[0].Street.ShouldBe("Weg 2");
        questions.ShouldBe(["Diese Änderungen speichern?", "Diese Änderungen speichern?"]);
        save.Enabled.ShouldBeFalse();
    });

    [Fact]
    public void AConflictOffersToLoadAgain() => Sta.Run(() =>
    {
        using var form = Show();
        Input<TextBox>(form, 0, "street").Text = "Mein Weg";
        store.Revision++;
        store.Tenant = store.Tenant with { GoodsLocations = [store.Tenant.GoodsLocations[0] with { Street = "Ihr Weg" }] };

        ClickSave(form);
        PumpUntil(() => Input<TextBox>(form, 0, "street").Text == "Ihr Weg");

        questions[^1].ShouldBe("Die Einstellungen wurden inzwischen geändert. Neu laden?");
    });

    [Fact]
    public void ClosingWithChangesAsksAndStaysIfTheUserGoesOnEditing() => Sta.Run(() =>
    {
        using var form = Show();
        Input<TextBox>(form, 0, "street").Text = "Weg 2";

        answer = false;
        form.Close();
        form.Visible.ShouldBeTrue();

        answer = true;
        form.Close();
        form.Visible.ShouldBeFalse();
        questions.ShouldBe(["Änderungen verwerfen?", "Änderungen verwerfen?"]);
    });

    [Fact]
    public void AddingAndRemovingAnEntryFollowsInTheListAndTheValues() => Sta.Run(() =>
    {
        using var form = Show();
        ControlTree.Find<TabControl>(form, "settingsTabs").SelectedIndex = 1;
        var list = ControlTree.Find<ListView>(form, "list_destinationCountries");

        ControlTree.Find<Button>(form, "add_destinationCountries").PerformClick();
        list.Items.Count.ShouldBe(2);
        Input<ComboBox>(form, 1, "country").Text.ShouldBeEmpty();
        Input<ComboBox>(form, 1, "country").Text = "JP";
        list.Items[1].SubItems[1].Text.ShouldBe("JP – Japan");

        list.Items[0].Selected = true;
        Input<ComboBox>(form, 1, "country").Text.ShouldBe("CH");

        list.Items[1].Selected = true;
        ControlTree.Find<Button>(form, "remove_destinationCountries").PerformClick();
        list.Items.Count.ShouldBe(1);
        Input<ComboBox>(form, 1, "country").Text.ShouldBe("CH");
    });

    [Fact]
    public void TheTabsWithoutAListShowTheValuesAndTheGroups() => Sta.Run(() =>
    {
        using var form = Show();
        var tabs = ControlTree.Find<TabControl>(form, "settingsTabs");
        tabs.SelectedIndex = 3;

        Input<TextBox>(form, 3, "displayName").Text.ShouldBe("Muster Möbel GmbH");
        Input<TextBox>(form, 3, "presentation.closureDays").AcceptsReturn.ShouldBeTrue();
        ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();

        tabs.SelectedIndex = 4;
        Input<TextBox>(form, 4, "id").Enabled.ShouldBeFalse();
        PumpUntil(() => ControlTree.All(form).Any(c => c.Name == "logoNote"));
    });

    [Fact]
    public void TheLetterheadOfAnInvoiceIsAddedToItsField() => Sta.Run(() =>
    {
        using var form = Show();
        ControlTree.Find<TabControl>(form, "settingsTabs").SelectedIndex = 3;

        form.BeginInvoke(ControlTree.Find<Button>(form, "takeLetterhead").PerformClick);
        PumpUntil(() => Input<TextBox>(form, 3, "letterheads").Text == "0123456789ABCDEF Muster.pdf");

        ControlTree.Find<Label>(form, "settingsStatus").Text.ShouldContain("übernommen");
        ControlTree.Find<Button>(form, "saveSettings").Enabled.ShouldBeTrue();
    });

    [Fact]
    public void TheMainWindowOffersTheSettingsInTheFileMenu() => Sta.Run(() =>
    {
        var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };
        var options = new StartupOptions { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
        using var with = ControlTree.ShowInvisibly(
            new MainForm(MainWindowPresenter.Initial(options, "0.3.0", tenant), new DocumentList(new NoChecks(), tenant.Id), new FakePdfRenderer(), settings: Presenter));
        using var without = ControlTree.ShowInvisibly(
            new MainForm(MainWindowPresenter.Initial(options, "0.3.0", tenant), new DocumentList(new NoChecks(), tenant.Id), new FakePdfRenderer()));

        ControlTree.FindItem(with, "menuSettings").ShouldNotBeNull();
        ControlTree.FindItem(without, "menuSettings").ShouldBeNull();
    });

    private sealed class NoChecks : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken) => Task.FromResult(new DocumentCheck());
    }

    private sealed class Store : ITenantRepository, IGlobalSettingsRepository, ISettingsAuditLog, ITenantLogoSource, IFolderProbe, IDocumentTextReader
    {
        public bool HasFolder(string folderPattern, string tenantId) => true;

        public Task<Result<byte[]?>> ReadAsync(Tenant tenant, CancellationToken cancellationToken) => Task.FromResult(Result.Ok<byte[]?>(null));

        public Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult<Result<DocumentText>>(new DocumentText([]) { Letterhead = "0123456789ABCDEF" });

        public Tenant Tenant { get; set; } = new(TenantId.TryCreate("MUSTER").Value)
        {
            GoodsLocations =
            [
                new GoodsLocation
                {
                    Name = "Hauptlager", Street = "Musterstraße 1", PostalCode = "70000", City = "Musterstadt", ExportCustomsOffice = "DE000000", HolidayRegion = "DE-BW", IsDefault = true,
                },
            ],
            DestinationCountries = [new DestinationCountry { Country = "CH", ExitCustomsOffice = "DE004055", TransportMode = "3" }],
            DisplayName = "Muster Möbel GmbH",
            MarkerTexts = ["Muster Möbel GmbH"],
            CustomsSoftware = new CustomsSoftwareSettings { CompanyNumber = "999", PartnerNumber = "12345", CustomerNumber = "54321", Eori = "DE0000000", Branch = "0000" },
            Contact = new ContactSettings { Name = "Max Mustermann", Phone = "0711000000", Email = "zoll@example.com" },
            Storage = new StorageSettings { DeclarationsFolder = "%DOCUMENTS%\\XML", InvoicesFolder = "%DOCUMENTS%\\HR" },
            Layouts = ["standard-invoice-v1"],
            Rules = new TenantRules { PackagesText = "Colli: {0} Col.", PackagesTextRepacked = "Colli: umverpackt in {0} Col.", DefaultFederalStateOfOrigin = "08", IncotermFallback = "DAP" },
        };

        public long Revision { get; set; } = 1;

        public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken) =>
            Task.FromResult<Result<StoredDocument<Tenant>>>(new StoredDocument<Tenant>(Tenant, Revision, []));

        public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken)
        {
            if (expectedRevision != Revision)
            {
                return Task.FromResult<Result<long>>(OperationError.Create(ErrorKind.Conflict, StorageMessageKeys.Conflict, "x", expectedRevision, Revision));
            }

            Tenant = tenant;
            return Task.FromResult<Result<long>>(++Revision);
        }

        Task<Result<StoredDocument<GlobalSettings>>> IGlobalSettingsRepository.LoadAsync(CancellationToken cancellationToken) =>
            Task.FromResult<Result<StoredDocument<GlobalSettings>>>(new StoredDocument<GlobalSettings>(
                new GlobalSettings { EuMemberStates = ["DE", "DK"], CountryNames = new Dictionary<string, string> { ["Schweiz"] = "CH", ["Japan"] = "JP" } }, 1, []));

        Task<Result<long>> IGlobalSettingsRepository.SaveAsync(GlobalSettings settings, long expectedRevision, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result> CheckWritableAsync(TenantId tenant, CancellationToken cancellationToken) => Task.FromResult(Result.Success);

        public Task<Result> AppendAsync(TenantId tenant, IReadOnlyList<SettingsAuditEntry> entries, CancellationToken cancellationToken) => Task.FromResult(Result.Success);
    }
}
