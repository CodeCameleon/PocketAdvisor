using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// The exchange rates served by the exchange rate stub (.github/integration-tests/exchange_rate_stub.py).
/// </summary>
internal static class TestExchangeRates
{
    #region Constants

    /// <summary>
    /// The number of Hungarian forints worth one euro in the stub.
    /// </summary>
    public const decimal EuroToForint = 400m;

    /// <summary>
    /// The number of US dollars worth one euro in the stub.
    /// </summary>
    public const decimal EuroToDollar = 1.25m;

    /// <summary>
    /// The number of pounds sterling worth one euro in the stub.
    /// </summary>
    public const decimal EuroToPound = 0.8m;

    /// <summary>
    /// The maximum time the worker may take to store the rates after the API has started.
    /// </summary>
    private static readonly TimeSpan StoreTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The pause between two checks of the database.
    /// </summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The number of past days in which the newest rate is searched. The stub serves no rates on weekends,
    /// so the newest rate can be from the last Friday.
    /// </summary>
    private const int RecentDays = 7;

    #endregion

    #region WaitUntilStoredAsync

    /// <summary>
    /// Waits until the background worker has stored the recent euro rates of the stub, asynchronously.
    /// </summary>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains the recent
    /// euro rates stored in the database.
    /// </returns>
    /// <exception cref="TimeoutException">
    /// If the rates were not stored before the deadline.
    /// </exception>
    public static async Task<IReadOnlyList<ExchangeRate>> WaitUntilStoredAsync()
    {
        DateOnly since = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-RecentDays);
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (true)
        {
            List<ExchangeRate> rates = await TestDatabase.QueryAsync(context =>
                context.ExchangeRates.Where(er =>
                    er.Base == ECurrencyCode.Eur && er.Date >= since
                ).ToListAsync()
            );

            if (rates.Any(er => er.Target == ECurrencyCode.Huf))
            {
                return rates;
            }

            TimeSpan remaining = StoreTimeout - stopwatch.Elapsed;

            if (remaining <= TimeSpan.Zero)
            {
                throw new TimeoutException(
                    $"The worker did not store the exchange rates of " +
                    $"the stub within {StoreTimeout.TotalSeconds} seconds."
                );
            }

            await Task.Delay(remaining < PollInterval ? remaining : PollInterval);
        }
    }

    #endregion
}
