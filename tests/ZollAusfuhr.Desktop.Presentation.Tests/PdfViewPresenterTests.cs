using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.PdfView;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class PdfViewPresenterTests
{
    private static readonly PageSize A4 = new(595.0, 842.0);

    private static readonly SourceMark Number = new("invoices[0].number", "Rechnungsnummer", "900101-11012027", 1, 100, 50, 172, 62);
    private static readonly SourceMark ImporterLine1 = new("invoices[0].importer", "Importeur", "Nordlys Interiør AS", 1, 40, 100, 120, 112);
    private static readonly SourceMark ImporterLine2 = new("invoices[0].importer", "Importeur", "Eksempelveien 1", 1, 40, 114, 110, 126);
    private static readonly SourceMark SecondInvoice = new("invoices[1].number", "Rechnungsnummer", "900202-12012027", 2, 100, 50, 172, 62);

    private static DocumentCheck Check(params SourceMark[] marks) => new() { Marks = marks, Pages = [A4, A4] };

    private static PdfViewPresenter Shown(DocumentCheck? check = null, int width = 595 + 32, int dpi = 96)
    {
        var presenter = new PdfViewPresenter();
        presenter.SetViewport(width, dpi);
        presenter.ShowDocument([A4, A4], check ?? Check(Number, ImporterLine1, ImporterLine2, SecondInvoice));
        return presenter;
    }

    [Fact]
    public void WithoutADocumentTheViewAsksToSelectOne()
    {
        var state = new PdfViewPresenter().State;

        state.HasDocument.ShouldBeFalse();
        state.Message.ShouldBe("Dokument in der Liste wählen, um die Rechnung zu sehen.");
        state.MessageIsProblem.ShouldBeFalse();
        state.AccessibleName.ShouldBe("Rechnung, Dokument in der Liste wählen, um die Rechnung zu sehen.");
    }

    [Fact]
    public void LoadingAndProblemsAreSaidInWords()
    {
        var presenter = Shown();

        presenter.ShowLoading();
        presenter.State.Message.ShouldBe("Rechnung wird geladen …");
        presenter.State.HasDocument.ShouldBeFalse();

        presenter.ShowProblem();
        presenter.State.MessageIsProblem.ShouldBeTrue();
        presenter.State.Message.ShouldStartWith("Die Rechnung kann hier nicht angezeigt werden.");
    }

    [Fact]
    public void ADocumentWithoutPagesCannotBeShown()
    {
        var presenter = new PdfViewPresenter();

        presenter.ShowDocument([], null);

        presenter.State.MessageIsProblem.ShouldBeTrue();
    }

    [Fact]
    public void ADocumentOverTheLimitsSaysItIsTooLarge()
    {
        var presenter = new PdfViewPresenter();

        presenter.ShowDocument([A4, new PageSize(double.NaN, 842)], null);

        presenter.State.HasDocument.ShouldBeFalse();
        presenter.State.MessageIsProblem.ShouldBeTrue();
        presenter.State.Message.ShouldContain("zu groß");
    }

    [Fact]
    public void ADocumentStartsOnTheFirstPageAtTheWidthOfTheView()
    {
        var state = Shown().State;

        state.HasDocument.ShouldBeTrue();
        state.PageText.ShouldBe("Seite 1 von 2");
        state.CanGoBack.ShouldBeFalse();
        state.CanGoForward.ShouldBeTrue();
        state.IsFitWidth.ShouldBeTrue();
        state.Margin.ShouldBe(16);
        state.PageWidth.ShouldBe(595);
        state.PageHeight.ShouldBe(842);
        state.Scale.ShouldBe(1.0, 0.0001);

        // 1 px per point at 96 DPI is 75 % of the printed size (72 points per inch).
        state.ZoomText.ShouldBe("75 %");
    }

    [Fact]
    public void PagesAreTurnedWithinTheDocument()
    {
        var presenter = Shown();

        presenter.GoForward();
        presenter.State.PageText.ShouldBe("Seite 2 von 2");
        presenter.State.CanGoForward.ShouldBeFalse();
        presenter.GoForward();
        presenter.State.PageNumber.ShouldBe(2);
        presenter.GoBack();
        presenter.GoBack();
        presenter.State.PageNumber.ShouldBe(1);
        presenter.GoTo(7);
        presenter.State.PageNumber.ShouldBe(1);
    }

    [Fact]
    public void ZoomStepsThroughFixedSizesFromTheCurrentOne()
    {
        var presenter = Shown();

        presenter.ZoomIn();
        presenter.State.ZoomText.ShouldBe("100 %");
        presenter.State.IsFitWidth.ShouldBeFalse();
        presenter.State.Scale.ShouldBe(96.0 / 72.0, 0.0001);
        presenter.ZoomOut();
        presenter.ZoomOut();
        presenter.State.ZoomText.ShouldBe("50 %");
        presenter.State.CanZoomOut.ShouldBeFalse();
        presenter.FitWidth();
        presenter.State.ZoomText.ShouldBe("75 %");
        presenter.State.IsFitWidth.ShouldBeTrue();
    }

    [Fact]
    public void TheLargestSizeCannotBeExceeded()
    {
        var presenter = Shown();

        for (var step = 0; step < 10; step++)
        {
            presenter.ZoomIn();
        }

        presenter.State.ZoomText.ShouldBe("300 %");
        presenter.State.CanZoomIn.ShouldBeFalse();
    }

    [Fact]
    public void AHundredPercentIsThePrintedSizeOnEveryScreen()
    {
        var presenter = Shown(dpi: 144);
        presenter.ZoomIn();
        presenter.ZoomOut();
        while (presenter.State.ZoomText != "100 %")
        {
            presenter.ZoomIn();
        }

        // At 150 % scaling (144 DPI) an A4 page 595 points wide is 1190 pixels wide.
        presenter.State.PageWidth.ShouldBe(1190);
        presenter.State.Margin.ShouldBe(24);
    }

    [Fact]
    public void MarksAreScaledToThePageShown()
    {
        var presenter = Shown(width: (2 * 595) + 32);

        var mark = presenter.State.Marks.Single(view => view.Field == "invoices[0].number");

        mark.ShouldBe(new MarkView("invoices[0].number", "Rechnungsnummer: 900101-11012027", 200, 100, 144, 24, IsSelected: false));
        presenter.State.Marks.Count.ShouldBe(3);
        presenter.State.AccessibleName.ShouldBe("Rechnung, Seite 1 von 2, 3 markierte Werte");
    }

    [Fact]
    public void RevealGoesToThePageOfTheValueAndSelectsEveryLineOfIt()
    {
        var presenter = Shown();

        presenter.Reveal("invoices[1].number").ShouldBeTrue();
        presenter.State.PageNumber.ShouldBe(2);
        presenter.State.Marks.Single().IsSelected.ShouldBeTrue();

        presenter.Reveal("invoices[0].importer").ShouldBeTrue();
        presenter.State.PageNumber.ShouldBe(1);
        presenter.State.Marks.Where(mark => mark.IsSelected).Count().ShouldBe(2);
        presenter.SelectedBounds().ShouldBe((40, 100, 80, 26));
    }

    [Fact]
    public void RevealOfAValueWithoutMarkChangesNothing()
    {
        var presenter = Shown();
        presenter.GoForward();

        presenter.Reveal("invoices[0].items[4].hsCode").ShouldBeFalse();

        presenter.State.PageNumber.ShouldBe(2);
        presenter.SelectedField.ShouldBeNull();
        presenter.SelectedBounds().ShouldBeNull();
    }

    [Fact]
    public void AClickFindsTheSmallestMarkUnderThePoint()
    {
        var wide = new SourceMark("invoices[0].items[0].description", "Position 1: Warenbeschreibung", "Wandregal", 1, 10, 10, 300, 30);
        var small = new SourceMark("invoices[0].items[0].itemNumber", "Position 1: Artikelnummer", "100101", 1, 20, 12, 60, 28);
        var presenter = Shown(Check(wide, small));

        presenter.HitTest(30, 20)!.Field.ShouldBe("invoices[0].items[0].itemNumber");
        presenter.HitTest(200, 20)!.Field.ShouldBe("invoices[0].items[0].description");
        presenter.HitTest(500, 500).ShouldBeNull();

        presenter.Select("invoices[0].items[0].itemNumber");
        presenter.State.Marks.Single(mark => mark.IsSelected).Field.ShouldBe("invoices[0].items[0].itemNumber");
    }

    [Fact]
    public void APageThatIsNotThePageAsReadShowsNoMarksButANote()
    {
        var presenter = new PdfViewPresenter();
        presenter.SetViewport(900, 96);

        // The renderer shows the page turned (landscape), the reading saw it upright.
        presenter.ShowDocument([new PageSize(842, 595), A4], Check(Number, SecondInvoice));

        presenter.State.Marks.ShouldBeEmpty();
        presenter.State.Note.ShouldStartWith("Auf dieser Seite können die Fundstellen nicht markiert werden");
        presenter.Reveal("invoices[0].number").ShouldBeFalse();
        presenter.GoForward();
        presenter.State.Marks.Count.ShouldBe(1);
        presenter.State.Note.ShouldBeEmpty();
    }

    [Fact]
    public void ACheckThatFinishesLaterBringsItsMarksWithoutTurningThePage()
    {
        var presenter = new PdfViewPresenter();
        presenter.SetViewport(627, 96);
        presenter.ShowDocument([A4, A4], check: null);
        presenter.GoForward();
        presenter.State.Marks.ShouldBeEmpty();
        presenter.State.Note.ShouldBeEmpty();

        presenter.UpdateCheck(Check(Number, SecondInvoice));

        presenter.State.PageNumber.ShouldBe(2);
        presenter.State.Marks.Single().Field.ShouldBe("invoices[1].number");
    }

    [Fact]
    public void ANewDocumentForgetsTheSelectionButKeepsTheSize()
    {
        var presenter = Shown();
        presenter.ZoomIn();
        presenter.Reveal("invoices[1].number");

        presenter.ShowDocument([A4], Check(Number));

        presenter.State.PageNumber.ShouldBe(1);
        presenter.SelectedField.ShouldBeNull();
        presenter.State.ZoomText.ShouldBe("100 %");
    }

    [Fact]
    public void EveryChangeIsAnnounced()
    {
        var presenter = new PdfViewPresenter();
        var changes = 0;
        presenter.Changed += (_, _) => changes++;

        presenter.SetViewport(627, 96);
        presenter.SetViewport(627, 96);
        presenter.ShowDocument([A4, A4], Check(Number));
        presenter.GoForward();
        presenter.GoForward();

        changes.ShouldBe(3);
    }

    [Theory]
    [InlineData("number", "Rechnungsnummer")]
    [InlineData("importer", "Importeur")]
    [InlineData("items[0].hsCode", "Position 1: Warennummer")]
    [InlineData("items[11].grossMass", "Position 12: Rohmasse")]
    [InlineData("somethingNew", "somethingNew")]
    public void ValuesHaveGermanNames(string field, string label) => FieldLabels.Describe(field).ShouldBe(label);

    [Theory]
    [InlineData("invoices[0].number", 0)]
    [InlineData("invoices[12].items[3].hsCode", 12)]
    [InlineData("skippedInvoices[1].number", null)]
    [InlineData("items[0].hsCode", null)]
    public void TheInvoiceOfAValueIsReadFromItsPath(string field, int? invoice) => FieldLabels.InvoiceOfField(field).ShouldBe(invoice);
}
