using System.Globalization;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// Decides what has to change on an invoice PDF (specification 9): the gross mass including load carriers, the packages, total
/// weights that the invoice prints as 0,00, and the preference statement. It works on the places where the extraction found the
/// values and writes nothing; the result is a <see cref="CorrectionPlan"/> that a writer carries out.
/// </summary>
public sealed class CorrectionPlanner(ITextMeasurer measurer)
{
    /// <summary>The label of the line for the gross mass including load carriers; the previous solution looked for the same text.</summary>
    private const string LoadCarrierLabel = "Ladungstr";

    private const double DefaultFontSize = 10;
    private const double LineFactor = 1.25;
    private const double MinFontSize = 7;
    private const double FontStep = 0.25;
    private const double Tolerance = 0.5;

    /// <summary>New text keeps this distance (about 6 mm, a usual printer margin) from the page edges.</summary>
    private const double PageMargin = 18;

    /// <summary>The part of a line of text above the baseline and the part below it, in font sizes.</summary>
    private const double Ascent = 0.8;
    private const double Descent = 0.2;

    /// <summary>A word further from the value than this (in font sizes) is not its unit but other text on the line.</summary>
    private const double MaxUnitGapInFontSizes = 1.0;

    /// <summary>Plans the correction of one invoice.</summary>
    /// <param name="target">The invoice whose PDF is corrected.</param>
    /// <param name="declaration">All invoices of the declaration, including <paramref name="target"/>; sums and the value limit are taken over them.</param>
    /// <param name="pages">The pages of the document that belong to <paramref name="target"/>.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="layout">The layout profile that was used to read the invoice; it tells how numbers are written.</param>
    /// <param name="input">What the user confirmed.</param>
    /// <returns>The plan.</returns>
    public CorrectionPlan Plan(
        ExtractedInvoice target,
        IReadOnlyList<ExtractedInvoice> declaration,
        IReadOnlyList<TextPage> pages,
        Tenant tenant,
        LayoutProfile layout,
        CorrectionInput input)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(input);

        var context = new Context(target, declaration, pages, tenant, layout, input, [], []);
        TotalMasses(context);
        var anchor = LoadCarriers(context);
        anchor = Packages(context, anchor);
        Statement(context, anchor);
        return new CorrectionPlan(context.Steps, context.Issues);
    }

    /// <summary>Rounds a printed value to two decimals, half away from zero; the check of the corrected invoice uses the same rule.</summary>
    internal static decimal Printed(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Number(decimal value, DecimalSeparator separator) =>
        Printed(value).ToString("N2", CultureInfo.GetCultureInfo(separator == DecimalSeparator.Comma ? "de-DE" : "en-US"));

    private static string Normalize(string text) =>
        string.Concat(text.Where(character => !char.IsWhiteSpace(character))).ToLowerInvariant();

    /// <summary>Returns the line at a baseline, or null.</summary>
    private static (TextPage Page, TextLine Line)? LineAt(Context context, int page, double baseline) =>
        context.Pages.Where(p => p.Number == page)
            .SelectMany(p => p.Lines.Select(line => (Page: p, Line: line)))
            .Where(entry => Math.Abs(entry.Line.Top - baseline) <= Tolerance)
            .Select(entry => ((TextPage, TextLine)?)entry)
            .FirstOrDefault();

    private static double FontSizeAt(Context context, ValueSource source) =>
        LineAt(context, source.Page, source.Top)?.Line.Words
            .FirstOrDefault(word => Math.Abs(word.Left - source.Left) <= Tolerance)?.FontSize
        ?? LineAt(context, source.Page, source.Top)?.Line.Words[0].FontSize
        ?? DefaultFontSize;

    private static ValueSource? SourceOf(Context context, string field) =>
        context.Target.Sources.FirstOrDefault(source => source.Field == field);

    /// <summary>A total weight that the invoice prints as 0,00 is replaced by the sum of the lines (decision of the previous solution).</summary>
    private static void TotalMasses(Context context)
    {
        Total(context, InvoiceFieldNames.TotalGrossMass, CorrectionKind.TotalGrossMass, context.Target.Invoice.TotalGrossMass, item => item.GrossMass);
        Total(context, InvoiceFieldNames.TotalNetMass, CorrectionKind.TotalNetMass, context.Target.Invoice.TotalNetMass, item => item.NetMass);
    }

    private static void Total(Context context, string field, CorrectionKind kind, Domain.ValueObjects.Mass? printed, Func<LineItem, Domain.ValueObjects.Mass?> mass)
    {
        var source = SourceOf(context, field);
        if (source is null || printed is not { Kilograms: <= 0m })
        {
            return;
        }

        var sum = context.Declaration.SelectMany(extracted => extracted.Invoice.Items).Sum(item => mass(item)?.Kilograms ?? 0m);
        if (sum <= 0m || LineAt(context, source.Page, source.Top) is not { } found)
        {
            return;
        }

        // The printed value is followed by its unit; both are written again so that the longer number cannot run into the unit.
        var rest = ValueAndUnit(found.Line.Words, source);
        var removals = rest.Select(word => new TextRemoval(source.Page, word.Left, word.Right, word.Top, word.Text)).ToList();
        var text = string.Join(' ', rest.Skip(1).Select(word => word.Text).Prepend(Number(sum, context.Layout.AmountSeparator)));
        var size = rest[0].FontSize;
        context.Steps.Add(new CorrectionStep(kind, removals, [new TextInsertion(source.Page, source.Left, rest[0].Top, text, size, source.Left, rest[0].Top)]));
    }

    /// <summary>
    /// The printed value and the words that follow it closely (its unit). Other text on the same baseline, such as a statement that stands
    /// in a column to the right of the totals, does not belong to the value and must neither be removed nor moved next to it.
    /// </summary>
    private static List<TextWord> ValueAndUnit(IReadOnlyList<TextWord> words, ValueSource source)
    {
        var rest = new List<TextWord>();
        foreach (var word in words.Where(word => word.Left >= source.Left - Tolerance).OrderBy(word => word.Left))
        {
            if (rest.Count > 0 && word.Left - rest[^1].Right > rest[0].FontSize * MaxUnitGapInFontSizes)
            {
                break;
            }

            rest.Add(word);
        }

        return rest;
    }

    /// <summary>Returns the line below which new lines are written, and writes the gross mass including load carriers.</summary>
    private Anchor? LoadCarriers(Context context)
    {
        var label = FindLoadCarrierLine(context);
        var anchor = FindAnchor(context, label);
        var declarationInvoices = context.Declaration.Select(extracted => extracted.Invoice).ToList();
        var printed = declarationInvoices.Sum(invoice => invoice.GrossMassIncludingLoadCarriers?.Kilograms ?? 0m);
        var mass = GrossMassRule.For(declarationInvoices, context.Tenant, context.Input.LoadCarriers);
        if (printed > 0m || mass <= 0m || !context.Input.WriteDeclarationTotals)
        {
            return anchor;
        }

        var text = Number(mass, context.Layout.AmountSeparator) + " kg";
        if (label is { } line)
        {
            // The line stands there with a blank (underscores): the value is written into it, as the previous solution did.
            // The reader may join the blank to the label ("Ladungsträger:____"); the value starts where the underscores do.
            // The baseline is that of the label's own word: a line may also hold words of another column whose baseline is a point or two
            // higher (a printed statement at the right), and the line's top is then theirs.
            var blank = line.Line.Words.FirstOrDefault(word => word.Text.Contains('_', StringComparison.Ordinal));
            var labelWord = line.Line.Words.FirstOrDefault(word => word.Text.Contains(LoadCarrierLabel, StringComparison.OrdinalIgnoreCase)) ?? line.Line.Words[^1];
            var word = blank ?? labelWord;
            var left = blank is null
                ? labelWord.Right + 4
                : blank.Left + measurer.Width(line.Page.Number, blank.Left, word.Top, blank.Text[..blank.Text.IndexOf('_', StringComparison.Ordinal)], blank.FontSize) + 2;
            Add(context, CorrectionKind.GrossMassWithLoadCarriers, [], [new TextInsertion(line.Page.Number, left, word.Top - 1.5, text, word.FontSize, word.Left, word.Top)]);
            return anchor;
        }

        if (anchor is null)
        {
            context.Issues.Add(CorrectionIssues.NoPlaceFound.For(InvoiceFieldNames.GrossMassIncludingLoadCarriers, "Bruttogewicht inkl. Ladungsträger"));
            return null;
        }

        var below = anchor.Below();
        var written = "Bruttogewicht inkl. Ladungsträger: " + text;
        return AddIfRoom(context, InvoiceFieldNames.GrossMassIncludingLoadCarriers, "Bruttogewicht inkl. Ladungsträger", CorrectionKind.GrossMassWithLoadCarriers, [], [anchor.Write(below, written)])
            ? below
            : anchor;
    }

    private Anchor? Packages(Context context, Anchor? anchor)
    {
        if (context.Target.Invoice.Packages is > 0 || context.Input.Packages is not > 0 || !context.Input.WriteDeclarationTotals)
        {
            return anchor;
        }

        if (anchor is null)
        {
            context.Issues.Add(CorrectionIssues.NoPlaceFound.For(InvoiceFieldNames.Packages, "Colli"));
            return null;
        }

        var template = context.Input.Repacked ? context.Tenant.Rules.PackagesTextRepacked : context.Tenant.Rules.PackagesText;
        var text = template.Replace("{0}", context.Input.Packages.Value.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var below = anchor.Below();
        return AddIfRoom(context, InvoiceFieldNames.Packages, "Colli", CorrectionKind.Packages, [], [anchor.Write(below, text)])
            ? below
            : anchor;
    }

    private void Statement(Context context, Anchor? anchor)
    {
        var invoice = context.Target.Invoice;
        if (HeaderRules.Consignee(invoice, context.Tenant).Address?.Country is not { } country)
        {
            return;
        }

        var printed = context.Target.Sources.Where(source => source.Field == InvoiceFieldNames.PreferenceStatement).ToList();
        // The limit is in euros and counts the originating goods only: the value is converted like in the check; without a rate it is unknown.
        var value = TotalsRules.OriginValueInEuro(new Declaration([], context.Declaration), context.Input.Converter, context.Input.Global);
        var resolved = PreferenceRules.Resolve(context.Tenant, country.Value, value);
        if (!PreferenceSettings.RequiresStatement(resolved.Mode))
        {
            // A movement certificate replaces the statement (specification 8), whether it is fixed for the country or the value limit is
            // exceeded and EUR.1 is configured for it: a printed statement is removed. Without preference the invoice stays as printed.
            if (resolved.Mode == PreferenceMode.MovementCertificate && printed.Count > 0 && BoundaryClear(context))
            {
                Add(context, CorrectionKind.RemoveStatement, printed.Select(source => Removal(source)).ToList(), []);
            }

            return;
        }

        // The text of the invoice only replaces the default below the limit; above it the statement of the registered exporter applies.
        var defaultText = resolved.Statement;
        var wanted = string.IsNullOrWhiteSpace(invoice.PreferenceStatementOverride) || resolved.AboveThreshold ? defaultText : invoice.PreferenceStatementOverride;
        if (string.IsNullOrWhiteSpace(wanted))
        {
            context.Issues.Add(CorrectionIssues.StatementTextMissing.For(InvoiceFieldNames.PreferenceStatement, country.Value));
            return;
        }

        if (printed.Count == 0)
        {
            // One statement per declaration is enough: a document of several invoices prints it once, at the end, with the totals.
            if (context.Input.WriteDeclarationTotals && context.Declaration.All(extracted => extracted.PrintedPreferenceStatement is null))
            {
                AddStatement(context, anchor, wanted);
            }
        }
        else if (Normalize(string.Join(' ', printed.Select(source => source.Text))) != Normalize(wanted) && BoundaryClear(context))
        {
            ReplaceStatement(context, printed, wanted);
        }
    }

    /// <summary>
    /// A printed statement is only removed or replaced if its end is certain: otherwise the lines that follow it (a bank line, a note)
    /// could be taken for part of it. The finding says so and the printed text stays.
    /// </summary>
    private static bool BoundaryClear(Context context)
    {
        if (!context.Target.PrintedPreferenceStatementUnclear)
        {
            return true;
        }

        context.Issues.Add(CorrectionIssues.StatementBoundaryUnclear.For(InvoiceFieldNames.PreferenceStatement));
        return false;
    }

    private void ReplaceStatement(Context context, List<ValueSource> printed, string wanted)
    {
        var first = printed[0];
        var size = FontSizeAt(context, first);
        var left = printed.Min(source => source.Left);
        var width = printed.Max(source => source.Right) - left;
        var lineHeight = printed.Count > 1 ? (printed[^1].Top - first.Top) / (printed.Count - 1) : size * 1.2;

        var lines = StatementWrapper.Wrap(wanted, width, size, measurer, first.Page, first.Left, first.Top);
        var fitted = size;
        while (lines.Count > printed.Count && fitted > MinFontSize)
        {
            fitted -= FontStep;
            lines = StatementWrapper.Wrap(wanted, width, fitted, measurer, first.Page, first.Left, first.Top);
        }

        var step = lineHeight * fitted / size;
        var insertions = lines.Select((line, index) =>
            new TextInsertion(first.Page, left, first.Top + (index * step), line, fitted, first.Left, first.Top)).ToList();
        var removals = printed.Select(source => Removal(source)).ToList();
        if (AddIfRoom(context, InvoiceFieldNames.PreferenceStatement, "Präferenzerklärung", CorrectionKind.ReplaceStatement, removals, insertions)
            && lines.Count > printed.Count)
        {
            // Written below the old block, where there is room; the user is asked to look at the result.
            context.Issues.Add(CorrectionIssues.StatementTooLong.For(InvoiceFieldNames.PreferenceStatement, lines.Count, printed.Count));
        }
    }

    private void AddStatement(Context context, Anchor? anchor, string wanted)
    {
        if (anchor is null)
        {
            context.Issues.Add(CorrectionIssues.NoPlaceFound.For(InvoiceFieldNames.PreferenceStatement, "Präferenzerklärung"));
            return;
        }

        // Below the totals, from their left edge to the right-most text of the page.
        var width = context.Pages.Where(page => page.Number == anchor.Page)
            .SelectMany(page => page.Lines).SelectMany(line => line.Words).Max(word => word.Right) - anchor.Left;
        var lines = StatementWrapper.Wrap(wanted, width, anchor.FontSize, measurer, anchor.Page, anchor.StyleLeft, anchor.StyleBaseline);
        var insertions = new List<TextInsertion>();
        var current = anchor;
        foreach (var line in lines)
        {
            current = current.Below();
            insertions.Add(anchor.Write(current, line));
        }

        AddIfRoom(context, InvoiceFieldNames.PreferenceStatement, "Präferenzerklärung", CorrectionKind.AddStatement, [], insertions);
    }

    private static TextRemoval Removal(ValueSource source) =>
        new(source.Page, source.Left, source.Right, source.Top, source.Text);

    private static void Add(Context context, CorrectionKind kind, IReadOnlyList<TextRemoval> removals, IReadOnlyList<TextInsertion> insertions) =>
        context.Steps.Add(new CorrectionStep(kind, removals, insertions));

    /// <summary>
    /// Adds a step whose new text stands where nothing is printed. If a line would run into printed text, into text that an earlier step
    /// writes, or over the page edge, the step is not added and <c>COR005</c> is reported (the entry is then written by hand).
    /// </summary>
    private bool AddIfRoom(Context context, string field, string label, CorrectionKind kind, IReadOnlyList<TextRemoval> removals, IReadOnlyList<TextInsertion> insertions)
    {
        if (insertions.Any(insertion => Collides(context, insertion, removals)))
        {
            context.Issues.Add(CorrectionIssues.TextWouldCollide.For(field, label));
            return false;
        }

        Add(context, kind, removals, insertions);
        return true;
    }

    private bool Collides(Context context, TextInsertion insertion, IReadOnlyList<TextRemoval> removals)
    {
        var page = context.Pages.FirstOrDefault(candidate => candidate.Number == insertion.Page);
        var width = measurer.Width(insertion.Page, insertion.StyleLeft, insertion.StyleBaseline, insertion.Text, insertion.FontSize);
        var right = insertion.Left + width;
        var top = insertion.Baseline - (Ascent * insertion.FontSize);
        var bottom = insertion.Baseline + (Descent * insertion.FontSize);
        if (page is null || insertion.Left < PageMargin || right > page.Width - PageMargin || top < PageMargin || bottom > page.Height - PageMargin)
        {
            return true;
        }

        var gone = removals.Concat(context.Steps.SelectMany(step => step.Removals)).ToList();
        var words = page.Lines.SelectMany(line => line.Words)
            .Where(word => !gone.Any(removal => removal.Page == page.Number
                && Math.Abs(removal.Baseline - word.Top) <= Tolerance && word.Left >= removal.Left - Tolerance && word.Right <= removal.Right + Tolerance))
            .Select(word => (word.Left, word.Right, Top: word.Top - (Ascent * word.FontSize), Bottom: word.Top + (Descent * word.FontSize)));
        var written = context.Steps.SelectMany(step => step.Insertions).Where(other => other.Page == page.Number)
            .Select(other => (
                other.Left,
                Right: other.Left + measurer.Width(other.Page, other.StyleLeft, other.StyleBaseline, other.Text, other.FontSize),
                Top: other.Baseline - (Ascent * other.FontSize),
                Bottom: other.Baseline + (Descent * other.FontSize)));
        return words.Concat(written).Any(other =>
            insertion.Left < other.Right - Tolerance && right > other.Left + Tolerance && top < other.Bottom - Tolerance && bottom > other.Top + Tolerance);
    }

    private static (TextPage Page, TextLine Line)? FindLoadCarrierLine(Context context) =>
        context.Pages
            .SelectMany(page => page.Lines.Select(line => (Page: page, Line: line)))
            .Where(entry => entry.Line.Text.Contains(LoadCarrierLabel, StringComparison.OrdinalIgnoreCase))
            .Select(entry => ((TextPage, TextLine)?)entry)
            .FirstOrDefault();

    /// <summary>The lowest of the printed total lines (weights, load carriers, packages): new lines are written below it.</summary>
    private static Anchor? FindAnchor(Context context, (TextPage Page, TextLine Line)? label)
    {
        var lines = new[] { InvoiceFieldNames.TotalGrossMass, InvoiceFieldNames.TotalNetMass, InvoiceFieldNames.GrossMassIncludingLoadCarriers, InvoiceFieldNames.Packages }
            .Select(field => SourceOf(context, field))
            .OfType<ValueSource>()
            .Select(source => LineAt(context, source.Page, source.Top))
            .OfType<(TextPage Page, TextLine Line)>()
            .ToList();
        if (label is { } known)
        {
            lines.Add(known);
        }

        if (lines.Count == 0)
        {
            return null;
        }

        var lowest = lines.OrderByDescending(entry => (entry.Page.Number, entry.Line.Top)).First();
        var first = lowest.Line.Words[0];
        return new Anchor(lowest.Page.Number, first.Left, lowest.Line.Top, first.FontSize, first.Left, lowest.Line.Top);
    }

    private sealed record Context(
        ExtractedInvoice Target,
        IReadOnlyList<ExtractedInvoice> Declaration,
        IReadOnlyList<TextPage> Pages,
        Tenant Tenant,
        LayoutProfile Layout,
        CorrectionInput Input,
        List<CorrectionStep> Steps,
        List<ValidationIssue> Issues);

    /// <summary>A printed line below which new lines are written; the font of the line is copied.</summary>
    private sealed record Anchor(int Page, double Left, double Baseline, double FontSize, double StyleLeft, double StyleBaseline)
    {
        public Anchor Below() => this with { Baseline = Baseline + (FontSize * LineFactor) };

        public TextInsertion Write(Anchor at, string text) => new(at.Page, at.Left, at.Baseline, text, at.FontSize, StyleLeft, StyleBaseline);
    }
}
