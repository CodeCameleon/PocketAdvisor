using FluentResults;
using PocketAdvisor.Enums;
using PocketAdvisor.Responses.ExchangeRates;

namespace PocketAdvisor.Services.Interfaces;

/// <summary>
/// Defines the service interface for performing operations related to exchange rates.
/// </summary>
public interface IExchangeRateService
    : IBaseService
{
    /// <summary>
    /// Suggests the exchange rate between two currencies for the specified date from
    /// the stored rates asynchronously.
    /// </summary>
    /// <param name="fromCurrency">The currency the amount is converted from.</param>
    /// <param name="toCurrency">The currency the amount is converted to.</param>
    /// <param name="neededDate">The date for which the rate is needed.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result{TValue}" /> indicating the success or failure of the operation.
    /// If successful, the result contains the suggested exchange rate between the
    /// two currencies for the specified date.
    /// </returns>
    Task<Result<ExchangeRateResponse>> GetExchangeRateAsync(ECurrencyCode fromCurrency,
        ECurrencyCode toCurrency, DateOnly neededDate);

    /// <summary>
    /// Fetches the exchange rates of the last configured number of days from the external source,
    /// and stores the ones that are not stored yet, asynchronously.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token to cancel the operation.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result{TValue}" /> indicating the success or failure of the operation.
    /// If successful, the result contains the number of newly stored exchange rates.
    /// </returns>
    Task<Result<int>> UpdateExchangeRatesAsync(CancellationToken cancellationToken = default);
}
