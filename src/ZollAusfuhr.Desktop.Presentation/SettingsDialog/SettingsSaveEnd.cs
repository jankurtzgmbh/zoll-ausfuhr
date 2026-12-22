namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>How saving ended.</summary>
public enum SettingsSaveEnd
{
    /// <summary>The settings are stored.</summary>
    Saved = 0,

    /// <summary>Somebody else saved meanwhile; nothing was stored.</summary>
    Conflict = 1,

    /// <summary>Nothing was stored; <see cref="SettingsPresenter.Notice"/> says why.</summary>
    Failed = 2,
}
