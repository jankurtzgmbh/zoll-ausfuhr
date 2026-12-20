using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class PdfViewerTests
{
    private static StartupOptions Found { get; } = new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };

    private static ActiveTenant Tenant { get; } = new() { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };

    private static readonly DocumentCheck TwoInvoices = new()
    {
        Invoices = [new InvoiceCheck("900201", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("900202", 2, DocumentStatus.Ready, 0, 0)],
        Marks =
        [
            new SourceMark("invoices[0].number", "Rechnungsnummer", "900201", 1, 100, 50, 160, 62),
            new SourceMark("invoices[1].number", "Rechnungsnummer", "900202", 2, 100, 50, 160, 62),
        ],
        Pages = [new PageSize(595, 842), new PageSize(595, 842)],
    };

    [Fact]
    public void WithoutDocumentsThereIsNoViewBesideTheEmptyState()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new Dictionary<string, DocumentCheck>());

            Find<SplitContainer>(form, "contentSplit").Panel2Collapsed.ShouldBeTrue();
        });
    }

    [Fact]
    public void TheFirstLoadedDocumentIsShownBesideTheList()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(renderer, new() { ["s.pdf"] = TwoInvoices });

            form.OpenFiles([@"C:\in\s.pdf", @"C:\in\t.pdf"]);
            Pump();

            Find<SplitContainer>(form, "contentSplit").Panel2Collapsed.ShouldBeFalse();
            renderer.Opened.ShouldBe([@"C:\in\s.pdf"]);
            form.PdfView!.DocumentPath.ShouldBe(@"C:\in\s.pdf");
            Find<Label>(form, "pdfPageText").Text.ShouldBe("Seite 1 von 2");
            Find<Control>(form, "pdfPage").Visible.ShouldBeTrue();
            Find<Control>(form, "pdfMessage").Visible.ShouldBeFalse();
            renderer.Rendered.ShouldNotBeEmpty();
            renderer.Rendered[^1].Page.ShouldBe(1);
            form.PdfView.Presenter.State.Marks.Single().Field.ShouldBe("invoices[0].number");
        });
    }

    [Fact]
    public void AnInvoiceLineGoesToItsPageAndSelectsItsNumber()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(renderer, new() { ["s.pdf"] = TwoInvoices });
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();

            form.SelectEntry(0, invoiceIndex: 1);
            Pump();

            Find<Label>(form, "pdfPageText").Text.ShouldBe("Seite 2 von 2");
            form.PdfView!.Presenter.SelectedField.ShouldBe("invoices[1].number");
            renderer.Opened.Count.ShouldBe(1);
        });
    }

    [Fact]
    public void ADocumentThatCannotBeOpenedIsSaidInGerman()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new Dictionary<string, DocumentCheck>());

            form.OpenFiles([@"C:\in\kaputt.pdf"]);
            Pump();

            var message = Find<Label>(form, "pdfMessage");
            message.Visible.ShouldBeTrue();
            message.Text.ShouldStartWith("⚠ Die Rechnung kann hier nicht angezeigt werden.");
            Find<Control>(form, "pdfToolbar").Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void ADocumentOverTheLimitsSaysItIsTooLarge()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new Dictionary<string, DocumentCheck>());

            form.OpenFiles([@"C:\in\zugross.pdf"]);
            Pump();

            Find<Label>(form, "pdfMessage").Text.ShouldContain("zu groß");
            Find<Control>(form, "pdfToolbar").Visible.ShouldBeFalse();
        });
    }

    [Fact]
    public void WithNothingSelectedTheViewAsksForADocument()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new() { ["s.pdf"] = TwoInvoices });
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();
            var list = Find<ListView>(form, "documentList");

            list.Items[0].Selected = false;
            Pump();

            form.PdfView!.DocumentPath.ShouldBeNull();
            Find<Label>(form, "pdfMessage").Text.ShouldBe("Dokument in der Liste wählen, um die Rechnung zu sehen.");
        });
    }

    [Fact]
    public void PageButtonsAndZoomFollowThePresenter()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new() { ["s.pdf"] = TwoInvoices });
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();

            Find<Button>(form, "pdfBack").Enabled.ShouldBeFalse();
            Find<Button>(form, "pdfFitWidth").Enabled.ShouldBeFalse();
            Find<Button>(form, "pdfForward").PerformClick();
            Find<Button>(form, "pdfZoomIn").PerformClick();
            Pump();

            Find<Label>(form, "pdfPageText").Text.ShouldBe("Seite 2 von 2");
            Find<Button>(form, "pdfForward").Enabled.ShouldBeFalse();
            Find<Button>(form, "pdfFitWidth").Enabled.ShouldBeTrue();
            Find<Label>(form, "pdfZoomText").Text.ShouldEndWith(" %");
        });
    }

    [Fact]
    public void EveryControlOfTheViewHasAnAccessibleName()
    {
        Sta.Run(() =>
        {
            using var form = Show(new FakePdfRenderer(), new() { ["s.pdf"] = TwoInvoices });
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();

            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        });
    }

    [Fact]
    public void ACheckThatFinishesWhileTheFileIsStillOpeningStillBringsItsMarks()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer { OpenGate = new TaskCompletionSource() };
            using var form = Show(renderer, []);
            var viewer = form.PdfView!;

            var opening = viewer.ShowDocumentAsync(@"C:\in\s.pdf", null);
            viewer.UpdateCheck(TwoInvoices);
            renderer.OpenGate.SetResult();
            PumpUntil(() => opening.IsCompleted);

            viewer.Presenter.State.Marks.Select(mark => mark.Field).ShouldBe(["invoices[0].number"]);
        });
    }

    [Fact]
    public void AFileThatIsStillOpeningIsNotShownAfterTheViewWasCleared()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer { OpenGate = new TaskCompletionSource() };
            using var form = Show(renderer, []);
            var viewer = form.PdfView!;
            var opening = viewer.ShowDocumentAsync(@"C:\in\s.pdf", null);

            viewer.ShowNothing();
            renderer.OpenGate.SetResult();
            PumpUntil(() => opening.IsCompleted);

            viewer.DocumentPath.ShouldBeNull();
            viewer.Presenter.State.HasDocument.ShouldBeFalse();
        });
    }

    [Fact]
    public void ThePictureOfAPageAskedForAndLeftAgainNeverReplacesThePageShown()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(renderer, new() { ["s.pdf"] = TwoInvoices });
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();
            var viewer = form.PdfView!;
            viewer.DrawnPicture.Page.ShouldBe(1);
            renderer.HoldRendering = true;

            // Page 2 is asked for, then page 1 again, whose picture is still there: the late picture of page 2 must not be taken.
            viewer.Presenter.GoForward();
            Pump();
            renderer.Pending.Select(pending => pending.Page).ShouldBe([2]);
            viewer.Presenter.GoBack();
            Pump();
            renderer.Pending[0].Result.Task.IsCanceled.ShouldBeTrue();
            renderer.Pending[0].Result.TrySetResult(new Bitmap(10, 10));
            Pump();

            viewer.DrawnPicture.Page.ShouldBe(1);
            Find<Label>(form, "pdfPageText").Text.ShouldBe("Seite 1 von 2");
        });
    }

    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    private static void Pump()
    {
        for (var i = 0; i < 5; i++)
        {
            System.Windows.Forms.Application.DoEvents();
        }
    }

    private static MainForm Show(IPdfRenderer renderer, Dictionary<string, DocumentCheck> answers) => ControlTree.ShowInvisibly(
        new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", Tenant), new DocumentList(new Checker(answers), Tenant.Id), renderer));

    private static T Find<T>(Control root, string name)
        where T : Control => ControlTree.Find<T>(root, name);

    private sealed class Checker(Dictionary<string, DocumentCheck> answers) : IDocumentChecker
    {
        public Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
        {
            var name = path[(path.LastIndexOf('\\') + 1)..];
            return Task.FromResult(answers.TryGetValue(name, out var check)
                ? check
                : new DocumentCheck { Invoices = [new InvoiceCheck("1", 1, DocumentStatus.Ready, 0, 0)] });
        }
    }
}
