using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>A country on the route of the goods.</summary>
/// <param name="Sequence">The sequence number: 1 for the country of export, 99 for the destination, steps of 10 in between.</param>
/// <param name="Country">The country.</param>
public sealed record RouteStop(int Sequence, CountryCode Country);
