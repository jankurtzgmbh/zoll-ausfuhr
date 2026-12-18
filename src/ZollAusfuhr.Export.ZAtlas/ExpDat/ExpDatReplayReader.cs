using System.Globalization;
using System.Xml.Linq;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>Reads from a file of the previous solution (1.0.3) what was entered for the export, so that it can be replayed.</summary>
public static class ExpDatReplayReader
{
    /// <summary>Reads the inputs of an export from an <c>E_EXP_DAT</c> file.</summary>
    /// <param name="xml">The text of the file.</param>
    /// <returns>The inputs, or an error if the file is not readable or an element is missing.</returns>
    public static Result<ReplayRequest> Read(string xml)
    {
        var parsed = ExpDatComparer.Parse(xml, "expected");
        if (!parsed.IsSuccess)
        {
            return parsed.Error!;
        }

        var root = parsed.Value;
        var reference = Value(root, "vo01RefnrVorsystem");
        var from = Value(root, "ja10GestAnfang");
        var street = Value(root, "ja10LocGoodsAddStreet");
        var postalCode = Value(root, "ja10LocGoodsAddPcode");
        var city = Value(root, "ja10LocGoodsAddCity");
        if (string.IsNullOrEmpty(reference))
        {
            return Missing("vo01RefnrVorsystem");
        }

        if (from is null || from.Length < 8
            || !DateOnly.TryParseExact(from[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return Missing("ja10GestAnfang");
        }

        foreach (var (name, value) in new[] { ("ja10LocGoodsAddStreet", street), ("ja10LocGoodsAddPcode", postalCode), ("ja10LocGoodsAddCity", city) })
        {
            if (string.IsNullOrEmpty(value))
            {
                return Missing(name);
            }
        }

        long packages = 0;
        foreach (var element in root.Descendants("ja14Anzahl"))
        {
            if (!int.TryParse(element.Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                return Missing("ja14Anzahl");
            }

            packages += count;
        }

        return packages is > 0 and <= int.MaxValue ? new ReplayRequest(reference, date, (int)packages, street!, postalCode!, city!) : Missing("ja14Anzahl");
    }

    private static string? Value(XDocument document, string name)
    {
        var text = document.Descendants(name).FirstOrDefault()?.Value.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static OperationError Missing(string element) => OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayElementMissing, element);
}
