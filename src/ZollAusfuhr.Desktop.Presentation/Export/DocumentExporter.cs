using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Corrections;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>
/// Reviews and releases an export with <see cref="DeclarationExportService"/>, the service behind <c>declaration export</c>, so that the window
/// writes the same files for the same entries. Everything the user decides is part of <see cref="ExportInput"/>.
/// </summary>
public sealed class DocumentExporter(DeclarationExportService service, MessageCatalog messages) : IDocumentExporter
{
    /// <inheritdoc/>
    public async Task<ExportReviewView> ReviewAsync(
        string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manual);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new ExportReviewView { Problem = messages.Format(id.Error!) };
        }

        var input = manual.ToExportInput() with { PresentationDate = presentationDate };
        var result = await Task.Run(() => service.ReviewAsync(id.Value, path, input, cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? From(result.Value, messages) : new ExportReviewView { Problem = messages.Format(result.Error!) };
    }

    /// <inheritdoc/>
    public async Task<ExportResultView> ExportAsync(
        string tenantId, string path, ManualInput manual, DateOnly? presentationDate, string? reviewStamp, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manual);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return NotCreated(messages.Format(id.Error!));
        }

        // The warnings accepted are those of the released review: the core writes only if it would write what that review showed.
        var input = manual.ToExportInput() with { PresentationDate = presentationDate, AcceptWarnings = reviewStamp is not null, ReviewStamp = reviewStamp };
        try
        {
            var result = await Task.Run(() => service.ExportAsync(id.Value, path, input, cancellationToken), cancellationToken).ConfigureAwait(false);
            return result.IsSuccess ? From(result.Value, messages) : From(result.Error!, messages);
        }
        catch (ExportNotBegunException exception)
        {
            // Known to have written nothing: the document stays exportable. Every other unexpected failure goes on to the window.
            return NotCreated(DesktopText.Format("Export_NotCreatedUnexpected", exception.InnerException!.Message));
        }
    }

    /// <summary>Turns the review into what the dialog shows.</summary>
    /// <param name="review">The review of the core.</param>
    /// <param name="messages">Formats the German texts of findings.</param>
    public static ExportReviewView From(ExportReview review, MessageCatalog messages)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(messages);
        var findings = review.Issues
            .Select(issue => (Issue: issue, Level: Level(issue.Severity)))
            .OrderByDescending(entry => entry.Level)
            .Select((entry, index) =>
            {
                var text = messages.Format(entry.Issue);
                if (!string.IsNullOrWhiteSpace(entry.Issue.Suggestion))
                {
                    text = DesktopText.Format("Details_WithSuggestion", text, entry.Issue.Suggestion);
                }

                return new ExportFinding(index, entry.Level, InvoiceDetailsBuilder.Symbol(entry.Level), InvoiceDetailsBuilder.Word(entry.Level), entry.Issue.Code, text)
                {
                    Subject = ExportFinding.IsEarlierExport(entry.Issue.Code) ? FirstInvoice(entry.Issue) : string.Empty,
                };
            })
            .ToList();
        var several = review.Declarations.Count > 1;
        return new ExportReviewView
        {
            Findings = findings,
            Declarations = [.. review.Declarations.Select((declaration, index) => Summarize(declaration, index, several, index < review.Preferences.Count ? review.Preferences[index] : null))],
            Corrections = [.. review.Corrections.Select(InvoiceCorrectionPreviewer.KindText)],
            Stamp = review.Stamp,
            PresentationDate = review.Declarations.Count > 0 ? DateOnly.FromDateTime(review.Declarations[0].PresentationFrom) : null,
        };
    }

    private static DeclarationSummary Summarize(ExportDeclaration declaration, int index, bool several, PreferenceMode? preference)
    {
        var consignee = declaration.Consignee;
        var recipient = string.Join(", ", new[] { consignee.Name, consignee.City }.Where(part => part.Length > 0));
        var lines = new List<SummaryLine>
        {
            new(DesktopText.Get("Export_Invoices"), string.Join(", ", declaration.InvoiceNumbers)),
            new(DesktopText.Get("Export_Recipient"), recipient),
            new(DesktopText.Get("Export_Destination"), declaration.Destination.Value),
            new(DesktopText.Get("Export_ExitOffice"), declaration.ExitCustomsOffice.Value),
            new(DesktopText.Get("Export_GoodsLocation"), DesktopText.Format("Export_GoodsLocationValue", declaration.GoodsLocation.Name, declaration.ExportCustomsOffice.Value)),
            new(DesktopText.Get("Export_Value"), DesktopText.Format("Export_ValueValue", declaration.InvoiceValue.Amount, declaration.InvoiceValue.Currency)),
            new(DesktopText.Get("Export_GrossMass"), DesktopText.Format("Export_GrossMassValue", declaration.GrossMass.Kilograms)),
            new(DesktopText.Get("Export_Packages"), declaration.Repacked
                ? DesktopText.Format("Export_PackagesRepacked", declaration.Packages)
                : declaration.Packages.ToString(System.Globalization.CultureInfo.GetCultureInfo("de-DE"))),
            new(DesktopText.Get("Export_LoadCarriers"), declaration.LoadCarriers.ToString(System.Globalization.CultureInfo.GetCultureInfo("de-DE"))),
            new(DesktopText.Get("Export_Preference"), PreferenceText(preference)),
            new(
                DesktopText.Get("Export_Presentation"),
                DesktopText.Format("Export_PresentationValue", declaration.PresentationFrom, declaration.PresentationTo)),
        };
        var title = several ? DesktopText.Format("Export_DeclarationTitle", index + 1, string.Join(", ", declaration.InvoiceNumbers)) : string.Empty;
        return new DeclarationSummary(title, lines);
    }

    /// <summary>Gets the words for the preference that applies to a declaration: how the preferential origin is proven, not whether goods are EU goods.</summary>
    /// <param name="preference">The preference of the declaration; <see langword="null"/> if it is not known.</param>
    public static string PreferenceText(PreferenceMode? preference) => preference switch
    {
        PreferenceMode.None => DesktopText.Get("Export_PreferenceNone"),
        PreferenceMode.ApprovedExporter => DesktopText.Get("Export_PreferenceApproved"),
        PreferenceMode.RegisteredExporter => DesktopText.Get("Export_PreferenceRegistered"),
        PreferenceMode.WithoutAuthorisation => DesktopText.Get("Export_PreferenceWithout"),
        PreferenceMode.MovementCertificate => DesktopText.Get("Export_PreferenceCertificate"),
        _ => string.Empty,
    };

    /// <summary>Turns the outcome of an export into what the dialog shows.</summary>
    /// <param name="outcome">The outcome of the core.</param>
    /// <param name="messages">Formats the German texts of findings and errors.</param>
    public static ExportResultView From(DeclarationExportOutcome outcome, MessageCatalog messages)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(messages);
        if (outcome.ReviewChanged)
        {
            return new ExportResultView
            {
                Kind = ExportResultKind.Changed,
                Title = DesktopText.Get("Export_NotCreated"),
                Details = [DesktopText.Get("Export_Changed")],
            };
        }

        if (!outcome.Exported)
        {
            return NotCreated(DesktopText.Get(outcome.WarningsUnconfirmed ? "Export_NotCreatedWarnings" : "Export_NotCreatedBlocked"));
        }

        var files = new List<ExportedFile>();
        if (outcome.InvoiceFile is { } invoice)
        {
            files.Add(new ExportedFile(NameOf(invoice), invoice));
        }

        files.AddRange(outcome.ArchiveFiles.Select(file => new ExportedFile(NameOf(file), file)));
        files.AddRange(outcome.Files.Select(file => new ExportedFile(NameOf(file), file)));
        var folder = outcome.Files.Count > 0 ? FolderOf(outcome.Files[0]) : string.Empty;
        if (outcome.FollowUpErrors.Count == 0)
        {
            return new ExportResultView
            {
                Kind = ExportResultKind.Created,
                Title = DesktopText.Get("Export_Created"),
                Details = [.. outcome.LearningErrors.Select(messages.Format)],
                Files = files,
                Folder = folder,
            };
        }

        return new ExportResultView
        {
            Kind = ExportResultKind.Open,
            Title = DesktopText.Get("Export_FollowUpFailed"),
            Details = [.. outcome.FollowUpErrors.Concat(outcome.LearningErrors).Select(messages.Format), DesktopText.Get("Export_DoNotRepeat")],
            Files = files,
            Folder = folder,
        };
    }

    /// <summary>Turns the error of an export into what the dialog shows.</summary>
    /// <param name="error">The error of the core.</param>
    /// <param name="messages">Formats the German text of the error.</param>
    public static ExportResultView From(OperationError error, MessageCatalog messages)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(messages);
        var text = messages.Format(error);

        // Files that could not be taken back may include a published declaration file: the export stays open. So it does in the log if the
        // clean removal could not be entered. Each of these texts says itself what is there and what to do.
        return error.MessageKey is ExportMessageKeys.RollbackFailed or ExportMessageKeys.RollbackFileGone or ExportMessageKeys.RolledBackNotLogged
            ? new ExportResultView
            {
                Kind = ExportResultKind.Open,
                Title = DesktopText.Get("Export_FollowUpFailed"),
                Details = [text],
            }
            : NotCreated(text);
    }

    private static ExportResultView NotCreated(string reason) => new()
    {
        Kind = ExportResultKind.NotCreated,
        Title = DesktopText.Get("Export_NotCreated"),
        Details = [reason],
    };

    private static FindingLevel Level(Severity severity) => severity switch
    {
        Severity.Error => FindingLevel.Error,
        Severity.Warning => FindingLevel.Warning,
        _ => FindingLevel.Info,
    };

    // The invoice numbers of a finding about an earlier export are its first argument, separated by commas; the first one finds the entry in the history.
    private static string FirstInvoice(ValidationIssue issue) =>
        issue.Arguments.Count > 0 && issue.Arguments[0] is string numbers
            ? numbers.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty
            : string.Empty;

    private static string NameOf(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];

    private static string FolderOf(string path)
    {
        var separator = path.LastIndexOfAny(['\\', '/']);
        return separator < 0 ? string.Empty : path[..separator];
    }
}
