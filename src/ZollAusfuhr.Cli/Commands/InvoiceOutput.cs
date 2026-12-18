namespace ZollAusfuhr.Cli.Commands;

/// <summary>How <c>invoice read</c> prints its result.</summary>
internal enum InvoiceOutput
{
    Text = 0,

    Json = 1,

    JsonWithSources = 2,
}
