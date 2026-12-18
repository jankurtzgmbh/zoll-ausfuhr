using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The places and parties of a declaration: consignee, destination, delivery terms, customs offices and route.</summary>
internal sealed record Parties(
    Address Consignee,
    CountryCode Destination,
    Incoterm Incoterm,
    string IncotermPlace,
    GoodsLocation GoodsLocation,
    CustomsOfficeNumber ExportCustomsOffice,
    CustomsOfficeNumber ExitCustomsOffice,
    string TransportMode,
    IReadOnlyList<RouteStop> Route);
