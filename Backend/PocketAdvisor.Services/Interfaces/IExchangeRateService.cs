using FluentResults;

namespace PocketAdvisor.Services.Interfaces;

/// <summary>
/// Defines the service interface for performing operations related to exchange rates.
/// </summary>
public interface IExchangeRateService
    : IBaseService
{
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
