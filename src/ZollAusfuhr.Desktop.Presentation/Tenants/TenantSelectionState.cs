namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>Everything the tenant selection shows. The form only lays it out.</summary>
public sealed record TenantSelectionState
{
    /// <summary>Gets the window title.</summary>
    public required string WindowTitle { get; init; }

    /// <summary>Gets the heading.</summary>
    public required string Heading { get; init; }

    /// <summary>Gets the sentence below the heading: what to do.</summary>
    public required string Text { get; init; }

    /// <summary>Gets a problem to report above the tiles, e.g. that the tenant given with <c>--tenant</c> cannot be opened. Shown with a symbol. <see langword="null"/> if there is none.</summary>
    public string? Notice { get; init; }

    /// <summary>Gets the tiles, ordered by tenant code.</summary>
    public IReadOnlyList<TenantTileState> Tiles { get; init; } = [];

    /// <summary>Gets the code of the tile that has the focus when the selection opens: the tenant used last, otherwise the first that can be opened.</summary>
    public string? InitialId { get; init; }

    /// <summary>Gets the text instead of the tiles while loading or if there is nothing to choose, or <see langword="null"/> if there are tiles.</summary>
    public string? Message { get; init; }

    /// <summary>Gets whether <see cref="Message"/> reports a problem (shown with a symbol) and not only the loading.</summary>
    public bool MessageIsProblem { get; init; }

    /// <summary>Gets whether the tenants are still being read.</summary>
    public bool IsLoading { get; init; }

    /// <summary>Gets the label of the button that closes the selection without a choice: „Beenden“ at the start, „Abbrechen“ when switching.</summary>
    public required string CancelButton { get; init; }
}
