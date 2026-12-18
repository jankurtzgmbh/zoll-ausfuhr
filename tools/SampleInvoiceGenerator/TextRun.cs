namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>A piece of text; <paramref name="Top"/> is measured from the upper page edge.</summary>
internal sealed record TextRun(double X, double Top, string Text, double Size, bool AlignRight);
