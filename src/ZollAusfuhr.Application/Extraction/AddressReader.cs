using System.Text.RegularExpressions;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Reads the importer and the delivery address, printed side by side below a heading line.</summary>
internal sealed class AddressReader(LayoutProfile profile, ProfilePatterns patterns, ExtractionLog log)
{
    /// <summary>Words may start slightly left of the column edge.</summary>
    private const double ColumnTolerance = 1.0;

    public (Address? Importer, Address? Delivery) Read(IReadOnlyList<PageLine> section)
    {
        var heading = patterns.AddressHeading is { } pattern
            ? Enumerable.Range(0, section.Count).Where(index => pattern.IsMatch(section[index].Text)).Select(index => (int?)index).FirstOrDefault()
            : null;
        if (heading is not { } start)
        {
            return (null, null);
        }

        var split = DeliveryColumnLeft(section[start]) - ColumnTolerance;
        var importer = new Column(InvoiceFieldNames.Importer, patterns.CountryLine);
        var delivery = new Column(InvoiceFieldNames.DeliveryAddress, patterns.CountryLine);
        for (var index = start + 1; index < section.Count && index <= start + profile.Addresses.MaxLines; index++)
        {
            var line = section[index];
            if (patterns.TableStart?.IsMatch(line.Text) == true)
            {
                break;
            }

            importer.Add(line, [.. line.Line.Words.Where(word => word.Left < split)]);
            delivery.Add(line, [.. line.Line.Words.Where(word => word.Left >= split)]);
            if (importer.Closed && (delivery.Closed || delivery.Lines.Count == 0))
            {
                break;
            }
        }

        return (Build(importer), Build(delivery));
    }

    private double DeliveryColumnLeft(PageLine heading)
    {
        var marker = profile.Addresses.DeliveryColumnText;
        var position = marker.Length == 0 ? -1 : heading.Text.IndexOf(marker, StringComparison.Ordinal);
        if (position < 0)
        {
            return double.PositiveInfinity;
        }

        var offset = 0;
        foreach (var word in heading.Line.Words)
        {
            offset += word.Text.Length + 1;
            if (offset > position)
            {
                return word.Left;
            }
        }

        return double.PositiveInfinity;
    }

    private Address? Build(Column column)
    {
        var lines = column.Lines;
        if (lines.Count == 0)
        {
            return null;
        }

        log.Sources.AddRange(column.Sources);
        if (column.CountryLine is not { } country)
        {
            log.Issue(ExtractionIssues.AddressIncomplete, column.Field);
            return new Address
            {
                Name = lines[0],
                Street = lines.Count > 1 ? lines[1] : string.Empty,
                Addition = string.Join(", ", lines.Skip(2)),
            };
        }

        var code = CountryCode.TryCreate(country.Groups["country"].Value);
        return new Address
        {
            Name = lines.Count > 1 ? lines[0] : string.Empty,
            Addition = lines.Count > 3 ? string.Join(", ", lines.Skip(1).Take(lines.Count - 3)) : string.Empty,
            Street = lines.Count > 2 ? lines[^2] : string.Empty,
            PostalCode = country.Groups["postalCode"].Value,
            City = country.Groups["city"].Value,
            Country = code.IsSuccess ? code.Value : null,
        };
    }

    /// <summary>The lines of one address; closed by the line with country, postal code and city.</summary>
    private sealed class Column(string field, Regex? countryLine)
    {
        public string Field { get; } = field;

        public List<string> Lines { get; } = [];

        public List<ValueSource> Sources { get; } = [];

        public Match? CountryLine { get; private set; }

        public bool Closed => CountryLine is not null;

        public void Add(PageLine line, IReadOnlyList<TextWord> words)
        {
            if (Closed || words.Count == 0)
            {
                return;
            }

            var source = LineSource.Of(Field, line.Page, line.Top, words);
            Lines.Add(source.Text);
            Sources.Add(source);
            if (countryLine?.Match(source.Text) is { Success: true } match)
            {
                CountryLine = match;
            }
        }
    }
}
