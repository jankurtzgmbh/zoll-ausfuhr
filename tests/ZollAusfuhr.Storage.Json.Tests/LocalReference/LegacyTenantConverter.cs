using System.Text.Json.Nodes;

namespace ZollAusfuhr.Storage.Json.Tests.LocalReference;

/// <summary>
/// Test-only conversion of the previous solution's tenant file (German property names, one file with a
/// "mandanten" array) into the schema-1 tenant format. The product import tool follows in the rollout phase;
/// this converter only proves that the new model can express existing tenants.
/// </summary>
internal static class LegacyTenantConverter
{
    /// <summary>The legacy format has no holiday region; the test assumes one for every goods location.</summary>
    public const string AssumedHolidayRegion = "DE-BW";

    public static IEnumerable<JsonObject> Convert(JsonObject legacyFile) =>
        (legacyFile["mandanten"] as JsonArray ?? []).OfType<JsonObject>().Select(t => (JsonObject)WithoutNulls(ConvertTenant(t)));

    /// <summary>The schema omits optional properties instead of writing null; missing legacy values are dropped.</summary>
    private static JsonNode WithoutNulls(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var name in obj.Where(p => p.Value is null).Select(p => p.Key).ToList())
                {
                    obj.Remove(name);
                }

                foreach (var (_, value) in obj)
                {
                    WithoutNulls(value!);
                }

                break;
            case JsonArray array:
                for (var index = array.Count - 1; index >= 0; index--)
                {
                    if (array[index] is { } item)
                    {
                        WithoutNulls(item);
                    }
                    else
                    {
                        array.RemoveAt(index);
                    }
                }

                break;
        }

        return node;
    }

    private static JsonObject ConvertTenant(JsonObject legacy)
    {
        var zatlas = Object(legacy, "zatlas");
        var contact = Object(legacy, "ansprechpartner");
        var storage = Object(legacy, "ablage");
        return new JsonObject
        {
            ["schemaVersion"] = 1,
            ["revision"] = 0,
            ["id"] = Text(legacy, "kuerzel"),
            ["displayName"] = Text(legacy, "anzeigename"),
            ["legalName"] = Text(legacy, "anzeigename"),
            ["markerTexts"] = Clone(Object(legacy, "plausibilitaet")["pdfEnthaelt"]),
            ["customsSoftware"] = new JsonObject
            {
                ["companyNumber"] = Text(zatlas, "firmenNr"),
                ["partnerNumber"] = Text(zatlas, "partnerNr"),
                ["customerNumber"] = Text(zatlas, "kundenNr"),
                ["eori"] = Text(zatlas, "eori"),
                ["branch"] = Text(zatlas, "niederlassung"),
            },
            ["contact"] = new JsonObject
            {
                ["name"] = Text(contact, "name"),
                ["phone"] = Text(contact, "telefon"),
                ["email"] = Text(contact, "email"),
            },
            ["storage"] = new JsonObject
            {
                ["declarations"] = Folder(Text(storage, "xml")),
                ["invoices"] = Folder(Text(storage, "hr")),
                ["invoiceFileName"] = Text(storage, "pdfName")?.Replace("{0}", "{InvoiceNo}", StringComparison.Ordinal),
            },
            ["goodsLocations"] = new JsonArray([.. Array(legacy, "warenorte").Select(GoodsLocation)]),
            ["destinationCountries"] = new JsonArray([.. Array(legacy, "laender").Select(Destination)]),
            ["preference"] = Preference(Object(legacy, "praeferenz")),
            ["layouts"] = new JsonArray(Text(legacy, "layoutprofil")),
            ["rules"] = Rules(Object(legacy, "sonstiges")),
        };
    }

    private static JsonObject GoodsLocation(JsonObject legacy) => new()
    {
        ["name"] = Text(legacy, "name"),
        ["addition"] = Text(legacy, "zusatz"),
        ["street"] = Text(legacy, "strasse"),
        ["postalCode"] = Text(legacy, "plz"),
        ["city"] = Text(legacy, "ort"),
        ["exportCustomsOffice"] = Text(legacy, "zollstelle"),
        ["isDefault"] = legacy["standard"]?.GetValue<bool>() ?? false,
        ["holidayRegion"] = AssumedHolidayRegion,
    };

    private static JsonObject Destination(JsonObject legacy)
    {
        var (mode, language) = PreferenceKey(Text(legacy, "praeferenz"));
        return new JsonObject
        {
            ["country"] = Text(legacy, "land"),
            ["exitCustomsOffice"] = Text(legacy, "ausgangszollstelle"),
            ["transit"] = Clone(legacy["transit"]),
            ["transportMode"] = Text(legacy, "verkehrszweig"),
            ["preference"] = new JsonObject { ["mode"] = mode, ["language"] = language },
            ["remark"] = Text(legacy, "bemerkung"),
        };
    }

    private static JsonObject Preference(JsonObject legacy)
    {
        var (mode, language) = PreferenceKey(Text(legacy, "standard"));
        var statements = new JsonObject();
        foreach (var (key, text) in Object(legacy, "texte"))
        {
            var (textMode, textLanguage) = PreferenceKey(key);
            statements[$"{textMode}.{textLanguage}"] = text?.DeepClone();
        }

        var result = new JsonObject
        {
            ["defaultMode"] = mode,
            ["defaultLanguage"] = language,
            ["valueThresholdEur"] = Clone(legacy["wertgrenzeOhneBewilligungEur"]),
            ["statements"] = statements,
        };
        if (Text(legacy, "ueberWertgrenze") is { } above)
        {
            result["aboveThresholdMode"] = Mode(above);
        }

        return result;
    }

    private static JsonObject Rules(JsonObject legacy) => new()
    {
        ["freightItemPattern"] = Text(legacy, "frachtArtikelMuster"),
        ["loadCarrierWeightKg"] = Clone(legacy["palettenGewichtKg"]),
        ["packagesText"] = Text(legacy, "colliText"),
        ["packagesTextRepacked"] = Text(legacy, "colliTextUmverpackt"),
        ["specialUnitHsPrefixes"] = Clone(legacy["besMeKn8Praefixe"]),
        ["defaultFederalStateOfOrigin"] = Text(legacy, "ursprungsBundeslandStandard"),
        ["incotermFallback"] = Text(legacy, "incotermFallback"),
        ["defaultConsignee"] = Text(legacy, "empfaengerStandard") == "Lieferadresse" ? "DeliveryAddress" : "Importer",
        ["valueToleranceEur"] = Clone(legacy["toleranzWertEur"]),
        ["weightTolerancePercent"] = Clone(legacy["toleranzGewichtProzent"]),
    };

    /// <summary>Legacy keys look like "EA-DE": mode abbreviation and language.</summary>
    private static (string Mode, string Language) PreferenceKey(string? key)
    {
        var parts = (key ?? string.Empty).Split('-', 2);
        return (Mode(parts[0]), parts.Length > 1 ? parts[1].ToLowerInvariant() : "de");
    }

    private static string Mode(string abbreviation) => abbreviation switch
    {
        "EA" => "ApprovedExporter",
        "REX" => "RegisteredExporter",
        "OHNE" => "WithoutAuthorisation",
        "EUR1" => "MovementCertificate",
        "KEINE" or "" => "None",
        _ => throw new InvalidOperationException("Unknown legacy preference mode."),
    };

    private static string? Folder(string? legacy) => legacy?.Replace("%DOKUMENTE%", "%DOCUMENTS%", StringComparison.Ordinal);

    private static JsonObject Object(JsonObject parent, string name) => parent[name] as JsonObject ?? [];

    private static IEnumerable<JsonObject> Array(JsonObject parent, string name) =>
        (parent[name] as JsonArray ?? []).OfType<JsonObject>();

    private static string? Text(JsonObject parent, string name) => parent[name]?.GetValue<string>();

    private static JsonNode? Clone(JsonNode? node) => node?.DeepClone();
}
