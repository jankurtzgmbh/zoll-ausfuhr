using System.Globalization;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;

namespace ZollAusfuhr.Rates.Zoll;

/// <summary>
/// Fetches the customs exchange rates ("Aktuelle Wechselkurse", German customs) for the calendar month of a day from the public
/// XML export. Only the quoted currencies (<c>kursart=1</c>, units per euro) are used. Nothing is stored; every call asks again.
/// </summary>
public sealed class ZollExchangeRateProvider : IExchangeRateProvider
{
    private const long MaxBytes = 4_000_000;
    private static readonly TimeSpan DefaultDeadline = TimeSpan.FromSeconds(30);

    private static readonly Uri DefaultBase = new("https://www.zoll.de/SiteGlobals/Functions/Kurse/KursExport.xml");

    private readonly HttpClient _client;
    private readonly Uri _endpoint;
    private readonly TimeSpan _deadline;

    /// <summary>Initializes a new instance of the <see cref="ZollExchangeRateProvider"/> class.</summary>
    /// <param name="client">The HTTP client; its timeout limits how long an export waits for the rates.</param>
    /// <param name="endpoint">The address of the XML export; <see langword="null"/> takes the one of German customs.</param>
    /// <param name="deadline">How long the whole retrieval (connecting, waiting for the answer and reading it) may take; <see langword="null"/> takes 30 seconds. A slow server that sends a byte now and then cannot hold an export longer.</param>
    public ZollExchangeRateProvider(HttpClient client, Uri? endpoint = null, TimeSpan? deadline = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _endpoint = endpoint ?? DefaultBase;
        _deadline = deadline ?? DefaultDeadline;
    }

    /// <summary>Builds the address that asks for the rates of the month of a day.</summary>
    /// <param name="endpoint">The address of the XML export.</param>
    /// <param name="day">A day of the month.</param>
    /// <returns>The address with the query.</returns>
    internal static Uri RequestUri(Uri endpoint, DateOnly day)
    {
        var last = DateTime.DaysInMonth(day.Year, day.Month);
        var query = string.Create(
            CultureInfo.InvariantCulture,
            $"view=xmlexportkursesearchresultzoll&kursart=1&startdatum_tag2=01&startdatum_monat2={day.Month:00}&startdatum_jahr2={day.Year:0000}&enddatum_tag2={last:00}&enddatum_monat2={day.Month:00}&enddatum_jahr2={day.Year:0000}&sort=asc&spalte=gueltigkeit");
        return new UriBuilder(endpoint) { Query = query }.Uri;
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<ExchangeRate>>> GetRatesAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var failure = OperationError.Create(ErrorKind.StorageFailure, ExportMessageKeys.RatesUnavailable, day);
        var callerToken = cancellationToken;

        // The timeout of the HTTP client ends with the response headers; reading the body needs the deadline as well.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_deadline);
        cancellationToken = limit.Token;
        try
        {
            using var response = await _client.GetAsync(RequestUri(_endpoint, day), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return failure with { Detail = $"HTTP {(int)response.StatusCode}" };
            }

            if (response.Content.Headers.ContentLength > MaxBytes)
            {
                return failure with { Detail = "response too large" };
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var copied = await CopyLimitedAsync(body, buffer, cancellationToken).ConfigureAwait(false);
            if (!copied)
            {
                return failure with { Detail = "response too large" };
            }

            buffer.Position = 0;
            var parsed = ZollRateXml.Parse(buffer, ExportMessageKeys.RatesUnavailable);
            return parsed.IsSuccess
                ? Result.Ok<IReadOnlyList<ExchangeRate>>([.. parsed.Value.Where(rate => rate.AppliesOn(day))])
                : failure with { Detail = parsed.Error!.Detail };
        }
        catch (HttpRequestException exception)
        {
            return failure with { Detail = exception.Message };
        }
        catch (OperationCanceledException) when (!callerToken.IsCancellationRequested)
        {
            return failure with { Detail = "timeout" };
        }
    }

    private static async Task<bool> CopyLimitedAsync(Stream source, Stream target, CancellationToken cancellationToken)
    {
        var chunk = new byte[16 * 1024];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > MaxBytes)
            {
                return false;
            }

            await target.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return true;
    }
}
