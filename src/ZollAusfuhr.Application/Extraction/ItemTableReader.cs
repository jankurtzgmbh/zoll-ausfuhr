using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Reads the item table of one invoice: items, their weights, origin and preference mark, and freight rows.</summary>
internal sealed class ItemTableReader(LayoutProfile profile, ProfilePatterns patterns, ExtractionSettings settings, ExtractionLog log)
{
    private readonly ItemTableRules _rules = profile.ItemTable;
    private readonly List<LineItem> _items = [];
    private ItemDraft? _current;
    private (string Position, PageLine Line)? _setHeader;

    /// <summary>Gets the sum of the freight rows, or <see langword="null"/> if there is none.</summary>
    public Money? Freight { get; private set; }

    /// <summary>Gets the currency of the first row with a value.</summary>
    public string? Currency { get; private set; }

    public IReadOnlyList<LineItem> Read(IReadOnlyList<PageLine> section)
    {
        foreach (var line in TableLines(section))
        {
            Process(line);
        }

        Finish();
        EndSetHeader();
        return _items;
    }

    private IEnumerable<PageLine> TableLines(IReadOnlyList<PageLine> section)
    {
        if (patterns.Row is null)
        {
            yield break;
        }

        var inside = patterns.TableStart is null;
        foreach (var line in section)
        {
            if (patterns.TableStart?.IsMatch(line.Text) == true)
            {
                inside = true;
            }
            else if (inside && patterns.TableEnd?.IsMatch(line.Text) == true)
            {
                yield break;
            }
            else if (inside)
            {
                yield return line;
            }
        }
    }

    private void Process(PageLine line)
    {
        if (line.Left <= _rules.RowStartMaxLeft)
        {
            var row = patterns.Row!.Match(line.Text);
            if (row.Success)
            {
                Finish();
                CheckSetComponent(row.Groups["position"].Value);
                Start(line, row);
            }
            else if (patterns.SetHeader?.Match(line.Text) is { Success: true } header)
            {
                // A set that exists on paper only: its heading and the text below it are no item, the components that follow are.
                Finish();
                EndSetHeader();
                _setHeader = (header.Groups["position"].Value, line);
            }
            else
            {
                NotUnderstood(line);
            }

            return;
        }

        // Lines before the first item belong to the table heading; lines below a freight row are not needed.
        if (_current is null)
        {
            return;
        }

        if (line.Left >= _rules.OriginMinLeft)
        {
            AddOriginOrMark(_current, line);
        }
        else if (patterns.Weight?.Match(line.Text) is { Success: true } weight)
        {
            AddWeight(_current, line, weight);
        }
        else if (line.Left >= _current.Left + _rules.ContinuationMinIndent)
        {
            AddDescription(_current, line, line.Text);
        }
        else
        {
            NotUnderstood(line);
        }
    }

    // A heading is only skipped if a component follows; a row that was not understood must not vanish as a "heading".
    private void CheckSetComponent(string position)
    {
        if (_setHeader is { } header && !position.StartsWith(header.Position + "-", StringComparison.Ordinal))
        {
            NotUnderstood(header.Line);
        }

        _setHeader = null;
    }

    private void EndSetHeader()
    {
        if (_setHeader is { } header)
        {
            NotUnderstood(header.Line);
            _setHeader = null;
        }
    }

    private void NotUnderstood(PageLine line) => log.Issue(
        ExtractionIssues.TableLineNotUnderstood, InvoiceFieldNames.Items, line.Page, ExtractionLog.Shorten(line.Text));

    private void Start(PageLine line, Match row)
    {
        var itemNumber = row.Groups["itemNumber"].Value;
        var description = row.Groups["description"].Value;
        if (patterns.Freight?.IsMatch(itemNumber) == true || patterns.Freight?.IsMatch(description) == true)
        {
            AddFreight(line, row);
            return;
        }

        var draft = new ItemDraft(_items.Count, line.Left, new LineItem
        {
            Position = row.Groups["position"].Value,
            ItemNumber = itemNumber,
            Description = description,
        });
        log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.Position), line, row.Groups["position"]));
        log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.ItemNumber), line, row.Groups["itemNumber"]));
        log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.Description), line, row.Groups["description"]));
        draft.Item = draft.Item with
        {
            Quantity = ReadQuantity(draft, line, row),
            Value = ReadValue(draft.Field(InvoiceFieldNames.Value), line, row),
            HsCode = ReadHsCode(draft, line, row),
        };
        _current = draft;
    }

    private void AddFreight(PageLine line, Match row)
    {
        if (ReadValue(InvoiceFieldNames.Freight, line, row) is not { } value)
        {
            return;
        }

        if (Freight is not null && !string.Equals(Freight.Currency, value.Currency, StringComparison.Ordinal))
        {
            log.Unreadable(InvoiceFieldNames.Freight, row.Groups["total"].Value + " " + value.Currency);
            return;
        }

        Freight = Freight is null ? value : Freight.Add(value);
    }

    private Money? ReadValue(string field, PageLine line, Match row)
    {
        var total = row.Groups["total"];
        // A currency is read from the row or named by the profile for rows without one; it is never assumed (a foreign currency
        // read as euros would bypass the conversion).
        var currency = row.Groups["currency"].Value is { Length: > 0 } printed
            ? printed.Replace("€", "EUR", StringComparison.Ordinal)
            : profile.DefaultCurrency;
        var money = currency is not null && NumberText.Parse(total.Value, profile.AmountSeparator) is { } amount
            ? Optional(Money.TryCreate(amount, currency))
            : null;
        Report(money, field, line, total);
        Currency ??= money?.Currency;
        return money;
    }

    private Quantity? ReadQuantity(ItemDraft draft, PageLine line, Match row)
    {
        var group = row.Groups["quantity"];
        var quantity = NumberText.Parse(group.Value, profile.AmountSeparator) is { } amount
            ? Optional(Quantity.TryCreate(amount, row.Groups["unit"].Value))
            : null;
        Report(quantity, draft.Field(InvoiceFieldNames.Quantity), line, group);
        return quantity;
    }

    private HsCode? ReadHsCode(ItemDraft draft, PageLine line, Match row)
    {
        var group = row.Groups["hsCode"];
        if (!group.Success || group.Length == 0)
        {
            return null;
        }

        var code = Optional(HsCode.TryCreate(group.Value));
        Report(code, draft.Field(InvoiceFieldNames.HsCode), line, group);
        return code;
    }

    private void AddWeight(ItemDraft draft, PageLine line, Match weight)
    {
        var net = ReadMass(draft.Field(InvoiceFieldNames.NetMass), weight.Groups["net"]);
        var gross = ReadMass(draft.Field(InvoiceFieldNames.GrossMass), weight.Groups["gross"]);
        draft.Weights.Add((
            net,
            gross,
            LineSource.Of(draft.Field(InvoiceFieldNames.NetMass), line, weight.Groups["net"]),
            LineSource.Of(draft.Field(InvoiceFieldNames.GrossMass), line, weight.Groups["gross"])));

        if (weight.Groups["description"] is { Success: true, Length: > 0 } text)
        {
            draft.Description.Add(text.Value);
            log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.Description), line, text));
        }
    }

    private Mass? ReadMass(string field, Group group)
    {
        var mass = NumberText.Parse(group.Value, profile.ItemWeightSeparator) is { } kilograms
            ? Optional(Mass.TryCreate(kilograms))
            : null;
        if (mass is null)
        {
            log.Unreadable(field, group.Value);
        }

        return mass;
    }

    private void AddDescription(ItemDraft draft, PageLine line, string text)
    {
        draft.Description.Add(text);
        log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.Description), line));
    }

    private void AddOriginOrMark(ItemDraft draft, PageLine line)
    {
        var mark = MarkOf(line.Text);
        if (mark == PreferenceMark.Unspecified)
        {
            draft.OriginLines.Add(line);
            return;
        }

        draft.Item = draft.Item with { PreferenceMark = mark };
        log.Add(LineSource.Of(draft.Field(InvoiceFieldNames.PreferenceMark), line));
    }

    private PreferenceMark MarkOf(string text)
    {
        if (_rules.PreferentialMark.Length > 0 && string.Equals(text, _rules.PreferentialMark, StringComparison.Ordinal))
        {
            return PreferenceMark.Preferential;
        }

        return _rules.NonPreferentialMark.Length > 0 && string.Equals(text, _rules.NonPreferentialMark, StringComparison.Ordinal)
            ? PreferenceMark.NonPreferential
            : PreferenceMark.Unspecified;
    }

    private void Finish()
    {
        if (_current is not { } draft)
        {
            return;
        }

        var item = draft.Item with { Description = string.Join(' ', draft.Description.Where(part => part.Length > 0)) };

        // The first weight line is the weight per unit; only the second one is the weight of the whole line.
        if (draft.Weights.Count >= 2)
        {
            var (net, gross, netSource, grossSource) = draft.Weights[1];
            item = item with { NetMass = net, GrossMass = gross };
            log.Add(netSource);
            log.Add(grossSource);
        }

        _items.Add(WithOrigin(draft, item));
        _current = null;
    }

    private LineItem WithOrigin(ItemDraft draft, LineItem item)
    {
        if (draft.OriginLines.Count == 0)
        {
            return item;
        }

        var field = draft.Field(InvoiceFieldNames.Origin);
        var text = string.Join(' ', draft.OriginLines.Select(line => line.Text));
        var (country, state, complete) = OriginText.Read(text, settings.Global);
        if (!complete)
        {
            log.Issue(ExtractionIssues.OriginUnknown, field, ExtractionLog.Shorten(text));
        }

        foreach (var line in draft.OriginLines)
        {
            log.Add(LineSource.Of(field, line));
        }

        return item with { Origin = country, FederalStateOfOrigin = state };
    }

    private void Report(object? value, string field, PageLine line, Group group)
    {
        if (value is null)
        {
            log.Unreadable(field, group.Value);
        }
        else
        {
            log.Add(LineSource.Of(field, line, group));
        }
    }

    private static T? Optional<T>(Result<T> result)
        where T : class => result.IsSuccess ? result.Value : null;
}
