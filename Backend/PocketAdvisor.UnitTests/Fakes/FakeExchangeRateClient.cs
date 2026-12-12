using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Services.Clients.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The replacement of the exchange rate client for unit testing purposes,
/// which returns the configured rates and records the requests.
/// </summary>
internal sealed class FakeExchangeRateClient
    : IExchangeRateClient
{
    #region Fields

    /// <summary>
    /// The field containing the requests made through the client, in the order of the calls.
    /// </summary>
    private readonly List<(ECurrencyCode BaseCurrency, DateOnly From)> _requests = [];

    #endregion

    #region Properties

    /// <summary>
    /// The exchange rates returned by every request.
    /// </summary>
    public List<ExchangeRate> Rates { get; } = [];

    /// <summary>
    /// The exception thrown by every request instead of returning the rates,
    /// or <see langword="null" /> if the requests succeed.
    /// </summary>
    public Exception? Exception { get; set; }

    /// <summary>
    /// The requests made through the client, in the order of the calls.
    /// </summary>
    public IReadOnlyList<(ECurrencyCode BaseCurrency, DateOnly From)> Requests => _requests;

    #endregion

    #region GetExchangeRatesAsync

    /// <inheritdoc />
    public Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesAsync(ECurrencyCode baseCurrency,
        DateOnly from, CancellationToken cancellationToken = default)
    {
        _requests.Add((baseCurrency, from));

        if (Exception is not null)
        {
            return Task.FromException<IReadOnlyList<ExchangeRate>>(Exception);
        }

        IReadOnlyList<ExchangeRate> rates = Rates.Select(r => new ExchangeRate
        {
            Base = r.Base,
            Target = r.Target,
            Date = r.Date,
            Rate = r.Rate
        }).ToList();

        return Task.FromResult(rates);
    }

    #endregion
}
