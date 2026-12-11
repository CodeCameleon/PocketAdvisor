using PocketAdvisor.Entities;
using PocketAdvisor.Enums;

namespace PocketAdvisor.Services.Clients.Interfaces;

/// <summary>
/// Defines the client interface for fetching exchange rates from an external source.
/// </summary>
public interface IExchangeRateClient
{
    /// <summary>
    /// Fetches the daily exchange rates of the given base currency, from the given
    /// date up to the latest published date, asynchronously.
    /// </summary>
    /// <param name="baseCurrency">The base currency of the exchange rates.</param>
    /// <param name="from">The first date whose exchange rates are fetched.</param>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains the fetched exchange rates.
    /// </returns>
    /// <exception cref="HttpRequestException">
    /// If the external source cannot be reached, or it does not respond with a success status code.
    /// </exception>
    /// <exception cref="InvalidDataException">
    /// If the response of the external source is not in the expected format.
    /// </exception>
    Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesAsync(ECurrencyCode baseCurrency,
        DateOnly from, CancellationToken cancellationToken = default);
}
