using System.Reflection;
using System.Xml;
using System.Xml.Schema;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>
/// Checks an <c>E_EXP_DAT</c> file against the XSD that is embedded in the assembly. The XSD is <em>derived</em> from working
/// import files; it is replaced as soon as the official interface description of the customs software vendor is available.
/// </summary>
public static class ExpDatSchema
{
    private const string ResourceName = "ZollAusfuhr.Export.ZAtlas.Schemas.E_EXP_DAT_V30.derived.xsd";

    private static readonly Lazy<XmlSchemaSet> Schemas = new(Load);

    /// <summary>Validates the file content.</summary>
    /// <param name="xml">The bytes of the file.</param>
    /// <returns>The deviations from the schema, one line each; empty if the file is valid.</returns>
    public static IReadOnlyList<string> Validate(byte[] xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        var problems = new List<string>();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            ValidationType = ValidationType.Schema,
            Schemas = Schemas.Value,
        };
        settings.ValidationEventHandler += (_, args) => problems.Add($"{args.Severity}: line {args.Exception?.LineNumber}: {args.Message}");

        try
        {
            using var stream = new MemoryStream(xml);
            using var reader = XmlReader.Create(stream, settings);
            while (reader.Read())
            {
            }
        }
        catch (XmlException exception)
        {
            problems.Add($"Error: line {exception.LineNumber}: {exception.Message}");
        }

        return problems;
    }

    private static XmlSchemaSet Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The embedded schema is missing.");
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var set = new XmlSchemaSet { XmlResolver = null };
        set.Add(null, reader);
        set.Compile();
        return set;
    }
}
