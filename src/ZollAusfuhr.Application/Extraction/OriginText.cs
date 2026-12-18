using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>
/// Reads a printed origin in the notations <c>DE/06</c>, <c>DE</c>, <c>Deutschland (Hessen)</c> and <c>Deutschland</c>.
/// </summary>
internal static partial class OriginText
{
    /// <summary>Reads the origin.</summary>
    /// <returns>Country and federal state as far as known; <c>Complete</c> is false if a printed part is unknown.</returns>
    public static (CountryCode? Country, FederalStateCode? State, bool Complete) Read(string text, GlobalSettings global)
    {
        var code = CodeNotation().Match(text);
        if (code.Success)
        {
            var state = code.Groups["state"].Success ? Optional(FederalStateCode.TryCreate(code.Groups["state"].Value)) : null;
            return (Optional(CountryCode.TryCreate(code.Groups["country"].Value)), state, state is not null || !code.Groups["state"].Success);
        }

        var name = NameNotation().Match(text);
        if (name.Success)
        {
            var country = Country(name.Groups["country"].Value, global);
            var state = State(name.Groups["region"].Value, global);
            return (country, state, country is not null && state is not null);
        }

        var plain = Country(text, global);
        return (plain, null, plain is not null);
    }

    private static CountryCode? Country(string name, GlobalSettings global) =>
        Optional(CountryCode.TryCreate(global.ResolveCountryName(name)));

    private static FederalStateCode? State(string name, GlobalSettings global)
    {
        var wanted = CountryNames.Normalize(name);
        var code = global.FederalStates
            .Where(state => string.Equals(CountryNames.Normalize(state.Value), wanted, StringComparison.Ordinal))
            .Select(state => state.Key)
            .FirstOrDefault();
        return Optional(FederalStateCode.TryCreate(code));
    }

    private static T? Optional<T>(Domain.Common.Result<T> result)
        where T : class => result.IsSuccess ? result.Value : null;

    [GeneratedRegex(@"^(?<country>[A-Za-z]{2})(?:\s*/\s*(?<state>\d{2}))?$", RegexOptions.CultureInvariant, 250)]
    private static partial Regex CodeNotation();

    [GeneratedRegex(@"^(?<country>[^()]+?)\s*\((?<region>[^()]+)\)$", RegexOptions.CultureInvariant, 250)]
    private static partial Regex NameNotation();
}
