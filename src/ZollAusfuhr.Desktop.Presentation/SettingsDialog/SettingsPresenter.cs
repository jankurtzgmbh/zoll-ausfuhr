using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>
/// The window „Einstellungen“ (plan D11, D12): the settings of the tenant as a draft in tabs, checked with every change, saved only without errors
/// and only if nobody else saved meanwhile.
/// </summary>
/// <param name="service">Loads, checks and saves the settings.</param>
/// <param name="messages">Gives the German texts of findings and errors.</param>
/// <param name="logos">Reads the logo for the preview.</param>
/// <param name="invoices">Reads the invoice a letterhead is taken from.</param>
/// <param name="tenantId">The code of the tenant.</param>
public sealed class SettingsPresenter(
    TenantSettingsService service, MessageCatalog messages, ITenantLogoSource logos, IDocumentTextReader invoices, string tenantId)
{
    private const int MostChangesShown = 12;

    private LoadedTenantSettings? loaded;
    private TenantSettingsReview? review;
    private GoodsLocationsTab? locations;
    private DestinationCountriesTab? countries;
    private TenantDraft? draft;

    /// <summary>Gets the tabs; empty until the settings are loaded.</summary>
    public IReadOnlyList<SettingsTab> Tabs { get; private set; } = [];

    /// <summary>Gets the findings: errors and warnings of the tabs, and errors of the other settings.</summary>
    public IReadOnlyList<SettingsFindingView> Findings { get; private set; } = [];

    /// <summary>Gets why the settings cannot be shown, or <see langword="null"/>.</summary>
    public string? Problem { get; private set; }

    /// <summary>Gets what happened last (saved, not saved and why), or an empty text.</summary>
    public string Notice { get; private set; } = string.Empty;

    /// <summary>Gets whether something was changed and not saved yet.</summary>
    public bool HasChanges => review?.IsEdited == true || UnreadableCount > 0;

    /// <summary>Gets whether „Speichern“ is possible: something was changed and nothing blocks it.</summary>
    public bool CanSave => review is { IsEdited: true, Blocking.Count: 0 } && UnreadableCount == 0;

    /// <summary>Gets whether settings were stored since the window opened, so that the open documents have to be checked again.</summary>
    public bool WasSaved { get; private set; }

    /// <summary>Gets the sentence about the state of the draft.</summary>
    public string Status => (review, (review?.Blocking.Count ?? 0) + UnreadableCount) switch
    {
        (null, _) => string.Empty,
        (_, 1) => DesktopText.Get("Settings_StatusErrorOne"),
        (_, > 1) and var (_, errors) => DesktopText.Format("Settings_StatusErrorMany", errors),
        ({ IsEdited: true }, _) => DesktopText.Get("Settings_StatusChanged"),
        _ => DesktopText.Get("Settings_StatusUnchanged"),
    };

    private int UnreadableCount => Tabs.Sum(tab => tab.Unreadable.Count);

    /// <summary>Loads the settings, also again after a conflict; changes that were not saved are lost.</summary>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var id = TenantId.TryCreate(tenantId);
        var result = id.IsSuccess
            ? await Task.Run(() => service.LoadAsync(id.Value, cancellationToken), cancellationToken).ConfigureAwait(true)
            : id.Error!;
        Notice = string.Empty;
        if (!result.IsSuccess)
        {
            loaded = null;
            review = null;
            Tabs = [];
            Findings = [];
            Problem = messages.Format(result.Error!);
            return;
        }

        Problem = null;
        Open(result.Value);
    }

    /// <summary>Adds the letterhead of an invoice to the draft; <see cref="Notice"/> says how it ended. It is stored only with „Speichern“.</summary>
    /// <param name="path">The path of the invoice.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task TakeLetterheadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (draft is null)
        {
            return;
        }

        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        var read = await Task.Run(() => invoices.ReadAsync(path, cancellationToken), cancellationToken).ConfigureAwait(true);
        if (!read.IsSuccess)
        {
            Notice = messages.Format(read.Error!);
            return;
        }

        if (read.Value.Letterhead is not { } letterhead)
        {
            Notice = DesktopText.Format("Settings_LetterheadNone", name);
            return;
        }

        var known = draft.Value.Letterheads;
        if (LetterheadEntry.Contains(known, letterhead))
        {
            Notice = DesktopText.Format("Settings_LetterheadKnown", name);
            return;
        }

        // Through the tab, like a line typed in: the draft is checked and the change is named before saving.
        Tabs.OfType<GeneralTab>().Single().SetValue(GeneralTab.LetterheadsField, string.Join(Environment.NewLine, known.Append(LetterheadEntry.Create(letterhead, name))));
        Notice = DesktopText.Format("Settings_LetterheadTaken", name);
    }

    /// <summary>Saves the draft. After a conflict nothing is lost: the draft stays until <see cref="LoadAsync"/>.</summary>
    /// <param name="cancellationToken">Cancels the saving before anything is written.</param>
    public async Task<SettingsSaveEnd> SaveAsync(CancellationToken cancellationToken)
    {
        if (!CanSave)
        {
            return SettingsSaveEnd.Failed;
        }

        var (current, edit) = (loaded!, Edit());
        var result = await Task.Run(() => service.SaveAsync(current, edit, cancellationToken), cancellationToken).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            Notice = messages.Format(result.Error!);
            return result.Error!.Kind == ErrorKind.Conflict ? SettingsSaveEnd.Conflict : SettingsSaveEnd.Failed;
        }

        WasSaved = true;
        var chosen = Tabs.Select(tab => tab.Selected).ToList();
        Open(result.Value.Settings);
        for (var index = 0; index < chosen.Count; index++)
        {
            Tabs[index].Select(chosen[index]);
        }

        Notice = DesktopText.Get(result.Value.AuditError is null ? "Settings_Saved" : "Settings_SavedWithoutAudit");
        if (result.Value.ImportFolderMissing)
        {
            Notice = DesktopText.Format("Settings_ImportFolderMissing", Notice, draft!.Value.Storage.DeclarationsFolder);
        }

        return SettingsSaveEnd.Saved;
    }

    /// <summary>Gets the question before saving: what has to be looked at again, then every change with its old and new value.</summary>
    public ConfirmContent SaveConfirmation()
    {
        var changes = review?.Changes ?? [];
        var lines = Tabs.SelectMany(tab => tab.Describe(changes)).ToList();
        var shown = lines.Count > MostChangesShown ? lines.Take(MostChangesShown - 1).Append(DesktopText.Format("Settings_MoreChanges", lines.Count - MostChangesShown + 1)) : lines;
        var questions = Tabs.SelectMany(tab => tab.Questions).ToList();
        if (questions.Count > 0)
        {
            shown = [.. questions, string.Empty, .. shown];
        }

        return Confirmation("Settings_SaveHeading", string.Join(Environment.NewLine, shown.Append(string.Empty).Append(DesktopText.Get("Settings_SaveText"))), "Settings_Save", "Common_Cancel");
    }

    /// <summary>Gets the question before the window closes with changes that are not saved.</summary>
    public static ConfirmContent DiscardConfirmation() =>
        Confirmation("Settings_DiscardHeading", DesktopText.Get("Settings_DiscardText"), "Settings_DiscardButton", "Settings_KeepEditing");

    /// <summary>Gets the question after a conflict.</summary>
    public static ConfirmContent ReloadConfirmation() =>
        Confirmation("Settings_ConflictHeading", DesktopText.Get("Settings_ConflictText"), "Settings_Reload", "Settings_KeepEditing");

    private static ConfirmContent Confirmation(string headingKey, string text, string confirmKey, string cancelKey) => new()
    {
        Caption = DesktopText.Get("Settings_Title"),
        Heading = DesktopText.Get(headingKey),
        Text = text,
        ConfirmButton = DesktopText.Get(confirmKey),
        CancelButton = DesktopText.Get(cancelKey),
    };

    private void Open(LoadedTenantSettings settings)
    {
        loaded = settings;
        var values = new TenantDraft(settings.Tenant);
        draft = values;
        locations = new GoodsLocationsTab(settings, messages);
        countries = new DestinationCountriesTab(settings, messages, () => values.Value.Preference);
        Tabs = [locations, countries, new PreferenceTextsTab(messages, values), new GeneralTab(messages, values), new TenantTab(messages, values, logos)];
        foreach (var tab in Tabs)
        {
            tab.Edited += (_, _) =>
            {
                Notice = string.Empty;
                Check();
            };
        }

        Check();
    }

    private TenantSettingsEdit Edit() => new([.. locations!.Entries], [.. countries!.Entries]) { Values = draft!.Value };

    private void Check()
    {
        review = TenantSettingsService.Review(loaded!, Edit());
        foreach (var tab in Tabs)
        {
            tab.ShowIssues(review.Issues);
        }

        // Errors first, and those that can be corrected here before the ones of other settings.
        var typed =
            from tab in Tabs.Select((value, index) => (Value: value, Index: index))
            from entry in tab.Value.Unreadable
            select new SettingsFindingView(
                DesktopText.Get("Documents_SymbolMissing"), tab.Value.Place(-1, entry.Field), entry.Message, Severity.Error, tab.Index, -1, entry.Field);
        Findings = [.. review.Issues.Select(Finding).OfType<SettingsFindingView>().Concat(typed).OrderBy(finding => finding.Severity == Severity.Error ? 0 : 1).ThenBy(finding => finding.Tab < 0 ? 1 : 0)];
    }

    // Of the settings outside this window only errors are named: they stop the use of the tenant, whatever is saved here.
    private SettingsFindingView? Finding(ValidationIssue issue)
    {
        var symbol = DesktopText.Get(issue.Severity == Severity.Error ? "Documents_SymbolMissing" : "Documents_SymbolReview");
        var tab = Tabs.ToList().FindIndex(candidate => candidate.Owns(issue));
        if (tab < 0)
        {
            return issue.Severity == Severity.Error
                ? new SettingsFindingView(symbol, DesktopText.Get("Settings_PlaceOther"), messages.Format(issue), issue.Severity, -1, -1, string.Empty)
                : null;
        }

        var (row, field) = Tabs[tab].Locate(issue);
        return issue.Severity == Severity.Info
            ? null
            : new SettingsFindingView(symbol, Tabs[tab].Place(row, field), messages.Format(issue), issue.Severity, tab, row, field);
    }
}
