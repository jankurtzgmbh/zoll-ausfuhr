using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>The regular expressions of a layout profile, built once per extraction (threat T5: with a time limit).</summary>
internal sealed class ProfilePatterns
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);

    /// <exception cref="ArgumentException">A pattern is not a valid regular expression.</exception>
    public ProfilePatterns(LayoutProfile profile, string freightItemPattern)
    {
        InvoiceStart = Optional(profile.InvoiceStartPattern);
        HeaderFields = [.. profile.HeaderFields
            .Where(rule => !string.IsNullOrWhiteSpace(rule.Pattern))
            .Select(rule => (rule.Field, Optional(rule.Pattern)!))];
        AddressHeading = Optional(profile.Addresses.HeadingPattern);
        CountryLine = Optional(profile.Addresses.CountryLinePattern);
        TableStart = Optional(profile.ItemTable.StartPattern);
        TableEnd = Optional(profile.ItemTable.EndPattern);
        Row = Optional(profile.ItemTable.RowPattern);
        Weight = Optional(profile.ItemTable.WeightPattern);
        SetHeader = Optional(profile.ItemTable.SetHeaderPattern);
        StatementStart = Optional(profile.Statement.StartPattern);
        StatementEnd = Optional(profile.Statement.EndPattern);
        Freight = Optional(freightItemPattern);
        Ignore = [.. profile.IgnorePatterns.Select(Optional).OfType<Regex>()];
    }

    public Regex? InvoiceStart { get; }

    public IReadOnlyList<(HeaderField Field, Regex Pattern)> HeaderFields { get; }

    public Regex? AddressHeading { get; }

    public Regex? CountryLine { get; }

    public Regex? TableStart { get; }

    public Regex? TableEnd { get; }

    public Regex? Row { get; }

    public Regex? Weight { get; }

    public Regex? SetHeader { get; }

    public Regex? StatementStart { get; }

    public Regex? StatementEnd { get; }

    public Regex? Freight { get; }

    public IReadOnlyList<Regex> Ignore { get; }

    public bool IsItemLine(string text) => Row?.IsMatch(text) == true || Weight?.IsMatch(text) == true;

    private static Regex? Optional(string pattern) =>
        string.IsNullOrWhiteSpace(pattern) ? null : new Regex(pattern, RegexOptions.CultureInvariant, Timeout);
}
