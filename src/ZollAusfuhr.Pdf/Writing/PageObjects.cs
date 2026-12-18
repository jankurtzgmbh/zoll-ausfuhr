using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Finds the page objects of a document as they are stored, with their object numbers.</summary>
internal static class PageObjects
{
    private const int MaxDepth = 32;

    /// <summary>Returns the references of all pages in page order.</summary>
    public static IReadOnlyList<IndirectReference> References(Structure structure)
    {
        var catalog = Resolve<DictionaryToken>(structure, new IndirectReferenceToken(structure.Trailer.Root))
            ?? throw new FormatException("The document has no catalog.");
        if (!catalog.TryGet(NameToken.Pages, out var root) || root is not IndirectReferenceToken rootReference)
        {
            throw new FormatException("The document has no page tree.");
        }

        var pages = new List<IndirectReference>();
        Collect(structure, rootReference.Data, pages, [], 0);
        return pages;
    }

    /// <summary>Returns the stored dictionary of an object.</summary>
    public static DictionaryToken Dictionary(Structure structure, IndirectReference reference) =>
        structure.GetObject(reference).Data as DictionaryToken ?? throw new FormatException($"Object {reference.ObjectNumber} is not a dictionary.");

    /// <summary>Returns the resources of a page, inherited from its parents if it has none.</summary>
    public static DictionaryToken? Resources(Structure structure, DictionaryToken page)
    {
        var current = page;
        for (var depth = 0; depth < MaxDepth && current is not null; depth++)
        {
            if (current.TryGet(NameToken.Resources, out var token) && Resolve<DictionaryToken>(structure, token) is { } resources)
            {
                return resources;
            }

            current = current.TryGet(NameToken.Parent, out var parent) ? Resolve<DictionaryToken>(structure, parent) : null;
        }

        return null;
    }

    /// <summary>Follows indirect references until a token of the wanted type is found.</summary>
    public static T? Resolve<T>(Structure structure, IToken? token)
        where T : class, IToken
    {
        for (var depth = 0; depth < MaxDepth && token is IndirectReferenceToken reference; depth++)
        {
            token = structure.GetObject(reference.Data).Data;
        }

        return token as T;
    }

    private static void Collect(Structure structure, IndirectReference node, List<IndirectReference> pages, HashSet<long> seen, int depth)
    {
        if (depth > MaxDepth || !seen.Add(node.ObjectNumber))
        {
            throw new FormatException("The page tree is too deep or contains a loop.");
        }

        var dictionary = Dictionary(structure, node);
        if (!dictionary.TryGet(NameToken.Kids, out var kids))
        {
            pages.Add(node);
            return;
        }

        foreach (var kid in Resolve<ArrayToken>(structure, kids)?.Data ?? [])
        {
            if (kid is IndirectReferenceToken reference)
            {
                Collect(structure, reference.Data, pages, seen, depth + 1);
            }
        }
    }
}
