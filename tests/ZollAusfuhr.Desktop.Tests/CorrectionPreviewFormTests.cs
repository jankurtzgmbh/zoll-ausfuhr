using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class CorrectionPreviewFormTests
{
    private static readonly byte[] Content = [1, 2, 3];

    private static CorrectionPreview TwoChanges() => new()
    {
        Content = Content,
        Note = "Schrift des neuen Textes: Noto Sans (bundled).",
        Rows =
        [
            new ChangeRow(0, "Gesamt-Rohmasse ersetzt", 1, "0,00 kg", "333,92 kg"),
            new ChangeRow(1, "Colli ergänzt", 2, string.Empty, "Colli: 5"),
        ],
        OriginalMarks = [new SourceMark(CorrectionPreview.FieldOf(0), "Gesamt-Rohmasse ersetzt", "0,00 kg", 1, 400, 600, 460, 612)],
        CorrectedMarks =
        [
            new SourceMark(CorrectionPreview.FieldOf(0), "Gesamt-Rohmasse ersetzt", "333,92 kg", 1, 400, 600, 470, 612),
            new SourceMark(CorrectionPreview.FieldOf(1), "Colli ergänzt", "Colli: 5", 2, 400, 700, 470, 712),
        ],
        Pages = [new PageSize(595, 842), new PageSize(595, 842)],
    };

    private static void PumpUntil(Func<bool> done)
    {
        for (var i = 0; i < 400 && !done(); i++)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(5);
        }

        done().ShouldBeTrue();
    }

    private static CorrectionPreviewForm Show(CorrectionPreview preview, FakePdfRenderer renderer) => ControlTree.ShowInvisibly(
        new CorrectionPreviewForm("a.pdf", @"C:\in\a.pdf", _ => Task.FromResult(preview), renderer));

    [Fact]
    public void EveryControlHasAnAccessibleNameAndTheTitleNamesTheFile()
    {
        Sta.Run(() =>
        {
            using var form = Show(TwoChanges(), new FakePdfRenderer());
            PumpUntil(() => form.Preview is not null);

            form.Text.ShouldBe("Korrekturvorschau – a.pdf");
            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
            form.CancelButton.ShouldBe(ControlTree.Find<Button>(form, "closePreview"));
        });
    }

    [Fact]
    public void TheOriginalAndTheCorrectedFileAreShownSideBySideWithTheirMarksAndTheChangesAreListed()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(TwoChanges(), renderer);
            PumpUntil(() => form.OriginalViewer.Presenter.State.HasDocument && form.CorrectedViewer.Presenter.State.HasDocument);

            renderer.Opened.ShouldContain(@"C:\in\a.pdf");
            renderer.Opened.Count.ShouldBe(2);
            form.OriginalViewer.Presenter.State.Marks.Count.ShouldBe(1);
            var list = ControlTree.Find<ListView>(form, "changeList");
            list.Items.Count.ShouldBe(2);
            list.Items[0].Text.ShouldBe("Gesamt-Rohmasse ersetzt");
            list.Items[0].SubItems[2].Text.ShouldBe("0,00 kg");
            list.Items[0].SubItems[3].Text.ShouldBe("333,92 kg");
            ControlTree.Find<Label>(form, "previewNote").Text.ShouldContain("Noto Sans");
        });
    }

    [Fact]
    public void ARowGoesToItsPlaceOnBothPages()
    {
        Sta.Run(() =>
        {
            using var form = Show(TwoChanges(), new FakePdfRenderer());
            PumpUntil(() => form.OriginalViewer.Presenter.State.HasDocument && form.CorrectedViewer.Presenter.State.HasDocument);
            var list = ControlTree.Find<ListView>(form, "changeList");

            list.Items[1].Selected = true;

            // The second change has marks on the corrected file only (page 2); the original goes to the page of the change.
            form.CorrectedViewer.Presenter.SelectedField.ShouldBe(CorrectionPreview.FieldOf(1));
            form.CorrectedViewer.Presenter.State.PageNumber.ShouldBe(2);
            form.OriginalViewer.Presenter.State.PageNumber.ShouldBe(2);
        });
    }

    [Fact]
    public void AReasonInsteadOfAFileIsShownInGermanAndNothingIsOpened()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(new CorrectionPreview { Problem = "Die Korrektur kann erst gezeigt werden." }, renderer);
            PumpUntil(() => form.Preview is not null);

            var problem = ControlTree.Find<Label>(form, "previewProblem");
            problem.Visible.ShouldBeTrue();
            problem.Text.ShouldBe("Die Korrektur kann erst gezeigt werden.");
            renderer.Opened.ShouldBeEmpty();
        });
    }

    [Fact]
    public void AnUnexpectedErrorWhileMakingTheFileIsReportedWithoutClosingTheWindow()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(
                new CorrectionPreviewForm("a.pdf", @"C:\in\a.pdf", _ => throw new InvalidOperationException("boom"), new FakePdfRenderer()));
            PumpUntil(() => form.Preview is not null);

            ControlTree.Find<Label>(form, "previewProblem").Text.ShouldStartWith("Die Vorschau konnte nicht erstellt werden");
            form.IsDisposed.ShouldBeFalse();
        });
    }

    [Fact]
    public void TheTemporaryFileIsGoneOnceTheViewersHaveOpenedIt()
    {
        Sta.Run(() =>
        {
            var renderer = new FakePdfRenderer();
            using var form = Show(TwoChanges(), renderer);
            PumpUntil(() => form.CorrectedViewer.Presenter.State.HasDocument);
            PumpUntil(() => renderer.Opened.Count == 2 && !File.Exists(renderer.Opened.Single(path => path != @"C:\in\a.pdf")));

            File.Exists(renderer.Opened.Single(path => path != @"C:\in\a.pdf")).ShouldBeFalse();
        });
    }
}
