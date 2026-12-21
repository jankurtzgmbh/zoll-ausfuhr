namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>What the date control of the window shows: the proposal of the tenant's rules and the time window.</summary>
/// <param name="Date">The proposed date (next working day, cut-off time and holidays of the goods location); <see langword="null"/> if it cannot be worked out.</param>
/// <param name="Window">The time window of the presentation, e.g. „08:00–10:00“; empty if unknown.</param>
/// <param name="Problem">Why there is no proposal; empty if there is one.</param>
public sealed record PresentationProposal(DateOnly? Date, string Window, string Problem);

/// <summary>Works out the presentation date of the tenant (specification 4).</summary>
public interface IPresentationDates
{
    /// <summary>Proposes the date as of now.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<PresentationProposal> ProposeAsync(string tenantId, CancellationToken cancellationToken);

    /// <summary>Checks a date chosen by hand: in the past (<c>PRES001</c>), not a working day, too far ahead.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="day">The date.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One line per finding, each with its symbol and word; empty if the date is fine.</returns>
    Task<IReadOnlyList<PresentationFinding>> CheckAsync(string tenantId, DateOnly day, CancellationToken cancellationToken);
}

/// <summary>A finding about a chosen presentation date.</summary>
/// <param name="IsError">The date must be changed (the export is blocked).</param>
/// <param name="Text">Symbol, word, code and text in one line.</param>
public sealed record PresentationFinding(bool IsError, string Text);
