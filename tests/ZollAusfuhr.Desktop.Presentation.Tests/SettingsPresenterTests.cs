using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>The settings window on a copy of the sample configuration, wired as the application wires it.</summary>
public sealed class SettingsPresenterTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zollausfuhr-tests", Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider services;
    private readonly FakeInvoices invoices = new();

    public SettingsPresenterTests()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "samples", "config");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(root, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        services = new ServiceCollection().AddZollAusfuhr(root).BuildServiceProvider();
    }

    private string AuditFile => Path.Combine(root, "tenants", "MUSTER", "data", "settings-audit.jsonl");

    public void Dispose()
    {
        services.Dispose();
        Directory.Delete(root, recursive: true);
    }

    private async Task<SettingsPresenter> OpenAsync(string tenant = "MUSTER")
    {
        var presenter = new SettingsPresenter(services.GetRequiredService<TenantSettingsService>(), services.GetRequiredService<MessageCatalog>(), services.GetRequiredService<ITenantLogoSource>(), invoices, tenant);
        await presenter.LoadAsync(TestContext.Current.CancellationToken);
        return presenter;
    }

    private async Task<Tenant> StoredAsync() =>
        (await services.GetRequiredService<ITenantRepository>().LoadAsync(TenantId.TryCreate("MUSTER").Value, TestContext.Current.CancellationToken)).Value.Value;

    private static SettingsFieldView Field(SettingsTab tab, string name) => tab.Fields.Single(f => f.Name == name);

    private static void AddJapan(SettingsPresenter presenter)
    {
        var countries = presenter.Tabs[1];
        countries.Add();
        countries.SetValue("country", "jp");
        countries.SetValue("exitCustomsOffice", "de004055");
    }

    [Fact]
    public async Task TheSettingsOpenWithoutChangesAndFindings()
    {
        var presenter = await OpenAsync();

        presenter.Tabs.Select(tab => tab.Title).ShouldBe(["Warenorte", "Länder", "Präferenz und Texte", "Allgemein", "Mandant"]);
        presenter.Tabs[0].Rows.ShouldBe([new SettingsRowView("", "Hauptlager", "Musterstadt, Standard")]);
        presenter.Tabs[1].Rows.Select(row => row.Title).ShouldBe(["CH – Schweiz", "NO – Norwegen"]);
        presenter.Findings.ShouldBeEmpty();
        presenter.HasChanges.ShouldBeFalse();
        presenter.CanSave.ShouldBeFalse();
        presenter.Status.ShouldBe("Keine Änderungen.");
    }

    [Fact]
    public async Task EveryValueOfAnEntryHasItsFieldAndSavingAndLoadingGivesTheSameValues()
    {
        var presenter = await OpenAsync();
        var locations = presenter.Tabs[0];
        locations.Add();
        var location = new Dictionary<string, string>
        {
            ["name"] = "Lager Nord",
            ["addition"] = "Halle 2",
            ["street"] = "Nordweg 5",
            ["postalCode"] = "70001",
            ["city"] = "Musterdorf",
            ["exportCustomsOffice"] = "DE004055",
            ["holidayRegion"] = "DE-BY",
            ["isDefault"] = "true",
        };
        locations.Fields.Select(f => f.Name).ShouldBe(location.Keys);
        var countries = presenter.Tabs[1];
        countries.Add();
        var country = new Dictionary<string, string>
        {
            ["country"] = "JP",
            ["exitCustomsOffice"] = "SE060340",
            ["transit"] = "DK, SE",
            ["transportMode"] = "4",
            ["preference.mode"] = "WithoutAuthorisation",
            ["preference.language"] = "en",
            ["preference.statement"] = "Eigener Text",
            ["preference.aboveThresholdMode"] = "None",
            ["remark"] = "Test",
        };
        countries.Fields.Select(f => f.Name).ShouldBe(country.Keys);
        foreach (var (tab, values) in new[] { (locations, location), (countries, country) })
        {
            foreach (var (name, value) in values)
            {
                tab.SetValue(name, value);
            }
        }

        presenter.Findings.ShouldBeEmpty();
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);
        presenter.WasSaved.ShouldBeTrue();
        presenter.HasChanges.ShouldBeFalse();
        presenter.Tabs[1].Selected.ShouldBe(2);

        var again = await OpenAsync();
        again.Tabs[0].Select(1);
        again.Tabs[1].Select(2);
        again.Tabs[0].Fields.ToDictionary(f => f.Name, f => f.Value).ShouldBe(location);
        again.Tabs[1].Fields.ToDictionary(f => f.Name, f => f.Value).ShouldBe(country);
        again.Tabs[0].Select(0);
        Field(again.Tabs[0], "isDefault").Value.ShouldBe("false");

        // One line per value: 8 + 9 new ones and the tick taken from the old default.
        (await File.ReadAllLinesAsync(AuditFile, TestContext.Current.CancellationToken)).Length.ShouldBe(18);
    }

    [Fact]
    public async Task SavingKeepsTheSettingsOutsideTheWindow()
    {
        var before = await StoredAsync();
        var presenter = await OpenAsync();
        presenter.Tabs[0].SetValue("street", "Weg 2");
        await presenter.SaveAsync(TestContext.Current.CancellationToken);

        var after = await StoredAsync();

        after.Contact.ShouldBe(before.Contact);
        (after.Storage with { FormerServers = before.Storage.FormerServers }).ShouldBe(before.Storage);
        after.Storage.FormerServers.ShouldBeEmpty();
        after.CustomsSoftware.ShouldBe(before.CustomsSoftware);
        after.Preference.Statements.ShouldBe(before.Preference.Statements);
        after.Presentation.ClosureDays.ShouldBe(before.Presentation.ClosureDays);
        after.Layouts.ShouldBe(before.Layouts);
    }

    [Fact]
    public async Task AFindingIsShownAtItsValueInTheListAndBlocksSaving()
    {
        var presenter = await OpenAsync();
        var countries = presenter.Tabs[1];
        countries.Select(1);

        countries.SetValue("transit", "DK Schweden");

        Field(countries, "transit").Problem.ShouldBe("✖ Das Transitland „SCHWEDEN“ ist kein gültiger Ländercode.");
        countries.Rows[1].Symbol.ShouldBe("✖");
        countries.Rows[0].Symbol.ShouldBeEmpty();
        var finding = presenter.Findings.ShouldHaveSingleItem();
        (finding.Place, finding.Tab, finding.Row, finding.Field).ShouldBe(("NO – Norwegen, Transitländer", 1, 1, "transit"));
        presenter.CanSave.ShouldBeFalse();
        presenter.Status.ShouldBe("Speichern ist erst möglich, wenn der Fehler behoben ist.");
    }

    [Fact]
    public async Task AWarningDoesNotBlockSaving()
    {
        var presenter = await OpenAsync();

        presenter.Tabs[1].SetValue("exitCustomsOffice", "DE009999");

        Field(presenter.Tabs[1], "exitCustomsOffice").Problem.ShouldStartWith("▲ ");
        presenter.CanSave.ShouldBeTrue();
    }

    [Fact]
    public async Task AnIncompleteAddressIsShownAtTheFirstMissingValue()
    {
        var presenter = await OpenAsync();

        presenter.Tabs[0].SetValue("postalCode", " ");

        Field(presenter.Tabs[0], "postalCode").Problem.ShouldNotBeEmpty();
        Field(presenter.Tabs[0], "name").Problem.ShouldBeEmpty();
    }

    [Fact]
    public async Task ASecondLocationOfTheSameNameIsRefused()
    {
        var presenter = await OpenAsync();
        presenter.Tabs[0].Add();

        presenter.Tabs[0].SetValue("name", "HAUPTLAGER ");

        Field(presenter.Tabs[0], "name").Problem.ShouldContain("Es gibt schon einen Warenort „HAUPTLAGER“");
    }

    [Fact]
    public async Task RemovingTheDefaultLocationAsksForAnother()
    {
        var presenter = await OpenAsync();

        presenter.Tabs[0].Remove();

        presenter.Tabs[0].Selected.ShouldBe(-1);
        presenter.Tabs[0].Fields.ShouldAllBe(f => !f.Enabled && f.Value.Length == 0);
        presenter.Findings.ShouldHaveSingleItem().Place.ShouldBe("Warenorte");

        presenter.Tabs[0].Add();
        Field(presenter.Tabs[0], "isDefault").Value.ShouldBe("true");
    }

    [Fact]
    public async Task ThePreferenceOfACountryEnablesWhatBelongsToIt()
    {
        var presenter = await OpenAsync();
        var countries = presenter.Tabs[1];

        Field(countries, "preference.statement").Hint.ShouldStartWith("Leer lassen, dann gilt der Text des Mandanten: „Der Ausführer");
        Field(countries, "preference.aboveThresholdMode").Hint.ShouldBe("Vorgabe des Mandanten: Warenverkehrsbescheinigung EUR.1");

        countries.SetValue("preference.mode", "MovementCertificate");
        Field(countries, "preference.language").Enabled.ShouldBeFalse();
        Field(countries, "preference.statement").Enabled.ShouldBeFalse();
        Field(countries, "preference.aboveThresholdMode").Enabled.ShouldBeFalse();

        countries.SetValue("preference.mode", "");
        Field(countries, "preference.mode").Hint.ShouldBe("Vorgabe des Mandanten: Ausführererklärung (ohne Nummer, bis zur Wertgrenze)");
        presenter.CanSave.ShouldBeTrue();
    }

    [Fact]
    public async Task AMissingTextIsShownWhereItCanBeEntered()
    {
        var presenter = await OpenAsync();
        var countries = presenter.Tabs[1];

        countries.SetValue("preference.aboveThresholdMode", "RegisteredExporter");
        Field(countries, "preference.aboveThresholdMode").Problem.ShouldNotBeEmpty();
        countries.SetValue("preference.aboveThresholdMode", "");

        countries.SetValue("preference.mode", "ApprovedExporter");
        Field(countries, "preference.statement").Problem.ShouldNotBeEmpty();
        countries.SetValue("preference.statement", "Text mit Nummer");
        presenter.CanSave.ShouldBeTrue();
    }

    [Fact]
    public async Task TheQuestionBeforeSavingNamesEveryChange()
    {
        var presenter = await OpenAsync();
        presenter.Tabs[0].SetValue("street", "Weg 2");
        presenter.Tabs[1].SetValue("preference.mode", "MovementCertificate");
        presenter.Tabs[1].Select(1);
        presenter.Tabs[1].Remove();
        AddJapan(presenter);

        var text = presenter.SaveConfirmation().Text.Split(Environment.NewLine);

        text.Take(4).ShouldBe(
        [
            "Warenort „Hauptlager“, Straße und Nr.: „Musterstraße 1“ → „Weg 2“",
            "Land „CH“, Präferenz: „Ausführererklärung (ohne Nummer, bis zur Wertgrenze)“ → „Warenverkehrsbescheinigung EUR.1“",
            "Neues Land „JP“",
            "Land „NO“ entfernt",
        ]);
    }

    [Theory]
    [InlineData("preference.mode", "RegisteredExporter", true)]
    [InlineData("preference.language", "en", true)]
    [InlineData("preference.mode", "MovementCertificate", false)]
    [InlineData("remark", "Neu", false)]
    public async Task AnOwnStatementThatStaysAfterAChangeOfPreferenceOrLanguageIsAskedAbout(string field, string value, bool asked)
    {
        const string Question = "Bitte prüfen: CH – Schweiz hat einen eigenen Text der Erklärung.";
        var presenter = await OpenAsync();
        var countries = presenter.Tabs[1];
        countries.SetValue("preference.statement", "Eigener Text");
        presenter.SaveConfirmation().Text.ShouldNotContain(Question);
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);

        countries = presenter.Tabs[1];
        countries.SetValue(field, value);

        presenter.SaveConfirmation().Text.StartsWith(Question, StringComparison.Ordinal).ShouldBe(asked);
        Field(countries, "preference.statement").Hint.Contains("ob er noch passt", StringComparison.Ordinal).ShouldBe(asked);

        // A new text, or none, answers the question.
        countries.SetValue("preference.statement", "Neuer Text");
        presenter.SaveConfirmation().Text.ShouldNotContain(Question);
        countries.SetValue("preference.statement", string.Empty);
        presenter.SaveConfirmation().Text.ShouldNotContain(Question);
    }

    [Fact]
    public async Task TheModeOfTransportIsNamedAfterTheFieldItIsDeclaredIn()
    {
        var field = Field((await OpenAsync()).Tabs[1], "transportMode");

        field.Label.ShouldBe("Verkehrszweig im Inland");
        field.Hint.ShouldContain("An der Grenze wird immer 3");
    }

    [Fact]
    public async Task TheLetterheadOfAnInvoiceIsTakenOnceAndStoredWithTheSettings()
    {
        var presenter = await OpenAsync();
        invoices.Next = new DocumentText([]) { Letterhead = "0123456789ABCDEF" };

        await presenter.TakeLetterheadAsync(@"C:\Rechnungen\Muster 1.pdf", TestContext.Current.CancellationToken);

        presenter.Notice.ShouldBe("Briefkopf aus „Muster 1.pdf“ übernommen. Er gilt nach dem Speichern.");
        presenter.SaveConfirmation().Text.ShouldContain("0123456789ABCDEF Muster 1.pdf");
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);
        (await StoredAsync()).Letterheads.ShouldBe(["0123456789ABCDEF Muster 1.pdf"]);

        await presenter.TakeLetterheadAsync(@"C:\Rechnungen\Muster 2.pdf", TestContext.Current.CancellationToken);
        presenter.Notice.ShouldContain("schon hinterlegt");
        presenter.HasChanges.ShouldBeFalse();

        // A new letterhead stands beside the old one.
        invoices.Next = new DocumentText([]) { Letterhead = "FEDCBA9876543210" };
        await presenter.TakeLetterheadAsync("Muster 3.pdf", TestContext.Current.CancellationToken);
        Field(presenter.Tabs[3], "letterheads").Value.ShouldBe("0123456789ABCDEF Muster 1.pdf" + Environment.NewLine + "FEDCBA9876543210 Muster 3.pdf");
    }

    [Fact]
    public async Task AnInvoiceWithoutALetterheadOrThatCannotBeReadChangesNothing()
    {
        var presenter = await OpenAsync();
        invoices.Next = new DocumentText([]);
        await presenter.TakeLetterheadAsync("Muster.pdf", TestContext.Current.CancellationToken);
        presenter.Notice.ShouldContain("kein Bild");

        invoices.Next = OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.Damaged, "Muster.pdf");
        await presenter.TakeLetterheadAsync("Muster.pdf", TestContext.Current.CancellationToken);
        presenter.Notice.ShouldContain("Muster.pdf");
        presenter.HasChanges.ShouldBeFalse();
    }

    [Fact]
    public async Task ALetterheadTypedInByHandIsAnErrorAtItsField()
    {
        var presenter = await OpenAsync();

        presenter.Tabs[3].SetValue("letterheads", "Muster Möbel GmbH");

        presenter.CanSave.ShouldBeFalse();
        presenter.Findings.ShouldContain(finding => finding.Field == "letterheads" && finding.Text.Contains("ist kein Briefkopf"));
    }

    private sealed class FakeInvoices : IDocumentTextReader
    {
        public Result<DocumentText> Next { get; set; } = new DocumentText([]);

        public Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Next);
    }

    [Fact]
    public async Task ManyChangesAreCutInTheQuestion()
    {
        var presenter = await OpenAsync();
        foreach (var code in new[] { "JP", "US", "CA", "GB", "TR", "RS", "UA", "IS", "LI", "TH", "VN", "CN", "IN" })
        {
            presenter.Tabs[1].Add();
            presenter.Tabs[1].SetValue("country", code);
        }

        presenter.SaveConfirmation().Text.Split(Environment.NewLine)[11].ShouldBe("… und 2 weitere Änderungen");
    }

    [Fact]
    public async Task AChangeOfSomebodyElseIsNoticedAndNothingIsOverwritten()
    {
        var mine = await OpenAsync();
        var theirs = await OpenAsync();
        theirs.Tabs[0].SetValue("street", "Ihr Weg");
        (await theirs.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);
        mine.Tabs[0].SetValue("street", "Mein Weg");

        (await mine.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Conflict);

        (await StoredAsync()).GoodsLocations[0].Street.ShouldBe("Ihr Weg");
        Field(mine.Tabs[0], "street").Value.ShouldBe("Mein Weg");
        mine.WasSaved.ShouldBeFalse();
        SettingsPresenter.ReloadConfirmation().Heading.ShouldBe("Die Einstellungen wurden inzwischen geändert. Neu laden?");

        await mine.LoadAsync(TestContext.Current.CancellationToken);
        Field(mine.Tabs[0], "street").Value.ShouldBe("Ihr Weg");
    }

    [Fact]
    public async Task AnErrorThatWasThereBeforeIsShownInItsTabAndBlocksSaving()
    {
        var file = Path.Combine(root, "tenants", "MUSTER", "tenant.json");
        await File.WriteAllTextAsync(file, (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).Replace("Max Mustermann", "TODO", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        var presenter = await OpenAsync();
        presenter.Tabs[0].SetValue("street", "Weg 2");

        var finding = presenter.Findings.ShouldHaveSingleItem();
        (finding.Place, finding.Tab, finding.Field).ShouldBe(("Allgemein, Name", 3, "contact.name"));
        presenter.CanSave.ShouldBeFalse();

        presenter.Tabs[3].SetValue("contact.name", "Erika Muster");
        presenter.CanSave.ShouldBeTrue();
    }

    [Fact]
    public async Task EveryValueOfTheTenantFileIsReachableOrLeftOutOnPurpose()
    {
        // Left out: the schema and the revision belong to the storage, the layout profiles to the layout editor (phase 5), and the former
        // servers follow from the changes of the folders.
        string[] leftOut = ["schemaVersion", "revision", "layouts[]", "storage.formerServers[]"];
        var file = Path.Combine(root, "tenants", "MUSTER", "tenant.json");
        var json = JsonNode.Parse(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken))!.AsObject();

        // The optional values the sample does not have.
        json["logo"] = "logo.png";
        json["letterheads"] = new JsonArray("0123456789ABCDEF Rechnung.pdf");
        json["storage"]!["xmlArchive"] = "Archiv";
        json["storage"]!["formerServers"] = new JsonArray("alt");
        var rule = json["destinationCountries"]![0]!["preference"]!;
        rule["statement"] = "Text";
        rule["aboveThresholdMode"] = "None";
        foreach (var key in new[] { "ApprovedExporter.de", "ApprovedExporter.en", "RegisteredExporter.de", "RegisteredExporter.en" })
        {
            json["preference"]!["statements"]![key] = "Text";
        }

        await File.WriteAllTextAsync(file, json.ToJsonString(), TestContext.Current.CancellationToken);
        var presenter = await OpenAsync();

        var reachable = new HashSet<string>(leftOut, StringComparer.Ordinal);
        foreach (var tab in presenter.Tabs)
        {
            reachable.UnionWith(tab.Fields.Select(field => tab.HasList ? $"{tab.Section}[].{field.Name}" : field.Name));
        }

        var missing = Paths(json, string.Empty).Where(path => !reachable.Contains(path) && !reachable.Contains(path.TrimEnd('[', ']'))).ToList();
        missing.ShouldBeEmpty();
    }

    // „a.b“ for a value, „a[].b“ for a value of the entries of a list, „preference.statements[key]“ for a statement text.
    private static IEnumerable<string> Paths(JsonNode node, string path) => node switch
    {
        JsonObject parent => parent.SelectMany(child => path == "preference.statements"
            ? [$"{path}[{child.Key}]"]
            : Paths(child.Value!, path.Length == 0 ? child.Key : $"{path}.{child.Key}")),
        JsonArray entries when entries.FirstOrDefault() is JsonObject => entries.SelectMany(entry => Paths(entry!, path + "[]")).Distinct(),
        JsonArray => [path + "[]"],
        _ => [path],
    };

    // A value for every field of the tabs without a list, each different from the sample.
    private static Dictionary<string, string> OtherValues() => new()
    {
        ["preference.defaultMode"] = "ApprovedExporter",
        ["preference.defaultLanguage"] = "en",
        ["preference.valueThresholdEur"] = "7.500,5",
        ["preference.aboveThresholdMode"] = "None",
        ["preference.statements[ApprovedExporter.de]"] = "A de",
        ["preference.statements[ApprovedExporter.en]"] = "A en",
        ["preference.statements[RegisteredExporter.de]"] = "R de",
        ["preference.statements[RegisteredExporter.en]"] = "R en",
        ["preference.statements[WithoutAuthorisation.de]"] = "W de",
        ["preference.statements[WithoutAuthorisation.en]"] = "W en",
        ["rules.packagesText"] = "Pakete: {0}",
        ["rules.packagesTextRepacked"] = "Umgepackt: {0}",
        ["displayName"] = "Muster AG",
        ["legalName"] = "Muster Aktiengesellschaft",
        ["logo"] = "logo.png",
        ["markerTexts"] = "Muster AG" + Environment.NewLine + "Muster, Stuttgart",
        ["letterheads"] = "0123456789ABCDEF Rechnung.pdf",
        ["customsSoftware.companyNumber"] = "7",
        ["customsSoftware.partnerNumber"] = "222",
        ["customsSoftware.customerNumber"] = "333",
        ["customsSoftware.eori"] = "DE1234567",
        ["customsSoftware.branch"] = "0001",
        ["contact.name"] = "Erika Muster",
        ["contact.phone"] = "0711111111",
        ["contact.email"] = "erika@example.com",
        ["storage.declarations"] = @"C:\A",
        ["storage.invoices"] = @"C:\B",
        ["storage.xmlArchive"] = @"C:\C",
        ["storage.invoiceFileName"] = "HR_{InvoiceNo}",
        ["presentation.cutoffTime"] = "10:15",
        ["presentation.workingDaysBeforeCutoff"] = "2",
        ["presentation.workingDaysAfterCutoff"] = "3",
        ["presentation.timeWindow.from"] = "07:00",
        ["presentation.timeWindow.to"] = "09:00",
        ["presentation.closureDays"] = "24.12.2027" + Environment.NewLine + "31.12.2027" + Environment.NewLine + "03.01.2028",
        ["presentation.maxWorkingDaysAhead"] = "8",
        ["rules.freightItemPattern"] = "^FRT",
        ["rules.loadCarrierWeightKg"] = "25,5",
        ["rules.defaultFederalStateOfOrigin"] = "09",
        ["rules.incotermFallback"] = "EXW",
        ["rules.defaultConsignee"] = "Importer",
        ["rules.shipmentDeclaration"] = "OneDeclarationPerInvoice",
        ["rules.specialUnitHsPrefixes"] = "6302" + Environment.NewLine + "9401",
        ["rules.valueToleranceEur"] = "0,1",
        ["rules.weightTolerancePercent"] = "2",
    };

    // A field that SettingsComparer does not know could be edited, but „Speichern“ would stay off and the audit would not name it.
    [Fact]
    public async Task EveryFieldIsAChangeOfItsOwn()
    {
        var other = OtherValues();
        var location = new Dictionary<string, string>
        {
            ["name"] = "Lager Nord",
            ["addition"] = "Halle 2",
            ["street"] = "Nordweg 5",
            ["postalCode"] = "70001",
            ["city"] = "Musterdorf",
            ["exportCustomsOffice"] = "DE004055",
            ["holidayRegion"] = "DE-BY",
            ["isDefault"] = "false",
        };
        var country = new Dictionary<string, string>
        {
            ["country"] = "JP",
            ["exitCustomsOffice"] = "SE060340",
            ["transit"] = "DK, SE",
            ["transportMode"] = "4",
            ["preference.mode"] = "ApprovedExporter",
            ["preference.language"] = "en",
            ["preference.statement"] = "Eigener Text",
            ["preference.aboveThresholdMode"] = "None",
            ["remark"] = "Test",
        };
        var fields = (await OpenAsync()).Tabs
            .SelectMany((tab, index) => tab.Section == "tenant" ? [] : tab.Fields.Select(field => (Tab: index, field.Name)))
            .ToList();
        foreach (var (tab, name) in fields)
        {
            var presenter = await OpenAsync();
            var values = tab switch
            {
                0 => location,
                1 => country,
                _ => other,
            };
            presenter.Tabs[tab].SetValue(name, values[name]);

            presenter.HasChanges.ShouldBeTrue($"{name} is missing in SettingsComparer");
            var text = presenter.SaveConfirmation().Text;
            text[..text.IndexOf(Environment.NewLine + Environment.NewLine, StringComparison.Ordinal)]
                .Split(Environment.NewLine).ShouldHaveSingleItem(name);
        }
    }

    [Fact]
    public async Task EveryValueOfTheOtherTabsIsStoredAndReadBack()
    {
        var presenter = await OpenAsync();
        var values = OtherValues();
        var tabs = presenter.Tabs.Where(tab => !tab.HasList && tab.Section != "tenant").ToList();
        tabs.SelectMany(tab => tab.Fields).Select(f => f.Name).ShouldBe(values.Keys, ignoreOrder: true);
        foreach (var tab in tabs)
        {
            foreach (var field in tab.Fields)
            {
                tab.SetValue(field.Name, values[field.Name]);
            }
        }

        presenter.Findings.Where(f => f.Severity == Severity.Error).ShouldBeEmpty();
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);

        var again = await OpenAsync();
        values["preference.valueThresholdEur"] = "7500,5";
        again.Tabs.Where(tab => !tab.HasList && tab.Section != "tenant").SelectMany(tab => tab.Fields)
            .ToDictionary(f => f.Name, f => f.Value).ShouldBe(values, ignoreOrder: true);
        (await File.ReadAllTextAsync(AuditFile, TestContext.Current.CancellationToken)).ShouldContain("\"customsSoftware.companyNumber\"");
    }

    // The export log names folders on the old server; without it their files could never be looked up again.
    [Fact]
    public async Task TheServerOfAFolderThatWasChangedIsKeptInTheTenantFile()
    {
        var file = Path.Combine(root, "tenants", "MUSTER", "tenant.json");
        var presenter = await OpenAsync();
        presenter.Tabs[3].SetValue("storage.invoices", @"\\alt\zoll\HR");
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);
        (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).ShouldNotContain("formerServers");

        presenter.Tabs[3].SetValue("storage.invoices", @"\\neu\zoll\HR");
        presenter.SaveConfirmation().Text.ShouldNotContain("formerServers");
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);

        (await StoredAsync()).Storage.FormerServers.ShouldBe(["alt"]);
        presenter.HasChanges.ShouldBeFalse();
    }

    // Without a word a typing error in the folder would only be noticed when Z-ATLAS never shows the declaration.
    [Fact]
    public async Task SavingNamesAnImportFolderThatDoesNotExist()
    {
        var presenter = await OpenAsync();
        var general = presenter.Tabs[3];
        var folder = Path.Combine(root, "import");
        general.SetValue("storage.declarations", folder);

        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);

        presenter.Notice.ShouldStartWith("Gespeichert.");
        presenter.Notice.ShouldContain($"„{folder}“ gibt es nicht");
        Directory.Exists(folder).ShouldBeFalse();

        Directory.CreateDirectory(folder);
        general = presenter.Tabs[3];
        general.SetValue("displayName", "Muster AG");
        (await presenter.SaveAsync(TestContext.Current.CancellationToken)).ShouldBe(SettingsSaveEnd.Saved);
        presenter.Notice.ShouldNotContain("gibt es nicht");
    }

    [Fact]
    public async Task ATextThatIsNoNumberBlocksSavingAndStaysInItsBox()
    {
        var presenter = await OpenAsync();
        var general = presenter.Tabs[3];

        general.SetValue("rules.loadCarrierWeightKg", "0.5");

        Field(general, "rules.loadCarrierWeightKg").Value.ShouldBe("0.5");
        Field(general, "rules.loadCarrierWeightKg").Problem.ShouldStartWith("✖ Bitte eine Zahl");
        presenter.HasChanges.ShouldBeTrue();
        presenter.CanSave.ShouldBeFalse();
        presenter.Findings.ShouldHaveSingleItem().Place.ShouldBe("Allgemein, Gewicht je Ladungsträger (kg)");
        presenter.Status.ShouldBe("Speichern ist erst möglich, wenn der Fehler behoben ist.");

        general.SetValue("rules.loadCarrierWeightKg", "20");
        presenter.HasChanges.ShouldBeFalse();
        presenter.Findings.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARemovedTextThatIsUsedIsShownAtItsBox()
    {
        var presenter = await OpenAsync();
        var texts = presenter.Tabs[2];

        texts.SetValue("preference.statements[WithoutAuthorisation.de]", string.Empty);

        Field(texts, "preference.statements[WithoutAuthorisation.de]").Problem.ShouldNotBeEmpty();
        presenter.CanSave.ShouldBeFalse();
        Field(presenter.Tabs[1], "preference.statement").Hint.ShouldContain("keinen Text");
    }

    [Fact]
    public async Task TheQuestionBeforeSavingNamesSingleValues()
    {
        var presenter = await OpenAsync();
        presenter.Tabs[3].SetValue("presentation.cutoffTime", "10:00");
        presenter.Tabs[2].SetValue("preference.aboveThresholdMode", "None");

        presenter.SaveConfirmation().Text.Split(Environment.NewLine).Take(2).ShouldBe(
        [
            "Oberhalb der Wertgrenze: „Warenverkehrsbescheinigung EUR.1“ → „keine Präferenz“",
            "Annahmeschluss: „11:30“ → „10:00“",
        ], ignoreOrder: false);
    }

    [Fact]
    public async Task TheLogoOfTheDraftIsRead()
    {
        var presenter = await OpenAsync();
        var tenant = presenter.Tabs.OfType<TenantTab>().Single();
        await tenant.ReadLogoAsync(TestContext.Current.CancellationToken);
        tenant.LogoNote.ShouldStartWith("Kein Logo");

        presenter.Tabs[3].SetValue("logo", "fehlt.png");
        await tenant.ReadLogoAsync(TestContext.Current.CancellationToken);

        tenant.Logo.ShouldBeNull();
        tenant.LogoNote.ShouldContain("fehlt.png");
        presenter.CanSave.ShouldBeTrue();
    }

    [Fact]
    public async Task SettingsThatCannotBeReadAreSaidSo()
    {
        var presenter = await OpenAsync("FEHLT");

        presenter.Problem.ShouldNotBeNull().ShouldContain("wurde nicht gefunden");
        presenter.Tabs.ShouldBeEmpty();
        presenter.CanSave.ShouldBeFalse();
    }
}
