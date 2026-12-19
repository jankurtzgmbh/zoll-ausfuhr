using System.Globalization;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Checks a layout profile before it is used or saved.</summary>
public static class LayoutProfileValidator
{
    private static readonly string[] Value = ["value"];
    private static readonly string[] RowGroups = ["position", "itemNumber", "description", "unitPrice", "quantity", "total"];
    private static readonly string[] WeightGroups = ["net", "gross"];
    private static readonly string[] SetHeaderGroups = ["position"];
    private static readonly string[] CountryGroups = ["country"];
    private static readonly DateOnly ProbeDate = new(2027, 1, 31);

    /// <summary>Validates a profile.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The issues found; empty if the profile can be used.</returns>
    public static IReadOnlyList<ValidationIssue> Validate(LayoutProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var issues = new List<ValidationIssue>();
        ValidateTexts(profile, issues);
        PatternCheck.Validate(profile.InvoiceStartPattern, "invoiceStartPattern", true, [], issues);
        ValidateHeaderFields(profile.HeaderFields, issues);
        ValidateDateFormat(profile.DateFormat, issues);
        if (profile.DefaultCurrency is { } currency && !(currency.Length == 3 && currency.All(char.IsAsciiLetterUpper)))
        {
            issues.Add(LayoutIssues.DefaultCurrencyInvalid.For("defaultCurrency", currency));
        }

        ValidateAddresses(profile.Addresses, issues);
        ValidateItemTable(profile.ItemTable, issues);
        PatternCheck.Validate(profile.Statement.StartPattern, "statement.startPattern", false, [], issues);
        PatternCheck.Validate(profile.Statement.EndPattern, "statement.endPattern", false, [], issues);
        AddIfNotPositive(profile.Statement.MaxLines, "statement.maxLines", issues);
        for (var i = 0; i < profile.IgnorePatterns.Count; i++)
        {
            PatternCheck.Validate(profile.IgnorePatterns[i], $"ignorePatterns[{i}]", true, [], issues);
        }

        return issues;
    }

    private static void ValidateTexts(LayoutProfile profile, List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(profile.DisplayName))
        {
            issues.Add(LayoutIssues.DisplayNameMissing.For("displayName"));
        }

        AddIfControlCharacters(profile.DisplayName, "displayName", issues);
        if (!profile.Fingerprint.Any(text => !string.IsNullOrWhiteSpace(text)))
        {
            issues.Add(LayoutIssues.FingerprintMissing.For("fingerprint"));
        }

        for (var i = 0; i < profile.Fingerprint.Count; i++)
        {
            AddIfControlCharacters(profile.Fingerprint[i], $"fingerprint[{i}]", issues);
        }
    }

    private static void ValidateHeaderFields(IReadOnlyList<HeaderFieldRule> rules, List<ValidationIssue> issues)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            PatternCheck.Validate(rules[i].Pattern, $"headerFields[{i}].pattern", true, Value, issues);
            if (rules.Take(i).Any(earlier => earlier.Field == rules[i].Field))
            {
                issues.Add(LayoutIssues.HeaderFieldDuplicate.For($"headerFields[{i}].field", rules[i].Field.ToString()));
            }
        }

        if (!rules.Any(rule => rule.Field == HeaderField.InvoiceNumber))
        {
            issues.Add(LayoutIssues.InvoiceNumberRuleMissing.For("headerFields"));
        }
    }

    private static void ValidateDateFormat(string format, List<ValidationIssue> issues)
    {
        var valid = !string.IsNullOrWhiteSpace(format) && !format.Any(char.IsControl);
        if (valid)
        {
            try
            {
                var text = ProbeDate.ToString(format, CultureInfo.InvariantCulture);
                valid = DateOnly.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                    && parsed == ProbeDate;
            }
            catch (FormatException)
            {
                valid = false;
            }
        }

        if (!valid)
        {
            issues.Add(LayoutIssues.DateFormatInvalid.For("dateFormat"));
        }
    }

    private static void ValidateAddresses(AddressRules rules, List<ValidationIssue> issues)
    {
        PatternCheck.Validate(rules.HeadingPattern, "addresses.headingPattern", true, [], issues);
        PatternCheck.Validate(rules.CountryLinePattern, "addresses.countryLinePattern", true, CountryGroups, issues);
        AddIfControlCharacters(rules.DeliveryColumnText, "addresses.deliveryColumnText", issues);
        AddIfNotPositive(rules.MaxLines, "addresses.maxLines", issues);
    }

    private static void ValidateItemTable(ItemTableRules rules, List<ValidationIssue> issues)
    {
        PatternCheck.Validate(rules.StartPattern, "itemTable.startPattern", true, [], issues);
        PatternCheck.Validate(rules.EndPattern, "itemTable.endPattern", true, [], issues);
        PatternCheck.Validate(rules.RowPattern, "itemTable.rowPattern", true, RowGroups, issues);
        PatternCheck.Validate(rules.WeightPattern, "itemTable.weightPattern", false, WeightGroups, issues);
        PatternCheck.Validate(rules.SetHeaderPattern, "itemTable.setHeaderPattern", false, SetHeaderGroups, issues);
        AddIfNotPositive(rules.RowStartMaxLeft, "itemTable.rowStartMaxLeft", issues);
        AddIfNotPositive(rules.OriginMinLeft, "itemTable.originMinLeft", issues);
        AddIfNotPositive(rules.ContinuationMinIndent, "itemTable.continuationMinIndent", issues);
        AddIfControlCharacters(rules.PreferentialMark, "itemTable.preferentialMark", issues);
        AddIfControlCharacters(rules.NonPreferentialMark, "itemTable.nonPreferentialMark", issues);

        var hasBoth = !string.IsNullOrWhiteSpace(rules.PreferentialMark) && !string.IsNullOrWhiteSpace(rules.NonPreferentialMark);
        var hasNone = string.IsNullOrWhiteSpace(rules.PreferentialMark) && string.IsNullOrWhiteSpace(rules.NonPreferentialMark);
        var same = string.Equals(rules.PreferentialMark, rules.NonPreferentialMark, StringComparison.Ordinal);
        if (!hasNone && (!hasBoth || same))
        {
            issues.Add(LayoutIssues.PreferenceMarksInvalid.For("itemTable.preferentialMark"));
        }
    }

    private static void AddIfNotPositive(double value, string field, List<ValidationIssue> issues)
    {
        if (!(value > 0) || double.IsInfinity(value))
        {
            issues.Add(LayoutIssues.LimitNotPositive.For(field));
        }
    }

    private static void AddIfControlCharacters(string text, string field, List<ValidationIssue> issues)
    {
        if (text.Any(char.IsControl))
        {
            issues.Add(LayoutIssues.TextContainsControlCharacters.For(field));
        }
    }
}
