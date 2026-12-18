using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Gives the customs exchange rates that apply on a day (published monthly by German customs).</summary>
public interface IExchangeRateProvider
{
    /// <summary>Gets the rates that apply on a day.</summary>
    /// <param name="day">The day; for an export the day of the export.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The rates (currencies without a published rate are missing), or an error if the rates cannot be obtained.</returns>
    Task<Result<IReadOnlyList<ExchangeRate>>> GetRatesAsync(DateOnly day, CancellationToken cancellationToken);
}
