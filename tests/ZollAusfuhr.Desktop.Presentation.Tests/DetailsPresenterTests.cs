using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class DetailsPresenterTests
{
    private const string HsPath = "invoices[0].items[1].hsCode";

    [Fact]
    public void WithoutADocumentThePanelSaysWhatToDo()
    {
        var state = new DetailsPresenter().State;

        state.HasInvoice.ShouldBeFalse();
        state.Message.ShouldContain("Dokument in der Liste wählen");
    }

    [Fact]
    public void ADocumentThatIsNotCheckedYetShowsNoData()
    {
        var presenter = new DetailsPresenter();

        presenter.Show(DocumentStatus.Checking, null, null);

        presenter.State.HasInvoice.ShouldBeFalse();
        presenter.State.Message.ShouldContain("noch geprüft");
        presenter.State.MessageIsProblem.ShouldBeFalse();
    }

    [Fact]
    public void ADocumentThatWasNotCheckedBecauseOfTheCancelIsAProblem()
    {
        var presenter = new DetailsPresenter();

        presenter.Show(DocumentStatus.NotChecked, null, null);

        presenter.State.MessageIsProblem.ShouldBeTrue();
    }

    [Fact]
    public void AnUnreadableFileShowsWhy()
    {
        var presenter = new DetailsPresenter();

        presenter.Show(DocumentStatus.Unreadable, new DocumentCheck { ReadProblem = "Datei beschädigt." }, null);

        presenter.State.HasInvoice.ShouldBeFalse();
        presenter.State.Message.ShouldContain("Datei beschädigt.");
        presenter.State.MessageIsProblem.ShouldBeTrue();
    }

    [Fact]
    public void ACheckedInvoiceShowsHeaderItemsAndFindings()
    {
        var presenter = new DetailsPresenter();

        presenter.Show(DocumentStatus.DataMissing, Check(), null);

        var state = presenter.State;
        state.HasInvoice.ShouldBeTrue();
        state.Header.Count.ShouldBe(1);
        state.Items.Count.ShouldBe(2);
        state.ItemsHeading.ShouldBe("Positionen (2)");
        state.Title.ShouldBe("Rechnung R1");
        state.Findings.Select(finding => finding.Code).ShouldBe(["INV017", "INV038", "INV999"]);
        state.FindingsSummary.ShouldBe("3 Befunde");
        state.InvoiceChoices.Count.ShouldBe(1);
    }

    [Fact]
    public void ANotedInvoiceWithoutFindingsSaysSo()
    {
        var presenter = new DetailsPresenter();
        var clean = new DocumentCheck { Details = [new InvoiceDetails(0, "R1", [], [], [], [], [])], Invoices = [new InvoiceCheck("R1", 1, DocumentStatus.Ready, 0, 0)] };

        presenter.Show(DocumentStatus.Ready, clean, null);

        presenter.State.FindingsSummary.ShouldBe("Keine Befunde. Die Rechnung ist bereit.");
    }

    [Fact]
    public void SelectingAValueKeepsItAndGivesItsPathFirst()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);

        var paths = presenter.SelectField(HsPath);

        presenter.State.SelectedField.ShouldBe(HsPath);
        paths[0].ShouldBe(HsPath);
    }

    [Fact]
    public void AValueOfAnItemFallsBackToTheValuesPrintedInItsRow()
    {
        DetailsPresenter.RevealPaths(HsPath).ShouldBe(
            [HsPath, "invoices[0].items[1].position", "invoices[0].items[1].itemNumber", "invoices[0].items[1].description"]);
        DetailsPresenter.RevealPaths("invoices[0].items[1].description").ShouldBe(
            ["invoices[0].items[1].description", "invoices[0].items[1].position", "invoices[0].items[1].itemNumber"]);
        DetailsPresenter.RevealPaths("invoices[0].number").ShouldBe(["invoices[0].number"]);
    }

    [Fact]
    public void AFindingAtAValueSelectsIt()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);
        var finding = presenter.State.Findings.First(finding => finding.Code == "INV017");

        var paths = presenter.Jump(finding);

        presenter.State.SelectedField.ShouldBe(HsPath);
        paths.ShouldNotBeEmpty();
    }

    [Fact]
    public void AFindingAboutTheTableSelectsNothingAndSaysWhyThereIsNoPlace()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);

        var paths = presenter.Jump(presenter.State.Findings.First(finding => finding.Target == FindingTarget.ItemTable));

        paths.ShouldBeEmpty();
        presenter.State.SelectedField.ShouldBeNull();
        presenter.State.Note.ShouldContain("Positionstabelle");
    }

    [Fact]
    public void AFindingAboutTheDocumentSaysItHasNoField()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);

        presenter.Jump(presenter.State.Findings.First(finding => finding.Target == FindingTarget.Document));

        presenter.State.Note.ShouldContain("kein Feld");
    }

    [Fact]
    public void AValueWithoutAMarkInThePdfGetsANote()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);
        presenter.SelectField(HsPath);

        presenter.NoMarkFound();

        presenter.State.Note.ShouldContain("Warennummer");
        presenter.SelectField("invoices[0].number");
        presenter.State.Note.ShouldBeEmpty();
    }

    [Fact]
    public void SeveralInvoicesCanBeSwitchedAndTheSelectionIsDropped()
    {
        var presenter = new DetailsPresenter();
        var check = TwoInvoices();
        presenter.Show(DocumentStatus.Ready, check, null);
        presenter.SelectField("invoices[0].number");

        presenter.SelectInvoice(1);

        var state = presenter.State;
        state.InvoiceIndex.ShouldBe(1);
        state.SelectedField.ShouldBeNull();
        state.InvoiceChoices.ShouldBe(["R1 (Seite 1)", "R2 (Seite 2)"]);
    }

    [Fact]
    public void AnInvoiceLineSelectsItsInvoiceAndTheDocumentLineIsTheFirstOne()
    {
        var presenter = new DetailsPresenter();
        var check = TwoInvoices();

        presenter.Show(DocumentStatus.Ready, check, 1);
        presenter.State.InvoiceIndex.ShouldBe(1);

        // The line of the document stands for its first invoice. The window moves the selection of the list to the invoice line when the
        // user picks another invoice, so that the list never says something else than the panel.
        presenter.Show(DocumentStatus.Ready, check, null);
        presenter.State.InvoiceIndex.ShouldBe(0);

        // Another document starts at its first invoice.
        presenter.Show(DocumentStatus.Ready, TwoInvoices(), null);
        presenter.State.InvoiceIndex.ShouldBe(0);
    }

    [Fact]
    public void PickingAnotherInvoiceIsAnnouncedSoThatListAndPdfFollow()
    {
        var presenter = new DetailsPresenter();
        var chosen = new List<int>();
        presenter.InvoiceChosen += (_, index) => chosen.Add(index);
        presenter.Show(DocumentStatus.Ready, TwoInvoices(), null);
        presenter.ActiveInvoice.ShouldBe(0);

        presenter.SelectInvoice(1);
        presenter.SelectInvoice(1);
        presenter.SelectInvoice(5);

        chosen.ShouldBe([1]);
        presenter.ActiveInvoice.ShouldBe(1);
    }

    [Fact]
    public void ThereIsNoActiveInvoiceWhileThePanelShowsAMessage()
    {
        var presenter = new DetailsPresenter();

        presenter.ActiveInvoice.ShouldBeNull();
        presenter.Show(DocumentStatus.Checking, null, null);
        presenter.ActiveInvoice.ShouldBeNull();
    }

    [Fact]
    public void TheFindingsOfTheDocumentFollowThoseOfTheInvoice()
    {
        var presenter = new DetailsPresenter();
        presenter.Show(DocumentStatus.DataMissing, Check(), null);

        presenter.State.Findings[^1].Target.ShouldBe(FindingTarget.Document);
    }

    private static DocumentCheck TwoInvoices() => new()
    {
        Invoices = [new InvoiceCheck("R1", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("R2", 2, DocumentStatus.Ready, 0, 0)],
        Details = [new InvoiceDetails(0, "R1", [], [], [], [], []), new InvoiceDetails(1, "R2", [], [], [], [], [])],
    };

    private static DocumentCheck Check()
    {
        var number = new FieldView("invoices[0].number", "Rechnungsnummer", "R1", false, null, string.Empty, string.Empty);
        var hs = new FieldView(HsPath, "Position 2: Warennummer", "nicht gelesen", true, FindingLevel.Error, "✖", "✖ Fehler INV017: fehlt");
        var cell = new FieldView("invoices[0].items[0].position", "Position 1: Positionsnummer", "1", false, null, string.Empty, string.Empty);
        var findings = new List<FindingView>
        {
            new(FindingLevel.Error, "✖", "Fehler", "INV017", "Warennummer fehlt.", FindingTarget.Field, HsPath, "Position 2: Warennummer"),
            new(FindingLevel.Info, "ℹ", "Hinweis", "INV038", "Vereinfachtes Verfahren.", FindingTarget.ItemTable, string.Empty, "Positionen"),
        };
        return new DocumentCheck
        {
            Invoices = [new InvoiceCheck("R1", 1, DocumentStatus.DataMissing, 1, 0)],
            Details = [new InvoiceDetails(0, "R1", [number], ["Pos."], ["position"], [new ItemRowView(0, [cell]), new ItemRowView(1, [hs])], findings)],
            DocumentFindings = [new FindingView(FindingLevel.Warning, "▲", "Warnung", "INV999", "Abschnitt übersprungen.", FindingTarget.Document, string.Empty, "Dokument")],
        };
    }
}
