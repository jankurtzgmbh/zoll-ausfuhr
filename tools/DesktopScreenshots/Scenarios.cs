using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop;
using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.SettingsDialog;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>
/// The states of every screen that the UI review looks at (plan section 6.2): empty, normal, a lot of data, errors.
/// Only synthetic values (invented tenants and logos, placeholder paths); never real data.
/// </summary>
internal static class Scenarios
{
    private const string Version = "0.3.0-dev";

    public static IReadOnlyList<Scenario> All(SampleInvoices samples) =>
    [
        MainWindow("main-config-found-1280x720.png", MinimumSize, Started("--config", @"C:\Zoll-Ausfuhr\config")),
        MainWindow("main-config-found-1600x900.png", new Size(1600, 900), Started("--config", @"C:\Zoll-Ausfuhr\config")),
        MainWindow("main-config-not-set-1280x720.png", MinimumSize, Started()),
        MainWindow(
            "main-config-missing-long-path-1280x720.png",
            MinimumSize,
            Started(
                "--config",
                @"\\fileserver\abteilung\versand\ausfuhr\zoll-ausfuhr\konfiguration\mandanten\gemeinsam\nicht-vorhanden\noch-ein-ordner\config",
                "--unbekannt")),

        // Tenant selection: with a wide logo and without a logo; portrait, square, a long name, a rejected logo, an unreadable tenant.
        Selection("tenant-selection-two-1280x720.png", MinimumSize, Normal(Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()), Tile("PROBE", "Probe Textil KG"))),
        Selection(
            "tenant-selection-shapes-and-problems-1280x720.png",
            MinimumSize,
            Normal(
                Tile("BEISPIEL", "Beispiel Werkzeuge AG", SampleLogos.Portrait()),
                Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()),
                Tile("QUADRAT", "Quadrat Handels- und Vertriebsgesellschaft mit beschränkter Haftung", SampleLogos.Square()),
                Problem("PROBE", "Probe Textil KG", rejectedLogo: true),
                Unreadable("ZZ_ALT"))),
        Selection(
            "tenant-selection-notice-1280x720.png",
            MinimumSize,
            Normal(Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide())) with
            {
                Notice = DesktopText.Format("Tenant_CannotOpen", "STERN", "„tenants/STERN/tenant.json“ wurde nicht gefunden."),
            }),
        Selection("tenant-selection-loading-1280x720.png", MinimumSize, TenantSelectionPresenter.Loading(Version, switching: false)),
        Selection(
            "tenant-selection-none-1280x720.png",
            MinimumSize,
            TenantSelectionPresenter.Loading(Version, switching: true) with
            {
                Message = DesktopText.Get("Tenant_None"),
                MessageIsProblem = true,
                IsLoading = false,
            }),

        // Main window with the tenant in the header: wide, square and portrait logo, no logo, rejected logo.
        Tenant("main-tenant-wide-logo-1280x720.png", MinimumSize, "MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()),
        Tenant("main-tenant-square-logo-1280x720.png", MinimumSize, "QUADRAT", "Quadrat GmbH", SampleLogos.Square()),
        Tenant("main-tenant-portrait-logo-1280x720.png", MinimumSize, "BEISPIEL", "Beispiel Werkzeuge AG", SampleLogos.Portrait()),
        Tenant("main-tenant-no-logo-1280x720.png", MinimumSize, "PROBE", "Probe Textil KG", logo: null),
        Tenant(
            "main-tenant-logo-rejected-1280x720.png", MinimumSize, "PROBE", "Probe Textil KG", logo: null,
            logoProblem: "Das Logo ist größer als 1 MB."),
        Tenant(
            "main-tenant-long-name-1280x720.png", MinimumSize, "QUADRAT",
            "Quadrat Handels- und Vertriebsgesellschaft mit beschränkter Haftung und Compagnie", SampleLogos.Wide()),

        // Main window with the document list: loaded and checked, still being checked, long names with problems.
        Documents("main-documents-checked-1280x720.png", MinimumSize, Checked(), run: false),
        DocumentsWithOpenExports("main-open-exports-banner-1280x720.png", MinimumSize, CannedOpenExports.Three()),
        BatchDialog("batch-review-1280x720.png", MinimumSize, release: false),
        ExportDialog("export-warnings-720x680.png", new Size(720, 680)),
        OpenExportsDialog("open-exports-three-900x520.png", new Size(900, 520), CannedOpenExports.Three(), choose: 1),
        OpenExportsDialog("open-exports-one-900x520.png", new Size(900, 520), CannedOpenExports.One(), choose: null),
        OpenExportsDialog("open-exports-none-900x520.png", new Size(900, 520), CannedOpenExports.None(), choose: null),
        OpenExportsDialog("open-exports-problem-900x520.png", new Size(900, 520), CannedOpenExports.Unreadable(), choose: null),
        HistoryDialog("history-several-1100x720.png", new Size(1100, 720), CannedHistory.Several(), choose: 0),
        HistoryDialog("history-picked-up-1100x720.png", new Size(1100, 720), CannedHistory.PickedUp(), choose: 0),
        HistoryDialog("history-none-1100x720.png", new Size(1100, 720), CannedHistory.None(), choose: null),
        HistoryDialog("history-problem-1100x720.png", new Size(1100, 720), CannedHistory.Unreadable(), choose: null),
        Settings("settings-locations-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 0),
        Settings("settings-countries-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 1),
        Settings("settings-countries-errors-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 1, edit: tab =>
        {
            tab.Add();
            tab.SetValue("country", "FR");
            tab.SetValue("exitCustomsOffice", "DE0040");
            tab.SetValue("transit", "DK, Schweden");
            tab.SetValue("preference.mode", "ApprovedExporter");
        }),
        Settings("settings-preference-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 2),
        Settings("settings-general-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 3),
        Settings("settings-general-errors-1040x720.png", new Size(1040, 720), CannedSettings.Normal(), tab: 3, edit: tab =>
        {
            tab.SetValue("displayName", string.Empty);
            tab.SetValue("customsSoftware.eori", "DE");
            tab.SetValue("presentation.cutoffTime", "halb zwölf");
        }),
        Settings("settings-tenant-1040x720.png", new Size(1040, 720), CannedSettings.WithLogo(), tab: 4),
        Settings("settings-many-880x520.png", new Size(880, 520), CannedSettings.Many(), tab: 0),
        Settings("settings-problem-1040x720.png", new Size(1040, 720), CannedSettings.Unreadable(), tab: null),
        Documents("main-documents-checked-1600x900.png", new Size(1600, 900), Checked(), run: false),
        Documents("main-documents-checking-1280x720.png", MinimumSize, Checked(), run: true),
        Documents("main-documents-long-names-and-problems-1280x720.png", MinimumSize, LongNames(), run: false),

        // PDF view: every sample with its marks (acceptance of D4), a second invoice, a large zoom on a selected value, a damaged file.
        .. samples.Names.Select(name => Pdf($"pdf-{name}-1280x720.png", MinimumSize, samples, form => form.SelectEntry(samples.IndexOf(name)))),
        Pdf("pdf-standard-single-invoice-1600x900.png", new Size(1600, 900), samples, form => form.SelectEntry(samples.IndexOf("standard-single-invoice"))),
        Pdf(
            "pdf-consolidated-second-invoice-1280x720.png",
            MinimumSize,
            samples,
            form => form.SelectEntry(samples.IndexOf("consolidated-two-invoices"), invoiceIndex: 1)),
        Pdf(
            "pdf-many-items-zoom-150-selected-1280x720.png",
            MinimumSize,
            samples,
            form =>
            {
                form.SelectEntry(samples.IndexOf("many-items"));
                System.Windows.Forms.Application.DoEvents();
                var presenter = form.PdfView!.Presenter;
                while (presenter.State.CanZoomIn && presenter.State.ZoomText != "150 %")
                {
                    presenter.ZoomIn();
                }

                form.PdfView.Reveal("invoices[0].items[9].hsCode");
            }),

        // Data and findings beside the PDF (D5, layout for editing): the size of a 14" laptop at 200 % (1536 logical pixels), the smallest window,
        // a large screen, a finding jumped to, the list folded away.
        Pdf("data-non-eu-origin-1536x864.png", Laptop, samples, form => form.SelectEntry(samples.IndexOf("non-eu-origin"))),
        Pdf("data-non-eu-origin-1280x720.png", MinimumSize, samples, form =>
        {
            form.SelectEntry(samples.IndexOf("non-eu-origin"));
            System.Windows.Forms.Application.DoEvents();
            form.DataPanel!.FindingList.Items[0].Selected = true;
        }),
        Pdf("data-standard-single-invoice-1920x1080.png", Wide, samples, form => form.SelectEntry(samples.IndexOf("standard-single-invoice"))),
        Pdf("data-unknown-destination-1536x864.png", Laptop, samples, form => form.SelectEntry(samples.IndexOf("unknown-destination"))),
        Pdf("data-many-items-1536x864.png", Laptop, samples, form => form.SelectEntry(samples.IndexOf("many-items"))),
        Pdf(
            "data-consolidated-second-invoice-1536x864.png",
            Laptop,
            samples,
            form => form.SelectEntry(samples.IndexOf("consolidated-two-invoices"), invoiceIndex: 1)),
        Pdf(
            "data-finding-jump-1536x864.png",
            Laptop,
            samples,
            form =>
            {
                form.SelectEntry(samples.IndexOf("non-eu-origin"));
                System.Windows.Forms.Application.DoEvents();
                var panel = form.DataPanel!;
                var finding = panel.Presenter.State.Findings.First(finding => finding.Target == FindingTarget.Field && finding.FieldPath.Contains(".items[", StringComparison.Ordinal));
                panel.JumpTo(finding);
                var shown = panel.FindingList.Items.Cast<ListViewItem>().First(item => ReferenceEquals(item.Tag, finding) || Equals(item.Tag, finding));
                shown.Selected = true;
                shown.Focused = true;
            }),

        // Entries by hand (plan D6): what the check of a real sample lacks, a document with several invoices and many rows, a wrong value.
        Entries("entries-unknown-destination-860x680.png", new Size(860, 680), samples.Checks[samples.Paths[samples.IndexOf("unknown-destination")]], ManualInput.None),
        Entries(
            "entries-consolidated-given-860x720.png",
            new Size(860, 720),
            samples.Checks[samples.Paths[samples.IndexOf("consolidated-two-invoices")]],
            new ManualInput
            {
                Packages = 4,
                LoadCarriers = 2,
                Freight = 120.5m,
                GoodsLocation = "Lager Nord",
                PreferenceStatements = [new PreferenceStatementEntry("900201-12012027", "Der Ausführer der Waren, auf die sich dieses Handelspapier bezieht, erklärt, dass diese Waren, soweit nicht anders angegeben, präferenzbegünstigte Ursprungswaren sind.")],
            }),
        // Preview of the correction (plan D7): corrected, no correction needed, document not ready.
        Preview("preview-corrected-1536x864.png", Laptop, samples, "consolidated-two-invoices"),
        Preview("preview-no-correction-1536x864.png", Laptop, samples, "standard-single-invoice"),
        Preview("preview-not-ready-1280x720.png", new Size(1280, 720), samples, "unknown-destination"),
        Entries("entries-many-rows-860x860.png", new Size(860, 860), ManyRows(), ManualInput.None),
        Entries(
            "entries-problem-860x680.png",
            new Size(860, 680),
            samples.Checks[samples.Paths[samples.IndexOf("unknown-destination")]],
            ManualInput.None,
            form =>
            {
                form.Controls.Find("entryPackages", searchAllChildren: true)[0].Text = "drei";
                form.Controls.Find("entryExitOffice", searchAllChildren: true)[0].Text = "DE0040";
                form.TryApply();
            }),
        Pdf("data-list-folded-1536x864.png", Laptop, samples, form =>
        {
            form.SelectEntry(samples.IndexOf("non-eu-origin"));
            System.Windows.Forms.Application.DoEvents();
            form.FoldList(true);
        }),
        Pdf("data-damaged-file-1280x720.png", MinimumSize, samples, form => form.SelectEntry(samples.Paths.Count - 1)),
        Pdf("pdf-damaged-file-1280x720.png", MinimumSize, samples, form => form.SelectEntry(samples.Paths.Count - 1)),
        Pdf("pdf-nothing-selected-1280x720.png", MinimumSize, samples, form => form.SelectEntry(-1)),
    ];

    private static Size Wide { get; } = new(1920, 1080);

    // A 14" laptop at 200 %: 3072 × 1920 pixels are 1536 × 960 logical pixels, less the task bar.
    private static Size Laptop { get; } = new(1536, 864);

    private static Scenario Pdf(string fileName, Size size, SampleInvoices samples, Action<MainForm> select) =>
        new(
            fileName,
            size,
            () =>
            {
                var list = new DocumentList(new SampleInvoices.Checker(samples.Checks), "MUSTER");
                list.Add(samples.Paths);

                // The checker answers at once, so the list is complete when this returns.
                _ = list.CheckPendingAsync(CancellationToken.None);
                return new MainForm(
                    MainWindowPresenter.Initial(
                        Started("--config", @"C:\Zoll-Ausfuhr\config"),
                        Version,
                        new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH", Logo = SampleLogos.Wide() }),
                    list);
            },
            form => select((MainForm)form));

    private static Scenario Documents(string fileName, Size size, Dictionary<string, DocumentCheck> answers, bool run) =>
        new(
            fileName,
            size,
            () =>
            {
                var hold = run ? new TaskCompletionSource() : null;
                var list = new DocumentList(new CannedChecker(answers, hold), "MUSTER");
                list.Add(answers.Keys.Select(name => @"C:\Rechnungen\Eingang\" + name));
                // Without a hold the canned checks finish at once, so the list is complete when this returns; with a hold the
                // first check waits and the list shows „Prüfe Dokument 1 von n …“.
                _ = list.CheckPendingAsync(CancellationToken.None);

                return new MainForm(
                    MainWindowPresenter.Initial(
                        Started("--config", @"C:\Zoll-Ausfuhr\config"),
                        Version,
                        new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH", Logo = SampleLogos.Wide() }),
                    list);
            });

    private static Scenario DocumentsWithOpenExports(string fileName, Size size, IOpenExports openExports) =>
        new(
            fileName,
            size,
            () => new MainForm(
                MainWindowPresenter.Initial(
                    Started("--config", @"C:\Zoll-Ausfuhr\config"),
                    Version,
                    new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH", Logo = SampleLogos.Wide() }),
                new DocumentList(new CannedChecker(new Dictionary<string, DocumentCheck>()), "MUSTER"),
                openExports: openExports));

    // The batch dialog with five invented documents: two with warnings (one with an invoice exported before), one without data, one that ends open.
    private static Scenario BatchDialog(string fileName, Size size, bool release) =>
        new(
            fileName,
            size,
            () => new BatchExportForm(
                new BatchExportPresenter(
                    new CannedBatchExporter(),
                    "MUSTER",
                    [
                        new BatchDocument(1, CannedBatchExporter.Names[0], @"C:\Zoll\in\" + CannedBatchExporter.Names[0], ManualInput.None, DocumentStatus.Ready),
                        new BatchDocument(2, CannedBatchExporter.Names[1], @"C:\Zoll\in\" + CannedBatchExporter.Names[1], ManualInput.None, DocumentStatus.Review),
                        new BatchDocument(3, CannedBatchExporter.Names[2], @"C:\Zoll\in\" + CannedBatchExporter.Names[2], ManualInput.None, DocumentStatus.Review),
                        new BatchDocument(4, "Rechnung_900701.pdf", @"C:\Zoll\in\Rechnung_900701.pdf", ManualInput.None, DocumentStatus.DataMissing),
                        new BatchDocument(5, CannedBatchExporter.Names[3], @"C:\Zoll\in\" + CannedBatchExporter.Names[3], ManualInput.None, DocumentStatus.Ready),
                        new BatchDocument(6, CannedBatchExporter.Names[4], @"C:\Zoll\in\" + CannedBatchExporter.Names[4], ManualInput.None, DocumentStatus.Ready),
                    ],
                    new DateOnly(2027, 1, 13)),
                "13.01.2027 (Vorschlag)"),
            form =>
            {
                // The reviews are made when the dialog is shown; the boxes of the second document are ticked, the third is left without a tick.
                // Every wait ends after 20 seconds with a message, so that a slow machine fails the scenario instead of hanging the run.
                PumpUntil(() => form.Controls.Find("seen2", searchAllChildren: true).Length > 0);
                ((CheckBox)form.Controls.Find("seen2", searchAllChildren: true)[0]).Checked = true;
                if (release)
                {
                    var button = (Button)form.Controls.Find("releaseBatch", searchAllChildren: true)[0];
                    button.PerformClick();
                    PumpUntil(() => !button.Visible);
                }
            });

    private static void PumpUntil(Func<bool> done)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(20))
            {
                throw new TimeoutException("The dialog did not reach its state within 20 seconds.");
            }

            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    private static Scenario ExportDialog(string fileName, Size size) =>
        new(
            fileName,
            size,
            () => new ExportForm(
                CannedBatchExporter.Names[2],
                new ExportDialogPresenter(new CannedBatchExporter(), "MUSTER", @"C:\Zoll\in\" + CannedBatchExporter.Names[2], ManualInput.None, null),
                showPreview: null),
            form => PumpUntil(() => form.Controls.Find("accept0", searchAllChildren: true).Length > 0));

    private static Scenario OpenExportsDialog(string fileName, Size size, IOpenExports openExports, int? choose) =>
        new(
            fileName,
            size,
            () => new OpenExportsForm(new OpenExportsPresenter(openExports, "MUSTER")),
            choose is null ? null : form => ((ListView)form.Controls.Find("openExportsList", searchAllChildren: true)[0]).Items[choose.Value].Selected = true);

    private static Scenario HistoryDialog(string fileName, Size size, IExportHistory history, int? choose) =>
        new(
            fileName,
            size,
            () => new HistoryForm(new HistoryPresenter(history, "MUSTER")),
            form =>
            {
                // The list is read when the dialog is shown. Every wait ends after 20 seconds with a message, so that a slow machine fails the scenario instead of hanging the run.
                var list = (ListView)form.Controls.Find("historyList", searchAllChildren: true)[0];
                var overview = (Label)form.Controls.Find("historyOverview", searchAllChildren: true)[0];
                PumpUntil(() => list.Items.Count > 0 || (overview.Text.Length > 0 && !overview.Text.StartsWith("Das Exportprotokoll wird", StringComparison.Ordinal)));
                if (choose is { } index)
                {
                    list.Items[index].Selected = true;
                    var details = (TextBox)form.Controls.Find("historyDetails", searchAllChildren: true)[0];
                    PumpUntil(() => details.Text.Contains("Archivkopie", StringComparison.Ordinal));
                }
            });

    // The settings are loaded when the dialog is shown; an edit is made in the presenter and shown by choosing the tab's page again.
    private static Scenario Settings(string fileName, Size size, SettingsPresenter presenter, int? tab, Action<SettingsTab>? edit = null) =>
        new(
            fileName,
            size,
            () => new SettingsForm(presenter, (_, _) => true),
            form =>
            {
                var status = (Label)form.Controls.Find("settingsStatus", searchAllChildren: true)[0];
                PumpUntil(() => !status.Text.StartsWith("Einstellungen werden", StringComparison.Ordinal));
                if (tab is not { } index)
                {
                    return;
                }

                var tabs = (TabControl)form.Controls.Find("settingsTabs", searchAllChildren: true)[0];
                tabs.SelectedIndex = index;
                if (presenter.Tabs[index] is TenantTab)
                {
                    PumpUntil(() => form.Controls.Find("logoPreview", searchAllChildren: true)[0].Controls.Count > 0);
                }

                if (edit is not null)
                {
                    edit(presenter.Tabs[index]);
                    ((SettingsForm)form).ShowDraft();
                }
            });

    private static DocumentCheck One(string number, DocumentStatus status, int errors = 0, int warnings = 0) =>
        new() { Invoices = [new InvoiceCheck(number, 1, status, errors, warnings)], Errors = errors, Warnings = warnings };

    private static Dictionary<string, DocumentCheck> Checked() => new()
    {
        ["standard-single-invoice.pdf"] = One("900101-12012027", DocumentStatus.Ready),
        ["consolidated-two-invoices.pdf"] = new DocumentCheck
        {
            Invoices = [new InvoiceCheck("900201-12012027", 1, DocumentStatus.Ready, 0, 0), new InvoiceCheck("900202-12012027", 2, DocumentStatus.DataMissing, 2, 0)],
            Errors = 2,
        },
        ["freight-item.pdf"] = One("900301-12012027", DocumentStatus.Review, warnings: 1),
        ["non-eu-origin.pdf"] = One("900401-12012027", DocumentStatus.Review, warnings: 3),
        ["unknown-destination.pdf"] = One("900501-12012027", DocumentStatus.DataMissing, errors: 1, warnings: 1),
        ["many-items.pdf"] = One("900601-12012027", DocumentStatus.Ready),
    };

    private static Dictionary<string, DocumentCheck> LongNames() => new()
    {
        ["Rechnung_Muster_Moebel_an_Probe_Textil_Lieferung_Januar_2027_Sammelrechnung_mit_Fracht_und_Verpackung_endgueltig_final_v3_korrigiert_nach_Rueckfrage_Einkauf_und_Versand_Abteilung_Ausfuhr_Nr_4711_0815.pdf"] = One("900701-12012027", DocumentStatus.Review, warnings: 2),
        ["scan0042.pdf"] = new DocumentCheck { ReadProblem = "Die Datei enthält keinen lesbaren Text. Bitte eine PDF mit Textebene verwenden." },
        ["standard-single-invoice.pdf"] = One("900101-12012027", DocumentStatus.Ready),
    };

    private static Scenario Entries(string fileName, Size size, DocumentCheck check, ManualInput given, Action<ManualEntriesForm>? prepare = null) =>
        new(
            fileName,
            size,
            () => new ManualEntriesForm(ManualEntriesPresenter.Layout("Rechnung_900501-12012027.pdf", check, given)),
            prepare is null ? null : form => prepare((ManualEntriesForm)form));

    private static Scenario Preview(string fileName, Size size, SampleInvoices samples, string sample) =>
        new(
            fileName,
            size,
            () => new CorrectionPreviewForm(
                sample + ".pdf",
                samples.Paths[samples.IndexOf(sample)],
                _ => Task.FromResult(samples.Previews[sample]),
                new WindowsPdfRenderer()));

    private static DocumentCheck ManyRows() => new()
    {
        Hints = new ManualEntryHints
        {
            GoodsLocations = ["Lager Nord", "Lager Süd", "Außenlager Hafen"],
            PackagesMissing = true,
            LoadCarriersMissing = true,
            Invoices =
            [
                new InvoiceHints("900801-12012027", "CH", "Der Ausführer erklärt, dass diese Waren präferenzbegünstigte Ursprungswaren sind.", [.. Enumerable.Range(1, 6).Select(n => new ItemHints(n.ToString(System.Globalization.CultureInfo.InvariantCulture), n % 2 == 0 ? "Beschlagsatz für Schubladenführung mit Selbsteinzug, verzinkt, links und rechts" : "Schraube", false))]),
                new InvoiceHints("900802-12012027", "NO", null, [new ItemHints("1", "Montageschiene", false), new ItemHints("2", "Verbinder", true)]),
            ],
        },
    };

    private static Size MinimumSize => new(1280, 720);

    // Every folder that does not contain "nicht-vorhanden" counts as existing, so the scenarios do not depend on the machine.
    private static StartupOptions Started(params string[] args) =>
        StartupOptions.Parse(args, _ => null, path => !path.Contains("nicht-vorhanden", StringComparison.Ordinal));

    private static Scenario MainWindow(string fileName, Size size, StartupOptions options) =>
        new(fileName, size, () => new MainForm(MainWindowPresenter.Initial(options, Version)));

    private static Scenario Tenant(string fileName, Size size, string id, string name, LogoView? logo, string? logoProblem = null) =>
        new(
            fileName,
            size,
            () => new MainForm(
                MainWindowPresenter.Initial(
                    Started("--config", @"C:\Zoll-Ausfuhr\config"), Version, new ActiveTenant { Id = id, DisplayName = name, Logo = logo, LogoProblem = logoProblem }),
                new DocumentList(new CannedChecker(new Dictionary<string, DocumentCheck>()), id)));

    private static Scenario Selection(string fileName, Size size, TenantSelectionState state) =>
        new(fileName, size, () => new TenantSelectionForm(state));

    private static TenantSelectionState Normal(params TenantTileState[] tiles) => new()
    {
        WindowTitle = DesktopText.Format("Tenant_SelectWindowTitle", Version),
        Heading = DesktopText.Get("Tenant_SelectHeading"),
        Text = DesktopText.Get("Tenant_SelectText"),
        CancelButton = DesktopText.Get("Tenant_CancelExit"),
        Tiles = tiles,
        InitialId = tiles.FirstOrDefault(t => t.IsEnabled)?.Id,
    };

    private static TenantTileState Tile(string id, string name, LogoView? logo = null) => new()
    {
        Id = id,
        DisplayName = name,
        Tenant = new ActiveTenant { Id = id, DisplayName = name, Logo = logo },
        ToolTip = name,
        AccessibleName = DesktopText.Format("Tenant_TileAccessible", name, id),
    };

    private static TenantTileState Problem(string id, string name, bool rejectedLogo)
    {
        var detail = DesktopText.Get("Logo_TooLarge");
        return new TenantTileState
        {
            Id = id,
            DisplayName = name,
            Tenant = new ActiveTenant { Id = id, DisplayName = name, LogoProblem = rejectedLogo ? detail : null },
            Note = DesktopText.Get("Tenant_LogoRejected"),
            HasProblem = true,
            Detail = detail,
            ToolTip = name + Environment.NewLine + detail,
            AccessibleName = DesktopText.Format("Tenant_TileAccessibleWithNote", name, id, DesktopText.Get("Tenant_LogoRejected")),
        };
    }

    private static TenantTileState Unreadable(string id) => new()
    {
        Id = id,
        DisplayName = id,
        Note = DesktopText.Get("Tenant_Unreadable"),
        HasProblem = true,
        Detail = "„tenants/ZZ_ALT/tenant.json“ hat die Dateiversion 9.",
        ToolTip = id,
        AccessibleName = DesktopText.Format("Tenant_TileAccessibleWithNote", id, id, DesktopText.Get("Tenant_Unreadable")),
    };
}
