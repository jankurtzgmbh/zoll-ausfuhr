using System.Text;
using System.Xml;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>
/// Writes an <see cref="ExportDeclaration"/> as <c>E_EXP_DAT</c> V30 import file for Z-ATLAS. The file is produced with
/// <see cref="XmlWriter"/> only (never by string concatenation), so values cannot break the structure.
/// </summary>
public static class ExpDatWriter
{
    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        IndentChars = "\t",
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace,
        CheckCharacters = true,
        OmitXmlDeclaration = true,
    };

    /// <summary>Creates the file content: UTF-8 without byte order mark.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <returns>The bytes of the XML file.</returns>
    /// <exception cref="InvalidOperationException">The declaration has no items or more than 999.</exception>
    public static byte[] Write(ExportDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        if (declaration.Items.Count is 0 or > ExpDatConstants.MaxItems)
        {
            throw new InvalidOperationException("A declaration needs between 1 and 999 items.");
        }

        using var stream = new MemoryStream();

        // The declaration is written by hand so that it reads exactly like the files of the previous solution (upper-case UTF-8).
        stream.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"u8);
        using (var writer = XmlWriter.Create(stream, Settings))
        {
            WriteDataSet(writer, declaration);
        }

        return stream.ToArray();
    }

    private static void WriteDataSet(XmlWriter writer, ExportDeclaration declaration)
    {
        var customs = declaration.Declarant.Customs;
        writer.WriteStartElement("ExpDatDataSet");
        writer.Text("version", ExpDatConstants.Version);
        writer.Text("importTyp", ExpDatConstants.ImportType);
        writer.Text("verarbeitung", ExpDatConstants.Processing);
        writer.Text("partnerNr", customs.PartnerNumber);
        writer.Text("kundenNr", customs.CustomerNumber);
        writer.WriteStartElement("ExpDatKopfListe");
        writer.WriteStartElement("im80ExpDatKopf");
        WriteHeader(writer, declaration);
        WriteMeansOfTransport(writer);
        WriteRoute(writer, declaration);
        WriteItems(writer, declaration);
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteHeader(XmlWriter writer, ExportDeclaration declaration)
    {
        WriteIdentification(writer, declaration);
        WriteDeclarant(writer, declaration);
        WriteDelivery(writer, declaration);
        WriteConsignee(writer, declaration);
        WritePresentationLocation(writer, declaration);
    }

    private static void WriteIdentification(XmlWriter writer, ExportDeclaration declaration)
    {
        writer.Text("firmenNr", declaration.Declarant.Customs.CompanyNumber);
        writer.Text("vo01RefnrVorsystem", declaration.Reference);
        writer.Text("vo01BezugNr", declaration.Reference);
        writer.Text("ja10KnzAutoversand", ExpDatConstants.AutoSend);
        writer.Text("ja10ArtAnmeldungAusfuhr", ExpDatConstants.DeclarationKind);
        writer.Text("ja10ExpDeclType", ExpDatConstants.DeclarationType);
        writer.Text("ja10BeteiligtenKonstell", ExpDatConstants.PartiesConstellation);
        writer.Text("ja10Ausfuhrland", ExpDatConstants.ExportCountry);
        writer.Text("ja10Bestimmungsland", declaration.Destination.Value);
        writer.Text("ja10Container", ExpDatConstants.Container);
        writer.Text("ja10Security", ExpDatConstants.Security);
        writer.Amount("ja10GvRechnungspreis", declaration.InvoiceValue.Amount, 2);
        writer.Text("ja10GvWaehrung", declaration.InvoiceValue.Currency);
        writer.Text("ja10GvArt", ExpDatConstants.ValueKind);
        writer.Text("ja10AfzDienststellenNr", declaration.ExportCustomsOffice.Value);
        writer.Text("ja10VazDienststellenNr", declaration.ExitCustomsOffice.Value);
    }

    private static void WriteDeclarant(XmlWriter writer, ExportDeclaration declaration)
    {
        var customs = declaration.Declarant.Customs;
        var contact = declaration.Declarant.Contact;
        writer.Text("ja10AnmeldTin", customs.Eori);
        writer.Text("ja10AnmeldNiederlassungNr", customs.Branch);
        writer.Text("ja10AnmeldAnsprBearbeiter", contact.Name);
        writer.Text("ja10AnmeldAnsprFon", contact.Phone);
        writer.Text("ja10AnmeldAnsprEmail", contact.Email);
    }

    private static void WriteDelivery(XmlWriter writer, ExportDeclaration declaration)
    {
        writer.Text("ja10LbIncotermCode", declaration.Incoterm.Value);
        writer.Text("ja10LbOrt", declaration.IncotermPlace);
        writer.Text("ja10LbCountry", declaration.Destination.Value);
        writer.Text("ja10BmiVerkehrszweig", declaration.TransportMode);
        writer.Text("ja10BmgVerkehrszweig", ExpDatConstants.BorderTransportMode);
        writer.Text("ja10BmgArt", ExpDatConstants.MeansOfTransportType);
        writer.Text("ja10BmgKennzeichen", ExpDatConstants.MeansOfTransportUnknown);
        writer.Text("ja10BmgStaatszugehoer", ExpDatConstants.MeansOfTransportNationality);
        writer.Text("ja10ZahlwBefoerdkost", ExpDatConstants.FreightPayment);
        writer.Moment("ja10GestAnfang", declaration.PresentationFrom);
        writer.Moment("ja10GestEnde", declaration.PresentationTo);
        writer.Amount("ja10GesamtRohmasse", declaration.GrossMass.Kilograms, 3);
        writer.Text("ja10ReferenceNumberUcr", declaration.DeliveryNoteReference);
    }

    private static void WriteConsignee(XmlWriter writer, ExportDeclaration declaration)
    {
        var consignee = declaration.Consignee;
        writer.Text("ja10EmpfName", consignee.Name);
        writer.Text("ja10EmpfZusatz", consignee.Addition);
        writer.Text("ja10EmpfStrasseHausNr", consignee.Street);
        writer.Text("ja10EmpfPlzOrt", consignee.PostalCode);
        writer.Text("ja10EmpfOrt", consignee.City);
        writer.Text("ja10EmpfLand", declaration.Destination.Value);
    }

    private static void WritePresentationLocation(XmlWriter writer, ExportDeclaration declaration)
    {
        var location = declaration.GoodsLocation;
        writer.Text("ja10LocGoodsType", ExpDatConstants.PresentationLocationType);
        writer.Text("ja10LocGoodsQual", ExpDatConstants.PresentationLocationQualifier);
        writer.Text("ja10LocGoodsAddComInfo", location.Addition);
        writer.Text("ja10LocGoodsAddStreet", location.Street);
        writer.Text("ja10LocGoodsAddPcode", location.PostalCode);
        writer.Text("ja10LocGoodsAddCity", location.City);
        writer.Text("ja10LocGoodsAddCountry", ExpDatConstants.ExportCountry);
    }

    private static void WriteMeansOfTransport(XmlWriter writer)
    {
        writer.WriteStartElement("ExpDatTraMeansListe");
        writer.WriteStartElement("imjjExpDatTraMeans");
        writer.Text("ja59RefnrPreSystem", ExpDatConstants.MeansReference);
        writer.Text("ja59L1TraMeansSeq", 1);
        writer.Text("ja59L1TypeIdent", ExpDatConstants.MeansOfTransportType);
        writer.Text("ja59L1IdentNumber", ExpDatConstants.MeansOfTransportUnknown);
        writer.Text("ja59L1Nationality", ExpDatConstants.MeansOfTransportNationality);
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteRoute(XmlWriter writer, ExportDeclaration declaration)
    {
        writer.WriteStartElement("ExpDatRoutenListe");
        for (var index = 0; index < declaration.Route.Count; index++)
        {
            var stop = declaration.Route[index];
            writer.WriteStartElement("im82ExpDatRoute");
            writer.Reference("ja21RefnrVorsystem", "ROUTE_", index + 1);
            writer.Text("ja21Reihenfolge", stop.Sequence);
            writer.Text("ja21Land", stop.Country.Value);
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    private static void WriteItems(XmlWriter writer, ExportDeclaration declaration)
    {
        writer.WriteStartElement("ExpDatPosListe");
        foreach (var item in declaration.Items)
        {
            WriteItem(writer, declaration, item);
        }

        writer.WriteEndElement();
    }

    private static void WriteItem(XmlWriter writer, ExportDeclaration declaration, DeclarationItem item)
    {
        writer.WriteStartElement("im81ExpDatPos");
        writer.Reference("ja12RefnrVorsystem", "POS", item.Number);
        writer.WriteElementString("ja12ExpDatPosSeq", string.Empty);
        writer.Text("ja12PosNr", item.Number);
        writer.Amount("ja12AhsWert", item.StatisticalValue, 0);
        writer.Text("ja12VerfAngemeld", ExpDatConstants.Procedure);
        writer.Text("ja12VerfVoran", item.PreviousProcedure);
        writer.Text("ja12Ursprungsland", item.Origin.Value);
        writer.Text("ja12UrsprungsBundesland", item.FederalState);
        writer.Text("ja12Warenbezeichnung", item.Description);
        writer.Text("ja12WarenNrKn8", item.HsCode.Value);
        writer.Text("ja12Kn8HarmSysCode1to6", item.HsCode.Subheading);
        writer.Text("ja12Kn8CombNomCode7to8", item.HsCode.Subdivision);
        writer.Amount("ja12Rohmasse", item.GrossMass.Kilograms, 3);
        writer.Amount("ja12Eigenmasse", item.NetMass.Kilograms, 3);
        if (item.SpecialUnitQuantity is { } quantity)
        {
            writer.Text("ja12AhsMenge", quantity);
        }

        WritePackages(writer, item);
        if (item.Number == 1)
        {
            WriteDocuments(writer, declaration);
        }

        writer.WriteEndElement();
    }

    private static void WritePackages(XmlWriter writer, DeclarationItem item)
    {
        writer.WriteStartElement("ExpDatPackstueckeListe");
        writer.WriteStartElement("im84ExpDatPackstuecke");
        writer.Reference("ja14RefnrVorsystem", "PST", item.Number);
        writer.Text("ja14Verpackungsart", ExpDatConstants.PackageKind);
        writer.Text("ja14Anzahl", item.Packages);
        writer.Text("ja14ZeichenNummern", ExpDatConstants.PackageMarks);
        if (item.Number != 1)
        {
            writer.Text("ja14HauptpackPos", 1);
        }

        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteDocuments(XmlWriter writer, ExportDeclaration declaration)
    {
        writer.WriteStartElement("ExpDatUnterlagenListe");
        for (var index = 0; index < declaration.InvoiceNumbers.Count; index++)
        {
            writer.WriteStartElement("im86ExpDatUnterlagen");
            writer.Reference("ja16RefnrVorsystem", "POS_UNT", index + 1);
            writer.Text("ja16ExpDatUnterlageSeq", index + 1);
            writer.Text("ja16Typ", ExpDatConstants.InvoiceDocumentType);
            writer.Text("ja16Referenz", declaration.InvoiceNumbers[index]);
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }
}
