using System.Text;

namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Normalises country names printed on invoices for lookup (specification 6, "Origin").</summary>
public static class CountryNames
{
    /// <summary>
    /// Normalises a country name: trims, folds German umlauts (ä→ae, ö→oe, ü→ue, ß→ss),
    /// collapses inner white space and converts to upper case (invariant).
    /// </summary>
    /// <param name="name">The name as printed.</param>
    /// <returns>The normalised key.</returns>
    public static string Normalize(string? name)
    {
        var builder = new StringBuilder();
        var pendingSpace = false;
        foreach (var c in (name ?? string.Empty).Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(Fold(c));
        }

        return builder.ToString().ToUpperInvariant();
    }

    private static string Fold(char c) => c switch
    {
        'ä' or 'Ä' => "ae",
        'ö' or 'Ö' => "oe",
        'ü' or 'Ü' => "ue",
        'ß' or 'ẞ' => "ss",
        _ => c.ToString(),
    };
}
