using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PocketAdvisor.DbContexts.Interfaces;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Repositories.Interfaces;
using PocketAdvisor.Services.Clients.Interfaces;
using PocketAdvisor.Services.Configurations;
using PocketAdvisor.Services.Interfaces;
using PocketAdvisor.Services.Resources;

namespace PocketAdvisor.Services.Implementations;

/// <summary>
/// Represents the service implementation for performing operations related to exchange rates.
/// </summary>
public sealed partial class ExchangeRateService
    : BaseDatabaseService<ExchangeRateService>, IExchangeRateService
{
    #region Constants

    /// <summary>
    /// The base currency of the stored exchange rates.<br />
    /// The reference rates of the European Central Bank are published against the euro,
    /// so the rate between any two other currencies is derived from their euro rates.
    /// </summary>
    private const ECurrencyCode BaseCurrency = ECurrencyCode.Eur;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeRateService" /> class.
    /// </summary>
    /// <param name="logger">The logger for the class.</param>
    /// <param name="transactionManager">The transaction manager of the database.</param>
    /// <param name="timeProvider">The provider of the current time.</param>
    /// <param name="exchangeRatesOptions">
    /// The exchange rates options for accessing the exchange rates configuration values.
    /// </param>
    /// <param name="exchangeRateClient">The client for fetching the exchange rates.</param>
    /// <param name="exchangeRateRepository">The exchange rate repository instance.</param>
    /// <exception cref="ArgumentNullException">
    /// If any of the given parameters is <see langword="null" />.
    /// </exception>
    public ExchangeRateService(ILogger<ExchangeRateService> logger, ITransactionManager transactionManager,
        TimeProvider timeProvider, IOptions<ExchangeRatesOptions> exchangeRatesOptions,
        IExchangeRateClient exchangeRateClient, IExchangeRateRepository exchangeRateRepository)
        : base(logger, transactionManager)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(exchangeRatesOptions);
        ArgumentNullException.ThrowIfNull(exchangeRateClient);
        ArgumentNullException.ThrowIfNull(exchangeRateRepository);

        TimeProvider = timeProvider;
        ExchangeRatesOptions = exchangeRatesOptions;
        ExchangeRateClient = exchangeRateClient;
        ExchangeRateRepository = exchangeRateRepository;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The provider of the current time.
    /// </summary>
    private TimeProvider TimeProvider { get; }

    /// <summary>
    /// The exchange rates options for accessing the exchange rates configuration values.
    /// </summary>
    private IOptions<ExchangeRatesOptions> ExchangeRatesOptions { get; }

    /// <summary>
    /// The client for fetching the exchange rates.
    /// </summary>
    private IExchangeRateClient ExchangeRateClient { get; }

    /// <summary>
    /// The exchange rate repository instance.
    /// </summary>
    private IExchangeRateRepository ExchangeRateRepository { get; }

    #endregion

    #region LogMessages

    /// <summary>
    /// Logs that the exchange rates are being updated.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="from">The first date whose exchange rates are updated.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "Updating the exchange rates from {From}...")]
    private static partial void LogUpdatingExchangeRates(ILogger logger, DateOnly from);

    /// <summary>
    /// Logs that the exchange rates were updated.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">The number of newly stored exchange rates.</param>
    /// <param name="latestDate">The date of the newest stored exchange rate.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information,
        Message = "Stored {Count} new exchange rates, the newest rate is from {LatestDate}.")]
    private static partial void LogExchangeRatesUpdated(ILogger logger, int count, DateOnly? latestDate);

    /// <summary>
    /// Logs that the newest stored exchange rate is older than the accepted maximum age.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="latestDate">The date of the newest stored exchange rate.</param>
    /// <param name="maxAgeDays">The maximum accepted age in days.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Warning,
        Message = "The newest exchange rate is from {LatestDate}, older than {MaxAgeDays} days.")]
    private static partial void LogExchangeRatesStale(ILogger logger, DateOnly? latestDate, int maxAgeDays);

    /// <summary>
    /// Logs that the exchange rates could not be fetched from the external source.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The exception that caused the failure.</param>
    [LoggerMessage(EventId = 4, Level = LogLevel.Warning,
        Message = "The exchange rates could not be fetched from the external source.")]
    private static partial void LogExchangeRatesUnavailable(ILogger logger, Exception exception);

    #endregion

    #region IsExternalSourceFailure

    /// <summary>
    /// Determines whether the exception is an expected failure of the external source, which is
    /// reported as a failed result instead of being thrown.
    /// </summary>
    /// <param name="exception">The exception thrown while fetching the exchange rates.</param>
    /// <param name="cancellationToken">The cancellation token of the operation.</param>
    /// <returns>
    /// <see langword="true" />, if the source cannot be reached, timed out, or responded in an
    /// unexpected format, <see langword="false" /> otherwise.
    /// </returns>
    private static bool IsExternalSourceFailure(Exception exception, CancellationToken cancellationToken)
    {
        return exception switch
        {
            HttpRequestException or InvalidDataException => true,

            // The HTTP client reports its own timeout as a cancellation, which must not be
            // confused with the cancellation requested by the caller.
            TaskCanceledException => !cancellationToken.IsCancellationRequested,

            _ => false
        };
    }

    #endregion

    #region UpdateExchangeRatesAsync

    /// <inheritdoc />
    public async Task<Result<int>> UpdateExchangeRatesAsync(CancellationToken cancellationToken = default)
    {
        ExchangeRatesOptions options = ExchangeRatesOptions.Value;
        DateOnly today = DateOnly.FromDateTime(TimeProvider.GetUtcNow().UtcDateTime);
        DateOnly from = today.AddDays(-options.BackfillDays);

        LogUpdatingExchangeRates(Logger, from);

        IReadOnlyList<ExchangeRate> fetched;
        try
        {
            fetched = await ExchangeRateClient.GetExchangeRatesAsync(
                BaseCurrency,
                from,
                cancellationToken
            );
        }
        catch (Exception exception) when (IsExternalSourceFailure(exception, cancellationToken))
        {
            LogExchangeRatesUnavailable(Logger, exception);

            return Result.Fail<int>(ValidationMessages.ExchangeRatesUnavailable);
        }

        var stored = await ExchangeRateRepository.GetAllAsync(
            er => er.Base == BaseCurrency && er.Date >= from,
            er => new { er.Target, er.Date },
            cancellationToken
        );
        HashSet<(ECurrencyCode Target, DateOnly Date)> storedKeys = stored
            .Select(er => (er.Target, er.Date))
            .ToHashSet();

        List<ExchangeRate> missing = fetched
            .Where(er => er.Base == BaseCurrency && er.Date <= today)
            .DistinctBy(er => (er.Target, er.Date))
            .Where(er => !storedKeys.Contains((er.Target, er.Date)))
            .ToList();

        if (missing.Count > 0)
        {
            await TransactionManager.BeginTransactionAsync(cancellationToken);

            foreach (ExchangeRate exchangeRate in missing)
            {
                await ExchangeRateRepository.CreateAsync(exchangeRate, cancellationToken);
            }

            await TransactionManager.CommitTransactionAsync(cancellationToken);
        }

        DateOnly? latestDate = stored.Select(er => (DateOnly?)er.Date)
            .Concat(missing.Select(er => (DateOnly?)er.Date))
            .Max();

        LogExchangeRatesUpdated(Logger, missing.Count, latestDate);

        if (latestDate is null || latestDate.Value.AddDays(options.MaxRateAgeDays) < today)
        {
            LogExchangeRatesStale(Logger, latestDate, options.MaxRateAgeDays);
        }

        return Result.Ok(missing.Count);
    }

    #endregion
}
