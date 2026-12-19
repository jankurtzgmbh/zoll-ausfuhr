using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Verification;

/// <summary>
/// Checks the structure of a corrected file against its original without trusting the writer: the original bytes are kept,
/// the appended cross-reference section is well formed and names the right objects, only the pages of the plan are replaced,
/// and everything the new objects refer to exists.
/// </summary>
internal static partial class UpdateStructureCheck
{
    private const int TableEntryLength = 20;
    private const int TailLength = 1024;

    public static List<string> Check(byte[] original, byte[] corrected, IReadOnlyCollection<int> changedPages)
    {
        var findings = new List<string>();
        if (corrected.Length <= original.Length || !corrected.AsSpan(0, original.Length).SequenceEqual(original))
        {
            findings.Add("The original bytes are not kept unchanged at the start of the file.");
            return findings;
        }

        Original before;
        try
        {
            using var document = PdfDocument.Open(original);
            var references = PageObjects.References(document.Structure);
            var outside = changedPages.Where(page => page < 1 || page > references.Count).ToList();
            if (outside.Count > 0)
            {
                findings.Add($"The plan changes page {outside[0]}, which the original does not have.");
                return findings;
            }

            before = new Original(
                document.Structure.Trailer.Size,
                document.Structure.Trailer.Root.ObjectNumber,
                [.. document.Structure.CrossReferenceTable.ObjectOffsets.Keys.Select(key => key.ObjectNumber)],
                changedPages.Distinct().ToDictionary(page => references[page - 1].ObjectNumber, page => references[page - 1].Generation));
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            findings.Add($"The original cannot be read to compare with ({exception.GetType().Name}).");
            return findings;
        }

        var update = Encoding.Latin1.GetString(corrected, original.Length, corrected.Length - original.Length);
        var section = ReadSection(update, original.Length, findings);
        if (section is null)
        {
            return findings;
        }

        if (section.Previous != StartOfCrossReference(original))
        {
            findings.Add("The update does not point back to the cross-reference section of the original.");
        }

        if (section.Root != before.Root)
        {
            findings.Add("The update names another document catalog than the original.");
        }

        CheckEntries(corrected, update, original.Length, section, before, findings);
        if (findings.Count == 0)
        {
            CheckStrictly(original, corrected, section, update, original.Length, findings);
        }

        return findings;
    }

    private static Section? ReadSection(string update, int baseOffset, List<string> findings)
    {
        if (!update.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal))
        {
            findings.Add("The file does not end with %%EOF.");
            return null;
        }

        var at = update.LastIndexOf("startxref", StringComparison.Ordinal);
        var match = at < 0 ? null : StartXrefPattern().Match(update, at);
        if (match is not { Success: true } || !long.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var start)
            || start < baseOffset || start - baseOffset >= update.Length)
        {
            findings.Add("The file does not name a cross-reference section inside the update.");
            return null;
        }

        var text = update[(int)(start - baseOffset)..at];
        try
        {
            return text.StartsWith("xref", StringComparison.Ordinal) ? ReadTable(text, start) : ReadStream(text, start);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException or InvalidOperationException)
        {
            findings.Add($"The cross-reference section is malformed: {exception.Message}");
            return null;
        }
    }

    private static Section ReadTable(string text, long start)
    {
        var entries = new List<Entry>();
        var position = text.IndexOf('\n', StringComparison.Ordinal) + 1;
        while (!text.AsSpan(position).StartsWith("trailer", StringComparison.Ordinal))
        {
            var header = SubsectionPattern().Match(text, position);
            if (!header.Success || header.Index != position)
            {
                throw new FormatException("A subsection header is missing.");
            }

            var first = long.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
            var count = int.Parse(header.Groups[2].Value, CultureInfo.InvariantCulture);
            position += header.Length;
            for (var i = 0; i < count; i++)
            {
                var row = EntryPattern().Match(text, position);
                if (!row.Success || row.Index != position || row.Length != TableEntryLength)
                {
                    throw new FormatException("An entry of the table does not have the fixed layout.");
                }

                if (row.Groups[3].Value == "n")
                {
                    entries.Add(new Entry(first + i, int.Parse(row.Groups[2].Value, CultureInfo.InvariantCulture), long.Parse(row.Groups[1].Value, CultureInfo.InvariantCulture)));
                }

                position += TableEntryLength;
            }
        }

        return Trailer(text[position..], entries, start, isStream: false);
    }

    private static Section ReadStream(string text, long start)
    {
        var header = ObjectHeaderPattern().Match(text);
        var streamAt = text.IndexOf("stream", StringComparison.Ordinal);
        if (!header.Success || streamAt < 0)
        {
            throw new FormatException("The section is neither a table nor a cross-reference stream.");
        }

        var dictionary = text[..streamAt];
        if (!XrefTypePattern().IsMatch(dictionary))
        {
            throw new FormatException("The stream is not of type /XRef.");
        }

        var widths = WidthsPattern().Match(dictionary);
        if (!widths.Success)
        {
            throw new FormatException("The stream has no /W.");
        }

        int[] w = [.. widths.Groups.Cast<Group>().Skip(1).Select(group => int.Parse(group.Value, CultureInfo.InvariantCulture))];
        var index = IndexPattern().Match(dictionary);
        var numbers = index.Success
            ? index.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(item => long.Parse(item, CultureInfo.InvariantCulture)).ToList()
            : [0L, SizeOf(dictionary)];
        var dataStart = streamAt + "stream".Length;
        dataStart += text[dataStart] == '\r' ? 2 : 1;
        var data = Encoding.Latin1.GetBytes(text[dataStart..]);
        var rowLength = w.Sum();
        var entries = new List<Entry>();
        var row = 0;
        for (var i = 0; i + 1 < numbers.Count; i += 2)
        {
            for (var k = 0; k < numbers[i + 1]; k++, row++)
            {
                var at = row * rowLength;
                if (at + rowLength > data.Length)
                {
                    throw new FormatException("The stream has fewer entries than its /Index says.");
                }

                var type = Number(data, at, w[0]);
                if (type == 1)
                {
                    entries.Add(new Entry(numbers[i] + k, (int)Number(data, at + w[0] + w[1], w[2]), Number(data, at + w[0], w[1])));
                }
            }
        }

        return Trailer(dictionary, entries, start, isStream: true);
    }

    private static Section Trailer(string dictionary, List<Entry> entries, long start, bool isStream)
    {
        var size = SizeOf(dictionary);
        var previous = PrevPattern().Match(dictionary);
        var root = RootPattern().Match(dictionary);
        if (!previous.Success || !root.Success)
        {
            throw new FormatException("The trailer has no /Prev or /Root.");
        }

        return new Section(start, size, long.Parse(previous.Groups[1].Value, CultureInfo.InvariantCulture), long.Parse(root.Groups[1].Value, CultureInfo.InvariantCulture), entries, isStream);
    }

    private static long SizeOf(string dictionary) =>
        SizePattern().Match(dictionary) is { Success: true } match
            ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : throw new FormatException("The trailer has no /Size.");

    private static long Number(byte[] data, int at, int width)
    {
        long value = 0;
        for (var i = 0; i < width; i++)
        {
            value = (value << 8) | data[at + i];
        }

        return value;
    }

    private static void CheckEntries(byte[] corrected, string update, int baseOffset, Section section, Original before, List<string> findings)
    {
        if (section.Entries.Count == 0)
        {
            findings.Add("The update names no objects.");
            return;
        }

        var seen = new HashSet<long>();
        foreach (var entry in section.Entries)
        {
            if (!seen.Add(entry.Number))
            {
                findings.Add($"Object {entry.Number} is listed twice.");
            }

            if (entry.Number >= section.Size)
            {
                findings.Add($"Object {entry.Number} is not below the declared size {section.Size}.");
            }

            if (entry.Offset < baseOffset || entry.Offset >= corrected.Length
                || !HeaderAt(update, entry.Offset - baseOffset, entry.Number, entry.Generation))
            {
                findings.Add($"Object {entry.Number} is not at the offset the cross-reference section gives.");
                continue;
            }

            if (!before.Has(entry.Number))
            {
                continue;
            }

            if (!before.Pages.TryGetValue(entry.Number, out var generation))
            {
                findings.Add($"Object {entry.Number} of the original is replaced although it is not a page the plan changes.");
            }
            else if (entry.Generation != generation)
            {
                findings.Add($"Page object {entry.Number} is replaced with generation {entry.Generation}, the original has {generation}.");
            }
        }

        if (section.Size < before.Size)
        {
            findings.Add("The update declares fewer objects than the original has.");
        }

        foreach (var page in before.Pages.Keys.Where(page => !seen.Contains(page)).Order())
        {
            findings.Add($"The update does not replace page object {page}, although the plan changes that page.");
        }

        foreach (var entry in section.Entries.Where(entry => !before.Has(entry.Number) && entry.Number < section.Size))
        {
            foreach (var (reference, _) in ReferencesIn(update, (int)(entry.Offset - baseOffset)))
            {
                if (reference >= section.Size)
                {
                    findings.Add($"Object {entry.Number} refers to object {reference}, which does not exist.");
                }
            }
        }
    }

    private static bool HeaderAt(string update, long at, long number, int generation) =>
        at >= 0 && at < update.Length && update.AsSpan((int)at).StartsWith(string.Create(CultureInfo.InvariantCulture, $"{number} {generation} obj"), StringComparison.Ordinal);

    /// <summary>The objects (number and generation) that an object of the update refers to, looked for in its dictionary part (before a stream).</summary>
    private static IEnumerable<(long Number, int Generation)> ReferencesIn(string update, int at)
    {
        var end = update.IndexOf("endobj", at, StringComparison.Ordinal);
        var stream = update.IndexOf("stream", at, StringComparison.Ordinal);
        var stop = end < 0 ? update.Length : stream >= 0 && stream < end ? stream : end;
        foreach (Match match in ReferencePattern().Matches(update[at..stop]))
        {
            yield return (long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Opens the corrected file without the repairs of PdfPig's lenient mode, so a wrong offset is not hidden. Only demanded
    /// if the original opens that way too (some programs write sloppy files, which the correction must still handle).
    /// </summary>
    private static void CheckStrictly(byte[] original, byte[] corrected, Section section, string update, int baseOffset, List<string> findings)
    {
        var strict = new ParsingOptions { UseLenientParsing = false, SkipMissingFonts = true };
        if (!Opens(original, strict, out _))
        {
            return;
        }

        if (!Opens(corrected, strict, out var reason))
        {
            findings.Add($"The corrected file does not open in strict mode: {reason}");
            return;
        }

        using var document = PdfDocument.Open(corrected, strict);
        foreach (var entry in section.Entries.Where(entry => !section.IsStream || entry.Offset != section.Start))
        {
            var token = document.Structure.GetObject(new IndirectReference(entry.Number, entry.Generation)).Data;
            if (token is NullToken)
            {
                findings.Add($"Object {entry.Number} reads as empty.");
            }

            foreach (var (reference, generation) in ReferencesIn(update, (int)(entry.Offset - baseOffset)))
            {
                if (document.Structure.GetObject(new IndirectReference(reference, generation)).Data is NullToken)
                {
                    findings.Add($"Object {entry.Number} refers to object {reference} {generation} R, which reads as empty.");
                }
            }
        }
    }

    private static bool Opens(byte[] bytes, ParsingOptions options, out string reason)
    {
        try
        {
            using var document = PdfDocument.Open(bytes, options);
            _ = document.NumberOfPages;
            reason = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            reason = $"{exception.GetType().Name}: {exception.Message}";
            return false;
        }
    }

    private static long StartOfCrossReference(byte[] file)
    {
        var tail = Encoding.Latin1.GetString(file, Math.Max(0, file.Length - TailLength), Math.Min(TailLength, file.Length));
        var at = tail.LastIndexOf("startxref", StringComparison.Ordinal);
        return at >= 0 && StartXrefPattern().Match(tail, at) is { Success: true } match
            ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : -1;
    }

    [GeneratedRegex(@"startxref\s+(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex StartXrefPattern();

    [GeneratedRegex(@"(\d+) (\d+)\r?\n", RegexOptions.CultureInvariant)]
    private static partial Regex SubsectionPattern();

    [GeneratedRegex(@"(\d{10}) (\d{5}) ([nf])[ ]?\r?\n", RegexOptions.CultureInvariant)]
    private static partial Regex EntryPattern();

    [GeneratedRegex(@"^(\d+) (\d+) obj", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectHeaderPattern();

    [GeneratedRegex(@"/W\s*\[\s*(\d+)\s+(\d+)\s+(\d+)\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex WidthsPattern();

    [GeneratedRegex(@"/Index\s*\[([\d\s]+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex IndexPattern();

    [GeneratedRegex(@"/Size\s+(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex SizePattern();

    [GeneratedRegex(@"/Prev\s+(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex PrevPattern();

    [GeneratedRegex(@"/Root\s+(\d+)\s+\d+\s+R", RegexOptions.CultureInvariant)]
    private static partial Regex RootPattern();

    [GeneratedRegex(@"(?<![\d.])(\d+) (\d+) R\b", RegexOptions.CultureInvariant)]
    private static partial Regex ReferencePattern();

    [GeneratedRegex(@"/Type\s*/XRef(?![A-Za-z0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex XrefTypePattern();

    /// <summary>What the check needs to know of the original: its size, catalog, object numbers and the page objects the plan changes (number to generation).</summary>
    private sealed record Original(long Size, long Root, HashSet<long> Objects, Dictionary<long, int> Pages)
    {
        public bool Has(long number) => number < Size || Objects.Contains(number);
    }

    private sealed record Entry(long Number, int Generation, long Offset);

    private sealed record Section(long Start, long Size, long Previous, long Root, List<Entry> Entries, bool IsStream);
}
