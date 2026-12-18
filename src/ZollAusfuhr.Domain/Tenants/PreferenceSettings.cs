namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Preference defaults and statement texts of a tenant (specification 8).</summary>
public sealed record PreferenceSettings
{
    /// <summary>Gets the mode used for destinations without own rule.</summary>
    public PreferenceMode DefaultMode { get; init; } = PreferenceMode.None;

    /// <summary>Gets the statement language used for destinations without own rule.</summary>
    public string DefaultLanguage { get; init; } = "de";

    /// <summary>Gets the invoice value up to which <see cref="PreferenceMode.WithoutAuthorisation"/> applies.</summary>
    public decimal? ValueThresholdEur { get; init; }

    /// <summary>Gets the mode used above the value threshold.</summary>
    public PreferenceMode AboveThresholdMode { get; init; } = PreferenceMode.MovementCertificate;

    /// <summary>Gets the statement texts keyed by <c>Mode.language</c>, e.g. <c>ApprovedExporter.de</c>.</summary>
    public IReadOnlyDictionary<string, string> Statements { get; init; } = new Dictionary<string, string>();

    /// <summary>Builds the key of a statement text.</summary>
    /// <param name="mode">The preference mode.</param>
    /// <param name="language">The language code.</param>
    /// <returns>The key, e.g. <c>ApprovedExporter.de</c>.</returns>
    public static string StatementKey(PreferenceMode mode, string language) => $"{mode}.{language}";

    /// <summary>Determines whether a mode prints a statement on the invoice.</summary>
    /// <param name="mode">The preference mode.</param>
    /// <returns><see langword="true"/> if the mode needs a statement text.</returns>
    public static bool RequiresStatement(PreferenceMode mode) =>
        mode is PreferenceMode.ApprovedExporter or PreferenceMode.RegisteredExporter or PreferenceMode.WithoutAuthorisation;

    /// <summary>Returns the statement text for a mode and language.</summary>
    /// <param name="mode">The preference mode.</param>
    /// <param name="language">The language code.</param>
    /// <returns>The text, or <see langword="null"/> if none is configured.</returns>
    public string? StatementFor(PreferenceMode mode, string language) =>
        Statements.TryGetValue(StatementKey(mode, language), out var text) ? text : null;
}
