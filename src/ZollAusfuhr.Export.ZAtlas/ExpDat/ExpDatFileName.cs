using System.Globalization;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>Builds the file name of an export file: <c>E_EXP_DAT_&lt;reference&gt;_&lt;yyyyMMddHHmmss&gt;.xml</c>.</summary>
public static class ExpDatFileName
{
    /// <summary>Creates the file name; characters outside letters, digits, <c>-</c> and <c>_</c> in the reference become <c>_</c>.</summary>
    /// <param name="reference">The reference of the declaration.</param>
    /// <param name="createdAt">The time of the export.</param>
    /// <returns>The file name without a folder.</returns>
    public static string For(string reference, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var safe = new string([.. reference.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);
        return $"E_EXP_DAT_{safe}_{createdAt.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}.xml";
    }
}
