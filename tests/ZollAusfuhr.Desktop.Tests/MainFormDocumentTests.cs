using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class MainFormDocumentTests
{
    private static StartupOptions Found { get; } = new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };

    private static ActiveTenant Tenant { get; } = new() { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };

    [Fact]
    public void AnEmptyListShowsTheEmptyStateWithTheOneActionAndNoList()
    {
        Sta.Run(() =>
        {
            using var form = Show(new Checker());

            Find<Control>(form, "emptyState").Visible.ShouldBeTrue();
            Find<ListView>(form, "documentList").Visible.ShouldBeFalse();
            ControlTree.FindItem(form, "removeDocuments")!.Enabled.ShouldBeFalse();
            ControlTree.FindItem(form, "openFiles")!.Enabled.ShouldBeTrue();
            Find<Label>(form, "emptyText").Text.ShouldBe("PDF hierher ziehen oder mit Strg+O öffnen.");
            Find<Button>(form, "emptyOpenFiles").Text.ShouldBe("PDF öffnen …");
            Find<SingleLineLabel>(form, "statusText").Text.ShouldStartWith("Konfiguration:");
        });
    }

    [Fact]
    public void LoadedDocumentsAreListedWithSymbolWordAndFindings()
    {
        Sta.Run(() =>
        {
            var checker = new Checker();
            checker.Answers["b.pdf"] = new DocumentCheck { Invoices = [new InvoiceCheck("2", 1, DocumentStatus.DataMissing, 2, 0)], Errors = 2 };
            using var form = Show(checker);

            form.OpenFiles([@"C:\in\a.pdf", @"C:\in\b.pdf"]);

            var list = Find<ListView>(form, "documentList");
            list.Visible.ShouldBeTrue();
            Find<Control>(form, "emptyState").Visible.ShouldBeFalse();
            Find<GroupBox>(form, "documentArea").Text.ShouldBe("Dokumente (2)");
            list.Items.Cast<ListViewItem>().Select(item => string.Join(" | ", item.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(sub => sub.Text))).ShouldBe(
                ["✔ | bereit | a.pdf", "✖ | Daten fehlen | b.pdf"]);
            list.Items[1].ToolTipText.ShouldEndWith("2 Fehler");
            Find<SingleLineLabel>(form, "statusText").Text.ShouldBe("2 Dokumente · 1 bereit · 1 Daten fehlen");
            form.OpenDocumentCount.ShouldBe(2);
        });
    }

    [Fact]
    public void EntriesByHandCanBeEditedOnlyForACheckedDocumentThatOffersThem()
    {
        Sta.Run(() =>
        {
            var checker = new Checker();
            checker.Answers["a.pdf"] = new DocumentCheck
            {
                Invoices = [new InvoiceCheck("1", 1, DocumentStatus.DataMissing, 1, 0)],
                Errors = 1,
                Hints = new ZollAusfuhr.Application.Validation.ManualEntryHints { PackagesMissing = true },
            };
            using var form = Show(checker);
            ControlTree.FindItem(form, "editEntries")!.Enabled.ShouldBeFalse();
            ControlTree.FindItem(form, "menuEntries")!.Enabled.ShouldBeFalse();

            form.OpenFiles([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
            Pump();
            form.SelectEntry(0);
            Pump();
            ControlTree.FindItem(form, "editEntries")!.Enabled.ShouldBeTrue();
            ControlTree.FindItem(form, "menuEntries")!.Enabled.ShouldBeTrue();

            form.SelectEntry(1);
            Pump();
            ControlTree.FindItem(form, "editEntries")!.Enabled.ShouldBeFalse();
        });
    }

    [Fact]
    public void InvoicesOfASeveralInvoicePdfAreIndentedBelowIt()
    {
        Sta.Run(() =>
        {
            var checker = new Checker();
            checker.Answers["s.pdf"] = new DocumentCheck
            {
                Invoices = [new InvoiceCheck("11", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("12", 2, DocumentStatus.Review, 0, 1)],
                Warnings = 1,
            };
            using var form = Show(checker);

            form.OpenFiles([@"C:\in\s.pdf"]);

            var list = Find<ListView>(form, "documentList");
            list.Items.Count.ShouldBe(3);
            list.Items[1].SubItems[2].Text.ShouldEndWith("Rechnung 11 (ab Seite 1)");
            list.Items[1].SubItems[2].Text.ShouldStartWith(" ");
            form.OpenDocumentCount.ShouldBe(1);
        });
    }

    [Fact]
    public void ARunningCheckShowsProgressAndCancel()
    {
        Sta.Run(() =>
        {
            var checker = new Checker { Gate = new TaskCompletionSource() };
            using var form = Show(checker);

            form.OpenFiles([@"C:\in\a.pdf", @"C:\in\b.pdf"]);

            Find<ProgressBar>(form, "checkProgress").Visible.ShouldBeTrue();
            Find<Button>(form, "cancelChecking").Visible.ShouldBeTrue();
            Find<SingleLineLabel>(form, "statusText").Text.ShouldBe("Prüfe Dokument 1 von 2 …");
            Find<ListView>(form, "documentList").Items[0].SubItems[1].Text.ShouldBe("wird geprüft");

            Find<Button>(form, "cancelChecking").PerformClick();
            Pump();

            Find<ProgressBar>(form, "checkProgress").Visible.ShouldBeFalse();
            Find<ListView>(form, "documentList").Items[0].SubItems[1].Text.ShouldBe("nicht geprüft");
        });
    }

    [Fact]
    public void SkippedFilesAreReportedInTheStatusBarWithASymbol()
    {
        Sta.Run(() =>
        {
            using var form = Show(new Checker());

            form.OpenFiles([@"C:\in\a.pdf", @"C:\in\notiz.txt"]);

            Find<SingleLineLabel>(form, "statusText").Text.ShouldStartWith("1 Datei übersprungen: keine PDF-Datei.");
            Find<Label>(form, "statusSymbol").Visible.ShouldBeTrue();
        });
    }

    [Fact]
    public void RemoveIsOnlyPossibleWithASelection()
    {
        Sta.Run(() =>
        {
            using var form = Show(new Checker());
            form.OpenFiles([@"C:\in\a.pdf"]);
            var remove = ControlTree.FindItem(form, "removeDocuments")!;
            var removeMenu = ControlTree.FindItem(form, "menuRemove")!;
            var list = Find<ListView>(form, "documentList");

            // The first loaded document is selected at once, so that it is shown beside the list.
            remove.Enabled.ShouldBeTrue();
            list.Items[0].Selected = false;
            remove.Enabled.ShouldBeFalse();
            removeMenu.Enabled.ShouldBeFalse();
            list.Items[0].Selected = true;

            remove.Enabled.ShouldBeTrue();
        });
    }

    [Fact]
    public void WithSeveralDocumentsSelectedExportTakesAllOfThem()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(new MainForm(
                MainWindowPresenter.Initial(Found, "0.3.0", Tenant), new DocumentList(new Checker(), Tenant.Id), new FakePdfRenderer(),
                exporter: new NoExporter()));
            form.OpenFiles([@"C:\in\a.pdf", @"C:\in\b.pdf"]);
            var export = ControlTree.FindItem(form, "exportDocument")!;
            var list = Find<ListView>(form, "documentList");
            PumpUntil(() => export.Enabled);
            export.ToolTipText.ShouldBe("Rechnung und XML erzeugen (Strg+E)");

            list.Items[0].Selected = true;
            list.Items[1].Selected = true;

            export.Enabled.ShouldBeTrue();
            export.ToolTipText.ShouldBe("Die ausgewählten Dokumente nacheinander exportieren (Strg+E)");
        });
    }

    [Fact]
    public void FilesCanBeDroppedOnTheWindowAndOnTheList()
    {
        Sta.Run(() =>
        {
            using var form = Show(new Checker());

            form.AllowDrop.ShouldBeTrue();
            Find<ListView>(form, "documentList").AllowDrop.ShouldBeTrue();
            Find<Control>(form, "emptyState").AllowDrop.ShouldBeTrue();
        });
    }

    [Fact]
    public void EveryControlHasAnAccessibleNameWithDocuments()
    {
        Sta.Run(() =>
        {
            using var form = Show(new Checker());
            form.OpenFiles([@"C:\in\a.pdf"]);

            ControlTree.All(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ShouldBeEmpty();
        });
    }

    [Fact]
    public void WithoutATenantNothingCanBeLoaded()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(new MainForm(MainWindowPresenter.Initial(Found, "0.3.0")));

            form.OpenFiles([@"C:\in\a.pdf"]);

            form.OpenDocumentCount.ShouldBe(0);
            ControlTree.All(form).Any(c => c.Name == "emptyOpenFiles").ShouldBeFalse();
        });
    }

    [Fact]
    public void ClosingAndDisposingTheWindowTwiceIsHarmless()
    {
        Sta.Run(() =>
        {
            var form = Show(new Checker());

            form.Close();
            Should.NotThrow(form.Dispose);
        });
    }

    // The continuation of a cancelled check is posted to the message queue of the window.
    [Fact]
    public void TheSelectionStaysOnItsDocumentWhenAnEarlierDocumentGetsInvoiceLines()
    {
        Sta.Run(() =>
        {
            var checker = new Checker { HeldGate = new TaskCompletionSource() };
            checker.Held.Add("s.pdf");
            checker.Answers["s.pdf"] = TwoInvoices;
            using var form = Show(checker);
            form.OpenFiles([@"C:\in\s.pdf", @"C:\in\e.pdf"]);
            form.SelectEntry(1);
            Pump();
            var list = Find<ListView>(form, "documentList");
            list.Items.Count.ShouldBe(2);

            // s.pdf is checked now and gets two lines of its own below it; the lines of e.pdf move down by two.
            checker.HeldGate.SetResult();
            PumpUntil(() => list.Items.Count == 4);

            list.SelectedItems.Count.ShouldBe(1);
            ((DocumentRow)list.SelectedItems[0].Tag!).Name.ShouldBe("e.pdf");
            form.PdfView!.DocumentPath.ShouldBe(@"C:\in\e.pdf");
        });
    }

    [Fact]
    public void TheInvoiceChosenInThePickerBecomesTheSelectedLineAndIsShownInThePdf()
    {
        Sta.Run(() =>
        {
            var checker = new Checker();
            checker.Answers["s.pdf"] = TwoInvoices;
            using var form = Show(checker);
            form.OpenFiles([@"C:\in\s.pdf"]);
            Pump();
            var list = Find<ListView>(form, "documentList");

            form.DataPanel!.Presenter.SelectInvoice(1);
            Pump();

            list.SelectedItems.Count.ShouldBe(1);
            ((DocumentRow)list.SelectedItems[0].Tag!).InvoiceIndex.ShouldBe(1);
            form.DataPanel.Presenter.State.InvoiceIndex.ShouldBe(1);
            form.PdfView!.Presenter.SelectedField.ShouldBe("invoices[1].number");
        });
    }

    [Fact]
    public void AClosedWindowIsNotTouchedByAChecksThatEndsAfterwards()
    {
        Sta.Run(() =>
        {
            var checker = new Checker { Gate = new TaskCompletionSource() };
            var documents = new DocumentList(checker, Tenant.Id);
            var form = ControlTree.ShowInvisibly(new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", Tenant), documents, new FakePdfRenderer()));
            form.OpenFiles([@"C:\in\a.pdf"]);
            Pump();

            form.Close();
            form.Dispose();
            checker.Gate.SetResult();
            PumpUntil(() => !documents.IsChecking);

            documents.Entries.Single().Status.ShouldBe(DocumentStatus.NotChecked);
        });
    }

    private static readonly DocumentCheck TwoInvoices = new()
    {
        Invoices = [new InvoiceCheck("11", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("12", 2, DocumentStatus.Ready, 0, 0)],
        Details = [new InvoiceDetails(0, "11", [], [], [], [], []), new InvoiceDetails(1, "12", [], [], [], [], [])],
        Marks = [new SourceMark("invoices[1].number", "Rechnungsnummer", "12", 2, 100, 50, 160, 62)],
        Pages = [new PageSize(595, 842), new PageSize(595, 842)],
    };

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
        for (var i = 0; i < 3; i++)
        {
            System.Windows.Forms.Application.DoEvents();
        }
    }

    private static MainForm Show(Checker checker) => ControlTree.ShowInvisibly(
        new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", Tenant), new DocumentList(checker, Tenant.Id), new FakePdfRenderer()));

    private static T Find<T>(Control root, string name)
        where T : Control => ControlTree.Find<T>(root, name);

    private sealed class NoExporter : IDocumentExporter
    {
        public Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ExportResultView> ExportAsync(
            string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class Checker : IDocumentChecker
    {
        public Dictionary<string, DocumentCheck> Answers { get; } = new(StringComparer.OrdinalIgnoreCase);

        public TaskCompletionSource? Gate { get; init; }

        /// <summary>Gets the file names whose check waits for <see cref="HeldGate"/>; the others are answered at once.</summary>
        public HashSet<string> Held { get; } = new(StringComparer.OrdinalIgnoreCase);

        public TaskCompletionSource? HeldGate { get; init; }

        public async Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
        {
            if (Gate is not null)
            {
                await Gate.Task.WaitAsync(cancellationToken);
            }

            var name = path[(path.LastIndexOf('\\') + 1)..];
            if (HeldGate is not null && Held.Contains(name))
            {
                await HeldGate.Task.WaitAsync(cancellationToken);
            }

            return Answers.TryGetValue(name, out var check)
                ? check
                : new DocumentCheck { Invoices = [new InvoiceCheck("1", 1, DocumentStatus.Ready, 0, 0)] };
        }
    }
}
