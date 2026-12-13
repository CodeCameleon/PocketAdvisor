using FluentResults;
using Microsoft.Extensions.Options;
using PocketAdvisor.Services.Configurations;
using PocketAdvisor.Services.Interfaces;
using PocketAdvisor.WebApplication.Telemetry;

namespace PocketAdvisor.WebApplication.Workers;

/// <summary>
/// Represents the background worker that keeps the stored exchange rates up to date.
/// </summary>
public sealed partial class ExchangeRateWorker
    : BackgroundService
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeRateWorker" /> class.
    /// </summary>
    /// <param name="logger">The logger for the class.</param>
    /// <param name="serviceScopeFactory">
    /// The factory for creating the service scope of each update.
    /// </param>
    /// <param name="exchangeRatesOptions">
    /// The exchange rates options for accessing the exchange rates configuration values.
    /// </param>
    /// <param name="exchangeRateMetrics">The metrics that record the outcome of every update.</param>
    /// <exception cref="ArgumentNullException">
    /// If any of the given parameters is <see langword="null" />.
    /// </exception>
    public ExchangeRateWorker(ILogger<ExchangeRateWorker> logger, IServiceScopeFactory serviceScopeFactory,
        IOptions<ExchangeRatesOptions> exchangeRatesOptions, ExchangeRateMetrics exchangeRateMetrics)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(serviceScopeFactory);
        ArgumentNullException.ThrowIfNull(exchangeRatesOptions);
        ArgumentNullException.ThrowIfNull(exchangeRateMetrics);

        Logger = logger;
        ServiceScopeFactory = serviceScopeFactory;
        ExchangeRatesOptions = exchangeRatesOptions;
        ExchangeRateMetrics = exchangeRateMetrics;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The logger for the class.
    /// </summary>
    private ILogger<ExchangeRateWorker> Logger { get; }

    /// <summary>
    /// The factory for creating the service scope of each update.
    /// </summary>
    private IServiceScopeFactory ServiceScopeFactory { get; }

    /// <summary>
    /// The exchange rates options for accessing the exchange rates configuration values.
    /// </summary>
    private IOptions<ExchangeRatesOptions> ExchangeRatesOptions { get; }

    /// <summary>
    /// The metrics that record the outcome of every update.
    /// </summary>
    private ExchangeRateMetrics ExchangeRateMetrics { get; }

    #endregion

    #region LogMessages

    /// <summary>
    /// Logs that the worker has started.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="intervalHours">The number of hours between two updates.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "The exchange rate worker has started, updating every {IntervalHours} hours.")]
    private static partial void LogWorkerStarted(ILogger logger, int intervalHours);

    /// <summary>
    /// Logs that an update of the exchange rates has failed with the reported errors.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="errors">The errors reported by the service.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "The exchange rate update failed ({Errors}), it is retried at the next interval.")]
    private static partial void LogUpdateFailed(ILogger logger, IEnumerable<IError> errors);

    /// <summary>
    /// Logs that an update of the exchange rates has failed with an unexpected exception.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The exception that caused the failure.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Error,
        Message = "The exchange rate update failed unexpectedly, it is retried at the next interval.")]
    private static partial void LogUpdateFailedUnexpectedly(ILogger logger, Exception exception);

    #endregion

    #region ExecuteAsync

    /// <summary>
    /// Executes the background worker asynchronously, updating the exchange rates at the configured interval.
    /// </summary>
    /// <param name="stoppingToken">The token that signals that the application is stopping.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int intervalHours = ExchangeRatesOptions.Value.RefreshIntervalHours;

        LogWorkerStarted(Logger, intervalHours);

        using PeriodicTimer timer = new(TimeSpan.FromHours(intervalHours));

        do
        {
            await UpdateExchangeRatesAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    #endregion

    #region UpdateExchangeRatesAsync

    /// <summary>
    /// Runs a single update of the exchange rates in its own service scope asynchronously.
    /// </summary>
    /// <param name="stoppingToken">The token that signals that the application is stopping.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task UpdateExchangeRatesAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using AsyncServiceScope scope = ServiceScopeFactory.CreateAsyncScope();

            IExchangeRateService exchangeRateService =
                scope.ServiceProvider.GetRequiredService<IExchangeRateService>();

            Result<int> result = await exchangeRateService.UpdateExchangeRatesAsync(stoppingToken);

            if (result.IsFailed)
            {
                ExchangeRateMetrics.RecordFailure();
                LogUpdateFailed(Logger, result.Errors);

                return;
            }

            ExchangeRateMetrics.RecordSuccess();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The application is stopping, so the update is abandoned without an error.
            throw;
        }
        catch (Exception exception)
        {
            ExchangeRateMetrics.RecordFailure();
            LogUpdateFailedUnexpectedly(Logger, exception);
        }
    }

    #endregion
}
