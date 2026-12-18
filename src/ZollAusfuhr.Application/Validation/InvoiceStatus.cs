namespace ZollAusfuhr.Application.Validation;

/// <summary>How far an invoice is from being declared (UI guidelines: bereit, prüfen, Daten fehlen).</summary>
public enum InvoiceStatus
{
    /// <summary>No findings that need attention; the invoice can be declared.</summary>
    Ready = 0,

    /// <summary>There are warnings; the user should look at them before declaring.</summary>
    Review = 1,

    /// <summary>There are errors; data is missing or invalid.</summary>
    DataMissing = 2,
}
