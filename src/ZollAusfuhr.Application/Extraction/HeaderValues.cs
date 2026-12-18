using System.Globalization;
using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Finds the header values of one invoice and converts them; the first matching line wins.</summary>
internal sealed class HeaderValues
{
    private readonly Dictionary<HeaderField, (PageLine Line, Group Group)> _found = [];
    private readonly LayoutProfile _profile;
    private readonly ExtractionLog _log;

    public HeaderValues(IReadOnlyList<PageLine> section, LayoutProfile profile, ProfilePatterns patterns, ExtractionLog log)
    {
        _profile = profile;
        _log = log;
        foreach (var (field, pattern) in patterns.HeaderFields)
        {
            var hit = section
                .Select(line => (Line: line, Group: pattern.Match(line.Text).Groups["value"]))
                .FirstOrDefault(candidate => candidate.Group.Success);
            if (hit.Line is not null)
            {
                _found.TryAdd(field, hit);
            }
        }
    }

    public InvoiceNumber? Number() =>
        Read(HeaderField.InvoiceNumber, InvoiceFieldNames.Number, text => Optional(InvoiceNumber.TryCreate(text)));

    public string? DeliveryNoteNumber() =>
        Read(HeaderField.DeliveryNoteNumber, InvoiceFieldNames.DeliveryNoteNumber, text => text.Trim().Length > 0 ? text.Trim() : null);

    public Incoterm? Incoterm() =>
        Read(HeaderField.Incoterm, InvoiceFieldNames.Incoterm, text => Optional(Domain.ValueObjects.Incoterm.TryCreate(text)));

    public DateOnly? Date()
    {
        var date = Read<object>(HeaderField.InvoiceDate, InvoiceFieldNames.Date, text => DateOnly.TryParseExact(
            text.Trim(), _profile.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null);
        return (DateOnly?)date;
    }

    public int? Packages()
    {
        var count = Read<object>(HeaderField.Packages, InvoiceFieldNames.Packages, text => int.TryParse(
            text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null);
        return (int?)count;
    }

    public Mass? Mass(HeaderField field, string name) =>
        Read(field, name, text => NumberText.Parse(text, _profile.AmountSeparator) is { } kilograms
            ? Optional(Domain.ValueObjects.Mass.TryCreate(kilograms))
            : null);

    public Money? Money(HeaderField field, string name, string currency) =>
        Read(field, name, text => NumberText.Parse(text, _profile.AmountSeparator) is { } amount
            ? Optional(Domain.ValueObjects.Money.TryCreate(amount, currency))
            : null);

    private static T? Optional<T>(Result<T> result)
        where T : class => result.IsSuccess ? result.Value : null;

    private T? Read<T>(HeaderField field, string name, Func<string, T?> convert)
        where T : class
    {
        if (!_found.TryGetValue(field, out var hit))
        {
            return null;
        }

        var value = convert(hit.Group.Value);
        if (value is null)
        {
            _log.Unreadable(name, hit.Group.Value);
        }
        else
        {
            _log.Add(LineSource.Of(name, hit.Line, hit.Group));
        }

        return value;
    }
}
