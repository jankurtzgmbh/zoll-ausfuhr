using System.Globalization;
using System.Text.Json;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Validation;

namespace ZollAusfuhr.Cli.Commands;

/// <summary>
/// Reads the optional companion file of a reference case for <c>declaration replay</c>: a small JSON file beside the old
/// <c>E_EXP_DAT_*.xml</c>, named like it with the ending <c>.replay.json</c>, that documents the manual inputs of the earlier
/// export which the old file does not show. See <c>docs/replay-companion.md</c>. Unknown properties are an error, so that a
/// typo cannot silently drop an input.
/// </summary>
internal static class ReplayCompanionFile
{
    /// <summary>The ending of the companion file.</summary>
    public const string Ending = ".replay.json";

    private const int MaxBytes = 64 * 1024;

    /// <summary>Gets the path of the companion file that belongs to an old file.</summary>
    /// <param name="xmlFile">The path of the old file.</param>
    /// <returns>The path of the companion file (it may not exist).</returns>
    public static string PathFor(string xmlFile) => System.IO.Path.ChangeExtension(xmlFile, Ending);

    /// <summary>Reads the text of a companion file.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The inputs, or the reason why the file is not usable.</returns>
    public static (ReplayManualInputs? Inputs, string? Problem) Parse(string json)
    {
        if (json.Length > MaxBytes)
        {
            return (null, "zu groß");
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, "erwartet wird ein JSON-Objekt");
            }

            var inputs = new ReplayManualInputs();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var (updated, problem) = Apply(inputs, property);
                if (problem is not null)
                {
                    return (null, problem);
                }

                inputs = updated!;
            }

            return (inputs, null);
        }
        catch (JsonException exception) when (exception.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return (null, "eine Angabe steht doppelt in der Datei");
        }
        catch (JsonException)
        {
            return (null, "kein gültiges JSON");
        }
    }

    private static (ReplayManualInputs? Inputs, string? Problem) Apply(ReplayManualInputs inputs, JsonProperty property)
    {
        var value = property.Value;
        switch (property.Name)
        {
            case "note":
                return value.ValueKind == JsonValueKind.String ? (inputs, null) : (null, "„note“ muss Text sein");
            case "freight":
                return TryDecimal(value, out var freight) && freight >= 0m ? (inputs with { Freight = freight }, null) : (null, "„freight“ muss eine Zahl ab 0 sein");
            case "loadCarriers":
                return TryInt(value, out var carriers) && carriers >= 0 ? (inputs with { LoadCarriers = carriers }, null) : (null, "„loadCarriers“ muss eine ganze Zahl ab 0 sein");
            case "packages":
                return TryInt(value, out var packages) && packages > 0 ? (inputs with { Packages = packages }, null) : (null, "„packages“ muss eine ganze Zahl über 0 sein");
            case "repacked":
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? (inputs with { Repacked = value.GetBoolean() }, null) : (null, "„repacked“ muss true oder false sein");
            case "rateDay":
                return value.ValueKind == JsonValueKind.String
                    && DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    ? (inputs with { RateDay = day }, null)
                    : (null, "„rateDay“ muss ein Datum JJJJ-MM-TT sein");
            case "netMasses":
                var masses = ReadNetMasses(value);
                return masses is null ? (null, "„netMasses“ muss eine Liste von { \"invoice\": \"…\" (optional), \"position\": \"…\", \"kilograms\": Zahl über 0 } sein") : (inputs with { ItemNetMasses = masses }, null);
            default:
                return (null, $"unbekannte Angabe „{property.Name}“");
        }
    }

    private static List<ItemNetMassEntry>? ReadNetMasses(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var list = new List<ItemNetMassEntry>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string? invoice = null;
            string? position = null;
            decimal? kilograms = null;
            foreach (var field in element.EnumerateObject())
            {
                switch (field.Name)
                {
                    case "invoice" when field.Value.ValueKind == JsonValueKind.String:
                        invoice = field.Value.GetString()?.Trim();
                        break;
                    case "position" when field.Value.ValueKind == JsonValueKind.String:
                        position = field.Value.GetString()?.Trim();
                        break;
                    case "kilograms" when TryDecimal(field.Value, out var kg):
                        kilograms = kg;
                        break;
                    default:
                        return null;
                }
            }

            if (string.IsNullOrEmpty(position) || kilograms is not > 0m || invoice?.Length == 0)
            {
                return null;
            }

            list.Add(new ItemNetMassEntry(invoice, position, kilograms.Value));
        }

        return list;
    }

    private static bool TryInt(JsonElement value, out int number)
    {
        number = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number);
    }

    private static bool TryDecimal(JsonElement value, out decimal number)
    {
        number = 0m;
        return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out number);
    }
}
