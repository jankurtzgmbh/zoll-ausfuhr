using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.PdfFonts;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Finds the font behind a resource name of a page. PdfPig loads fonts only internally; its letters carry them,
/// so a resource is matched to the loaded font with the same base font name. Ambiguous names stay unknown.
/// </summary>
internal static class PageFonts
{
    public static Func<string, IFont?> Lookup(Structure structure, Page page, DictionaryToken? resources)
    {
        var loaded = page.Letters
            .Select(letter => letter.GetFont())
            .OfType<IFont>()
            .Distinct(ReferenceEqualityComparer.Instance)
            .Cast<IFont>()
            .Where(font => font.Name is not null)
            .GroupBy(font => font.Name!.Data, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);

        var byResource = new Dictionary<string, IFont>(StringComparer.Ordinal);
        var fonts = resources is not null && resources.TryGet(NameToken.Font, out var token)
            ? PageObjects.Resolve<DictionaryToken>(structure, token)
            : null;
        foreach (var (resourceName, value) in fonts?.Data ?? new Dictionary<string, IToken>())
        {
            var font = PageObjects.Resolve<DictionaryToken>(structure, value);
            if (font is not null && font.TryGet(NameToken.BaseFont, out var baseFont) && baseFont is NameToken name
                && loaded.TryGetValue(name.Data, out var match))
            {
                byResource[resourceName] = match;
            }
        }

        return resourceName => byResource.GetValueOrDefault(resourceName);
    }
}
