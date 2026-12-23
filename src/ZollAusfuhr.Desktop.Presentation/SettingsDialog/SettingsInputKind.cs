namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>How a value of the settings is entered.</summary>
public enum SettingsInputKind
{
    /// <summary>A line of text.</summary>
    Text = 0,

    /// <summary>A code, typed in upper case, with a list of known codes to pick from.</summary>
    Code = 1,

    /// <summary>One of a fixed list.</summary>
    Choice = 2,

    /// <summary>Yes or no.</summary>
    Check = 3,

    /// <summary>A long text over several lines of the box, without line breaks of its own.</summary>
    LongText = 4,

    /// <summary>A list, one entry per line.</summary>
    Lines = 5,
}
