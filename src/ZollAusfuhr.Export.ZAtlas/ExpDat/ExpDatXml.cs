using System.Globalization;
using System.Text;
using System.Xml;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>Small helpers on top of <see cref="XmlWriter"/>: invariant formatting and elements that disappear when empty.</summary>
internal static class ExpDatXml
{
    public static void Text(this XmlWriter writer, string name, string? value)
    {
        var text = Clean(value);
        if (text.Length > 0)
        {
            writer.WriteElementString(name, text);
        }
    }

    public static void Text(this XmlWriter writer, string name, int value) =>
        writer.WriteElementString(name, value.ToString(CultureInfo.InvariantCulture));

    public static void Amount(this XmlWriter writer, string name, decimal value, int decimals) =>
        writer.WriteElementString(name, value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));

    public static void Moment(this XmlWriter writer, string name, DateTime value) =>
        writer.WriteElementString(name, value.ToString(ExpDatConstants.PresentationTimeFormat, CultureInfo.InvariantCulture));

    public static void Reference(this XmlWriter writer, string name, string prefix, int number) =>
        writer.WriteElementString(name, prefix + number.ToString("000", CultureInfo.InvariantCulture));

    /// <summary>Trims the text and drops characters that XML 1.0 cannot carry (control characters from PDF text), so the writer never throws on data.</summary>
    internal static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Where(XmlConvert.IsXmlChar))
        {
            builder.Append(character);
        }

        return builder.ToString().Trim();
    }
}
