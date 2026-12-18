namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>Fixed values of the <c>E_EXP_DAT</c> V30 import file. The declaration model carries meaning; these constants are file format.</summary>
internal static class ExpDatConstants
{
    public const string Version = "V30";
    public const string ImportType = "JAM";
    public const string Processing = "I";
    public const string DeclarationKind = "EX";
    public const string DeclarationType = "00000200";
    public const string PartiesConstellation = "0000";
    public const string ExportCountry = "DE";
    public const string AutoSend = "0";
    public const string Container = "0";
    public const string Security = "2";
    public const string ValueKind = "11";
    public const string FreightPayment = "H";
    public const string PresentationLocationType = "D";
    public const string PresentationLocationQualifier = "Z";
    public const string BorderTransportMode = "3";
    public const string MeansOfTransportType = "30";
    public const string MeansOfTransportUnknown = "UNBEKANNT";
    public const string MeansOfTransportNationality = "QU";
    public const string Procedure = "10";
    public const string PackageKind = "CT";
    public const string PackageMarks = "ADR";
    public const string InvoiceDocumentType = "N380";
    public const string MeansReference = "BFM001";
    public const string PresentationTimeFormat = "yyyyMMddHHmmss";
    public const int MaxItems = 999;
}
