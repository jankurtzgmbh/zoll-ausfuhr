using System.Globalization;
using System.Xml.Linq;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>
/// Compares two <c>E_EXP_DAT</c> files element by element: the file of the previous solution (1.0.3) with the one of this
/// application. Formatting and an empty element versus a missing one do not count (the writer leaves empty optional fields
/// out); numbers are compared by value. Differences that were decided on purpose are marked with their code.
/// </summary>
public static class ExpDatComparer
{
    /// <summary>The largest file that is compared (a declaration with 999 items stays far below).</summary>
    public const int MaxChars = 5_000_000;

    /// <summary>Compares two files.</summary>
    /// <param name="expected">The text of the file to compare with (from the previous solution).</param>
    /// <param name="actual">The text of the file of this application.</param>
    /// <param name="ignoredElements">Names of elements that are left out of the comparison.</param>
    /// <returns>The differences in file order, or an error if a file is not readable.</returns>
    public static Result<IReadOnlyList<ExpDatDifference>> Compare(string expected, string actual, IReadOnlySet<string>? ignoredElements = null)
    {
        var left = Flatten(expected, "expected", ignoredElements);
        if (!left.IsSuccess)
        {
            return left.Error!;
        }

        var right = Flatten(actual, "actual", ignoredElements);
        if (!right.IsSuccess)
        {
            return right.Error!;
        }

        var differences = new List<ExpDatDifference>();
        foreach (var (path, value) in left.Value)
        {
            if (!right.Value.TryGetValue(path, out var other))
            {
                differences.Add(Mark(new ExpDatDifference(path, ExpDatDifferenceKind.MissingInActual, value, null, null), right.Value));
            }
            else if (!SameValue(path, value, other))
            {
                differences.Add(Mark(new ExpDatDifference(path, ExpDatDifferenceKind.Changed, value, other, null), right.Value));
            }
        }

        differences.AddRange(right.Value
            .Where(entry => !left.Value.ContainsKey(entry.Key))
            .Select(entry => Mark(new ExpDatDifference(entry.Key, ExpDatDifferenceKind.OnlyInActual, null, entry.Value, null), right.Value)));
        return differences;
    }

    /// <summary>Reads the reference of the declaration (<c>vo01RefnrVorsystem</c>), used to pair files of both solutions.</summary>
    /// <param name="xml">The text of the file.</param>
    /// <returns>The reference, or an error if the file is not readable or has none.</returns>
    public static Result<string> ReferenceOf(string xml)
    {
        var document = Parse(xml, "file");
        if (!document.IsSuccess)
        {
            return document.Error!;
        }

        var reference = document.Value.Descendants("vo01RefnrVorsystem").FirstOrDefault()?.Value.Trim();
        return string.IsNullOrEmpty(reference)
            ? OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayElementMissing, "vo01RefnrVorsystem")
            : reference;
    }

    internal static Result<XDocument> Parse(string xml, string which)
    {
        ArgumentNullException.ThrowIfNull(xml);

        // A document type declaration could define entities that blow up on reading; the files of Z-ATLAS have none.
        if (xml.Length > MaxChars || xml.Contains("<!DOCTYPE", StringComparison.Ordinal) || xml.Contains("<!ENTITY", StringComparison.Ordinal))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.CompareXmlInvalid, which);
        }

        try
        {
            return XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException exception)
        {
            return new OperationError(ErrorKind.Invalid, ExportMessageKeys.CompareXmlInvalid, [which]) { Detail = exception.Message };
        }
    }

    private static Result<Dictionary<string, string>> Flatten(string xml, string which, IReadOnlySet<string>? ignored)
    {
        var document = Parse(xml, which);
        if (!document.IsSuccess)
        {
            return document.Error!;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (document.Value.Root is { } root)
        {
            Collect(root, root.Name.LocalName, ignored, values);
        }

        return values;
    }

    private static void Collect(XElement element, string path, IReadOnlySet<string>? ignored, Dictionary<string, string> values)
    {
        var children = element.Elements().ToList();
        if (children.Count == 0)
        {
            // An empty element carries no value, like a missing one.
            var text = element.Value.Trim();
            if (text.Length > 0)
            {
                values[path] = text;
            }

            return;
        }

        var counters = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var child in children)
        {
            var name = child.Name.LocalName;
            if (ignored?.Contains(name) == true)
            {
                continue;
            }

            counters[name] = counters.GetValueOrDefault(name) + 1;
            Collect(child, IsListEntry(name) ? $"{path}/{name}[{counters[name]}]" : $"{path}/{name}", ignored, values);
        }
    }

    // The entries of the lists (items, route stops, packages, documents, means of transport) are numbered in the path.
    private static bool IsListEntry(string name) => name.Length > 4 && name.StartsWith("im", StringComparison.Ordinal) && char.IsAsciiLetterOrDigit(name[2]) && char.IsAsciiLetterOrDigit(name[3]) && char.IsAsciiLetterOrDigit(name[4]);

    // Only the fields that carry an amount, a quantity or a count are compared as numbers. Codes such as HS numbers stay text:
    // "0123" and "123" are different codes.
    private static readonly HashSet<string> AmountElements = new(StringComparer.Ordinal)
    {
        "ja10GvRechnungspreis", "ja10GesamtRohmasse", "ja12AhsWert", "ja12Rohmasse", "ja12Eigenmasse", "ja12AhsMenge", "ja14Anzahl", "ja14HauptpackPos",
    };

    private static bool SameValue(string path, string left, string right) =>
        string.Equals(left, right, StringComparison.Ordinal)
        || (AmountElements.Contains(path[(path.LastIndexOf('/') + 1)..]) && TryNumber(left, out var a) && TryNumber(right, out var b) && a == b);

    private static bool TryNumber(string text, out decimal number) =>
        decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);

    private static ExpDatDifference Mark(ExpDatDifference difference, IReadOnlyDictionary<string, string> actual) =>
        difference with { DeviationCode = ExpDatDeviations.Explain(difference, actual) };
}
