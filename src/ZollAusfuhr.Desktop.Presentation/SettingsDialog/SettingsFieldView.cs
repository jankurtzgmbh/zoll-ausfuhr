namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>What the window shows for one value of the chosen entry.</summary>
public sealed record SettingsFieldView
{
    /// <summary>The value of a <see cref="SettingsInputKind.Check"/> that is ticked.</summary>
    public const string Yes = "true";

    /// <summary>The value of a <see cref="SettingsInputKind.Check"/> that is not ticked.</summary>
    public const string No = "false";

    /// <summary>Gets the name of the value, as in the settings file.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the heading of the group of values this one belongs to, or an empty text.</summary>
    public string Group { get; init; } = string.Empty;

    /// <summary>Gets the label.</summary>
    public required string Label { get; init; }

    /// <summary>Gets how the value is entered.</summary>
    public required SettingsInputKind Kind { get; init; }

    /// <summary>Gets the value.</summary>
    public string Value { get; init; } = string.Empty;

    /// <summary>Gets the pick list of a code or choice.</summary>
    public IReadOnlyList<SettingsChoice> Choices { get; init; } = [];

    /// <summary>Gets a hint beside the value: what it means, e.g. the name of a customs office.</summary>
    public string Hint { get; init; } = string.Empty;

    /// <summary>Gets whether the value can be entered now.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets the problem of the value with its symbol, or an empty text.</summary>
    public string Problem { get; init; } = string.Empty;
}
