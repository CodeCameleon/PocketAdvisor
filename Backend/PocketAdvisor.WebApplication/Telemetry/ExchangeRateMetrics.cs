using System.Diagnostics.Metrics;
using PocketAdvisor.WebApplication.Constants;

namespace PocketAdvisor.WebApplication.Telemetry;

/// <summary>
/// The metrics of the background worker that keeps the exchange rates up to date.
/// </summary>
public sealed class ExchangeRateMetrics
{
    #region Constants

    /// <summary>
    /// The name of the counter of the finished updates. Prometheus stores it as
    /// <c>pocketadvisor_exchange_rate_updates_total</c>.
    /// </summary>
    public const string UpdatesInstrumentName = "pocketadvisor.exchange_rate.updates";

    /// <summary>
    /// The name of the gauge of the time of the last successful update, in Unix seconds.
    /// Prometheus stores it as <c>pocketadvisor_exchange_rate_last_success_timestamp_seconds</c>.
    /// </summary>
    public const string LastSuccessInstrumentName = "pocketadvisor.exchange_rate.last_success.timestamp";

    /// <summary>
    /// The name of the tag that tells how an update ended.
    /// </summary>
    public const string OutcomeTagName = "outcome";

    /// <summary>
    /// The outcome of an update that stored the rates (or found nothing new to store).
    /// </summary>
    public const string SuccessOutcome = "success";

    /// <summary>
    /// The outcome of an update that failed, for any reason.
    /// </summary>
    public const string FailureOutcome = "failure";

    /// <summary>
    /// The tag of a successful update.
    /// </summary>
    private static readonly KeyValuePair<string, object?> SuccessTag = new(OutcomeTagName, SuccessOutcome);

    /// <summary>
    /// The tag of a failed update.
    /// </summary>
    private static readonly KeyValuePair<string, object?> FailureTag = new(OutcomeTagName, FailureOutcome);

    #endregion

    #region Fields

    /// <summary>
    /// The time of the last successful update in Unix seconds, or 0 if there was none since the start.
    /// </summary>
    private long _lastSuccessUnixSeconds;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeRateMetrics" /> class.
    /// </summary>
    /// <param name="meterFactory">The factory of the meter that owns the instruments.</param>
    /// <param name="timeProvider">The time provider that tells the time of a successful update.</param>
    /// <exception cref="ArgumentNullException">
    /// If any of the given parameters is <see langword="null" />.
    /// </exception>
    public ExchangeRateMetrics(IMeterFactory meterFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        TimeProvider = timeProvider;

        Meter meter = meterFactory.Create(TelemetryNames.MeterName);

        Updates = meter.CreateCounter<long>(
            UpdatesInstrumentName,
            unit: "{update}",
            description: "The number of finished exchange rate updates, by outcome."
        );

        meter.CreateObservableGauge(
            LastSuccessInstrumentName,
            ObserveLastSuccess,
            unit: "s",
            description: "The time of the last successful exchange rate update, in Unix seconds."
        );

        // Both outcomes are reported from the start, so "no failure yet" is a 0 and not a missing
        // series, which a query could not tell apart from a scrape that does not arrive.
        Updates.Add(0, SuccessTag);
        Updates.Add(0, FailureTag);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The time provider that tells the time of a successful update.
    /// </summary>
    private TimeProvider TimeProvider { get; }

    /// <summary>
    /// The counter of the finished updates.
    /// </summary>
    private Counter<long> Updates { get; }

    #endregion

    #region RecordSuccess

    /// <summary>
    /// Records that an update has finished successfully now.
    /// </summary>
    public void RecordSuccess()
    {
        Interlocked.Exchange(ref _lastSuccessUnixSeconds, TimeProvider.GetUtcNow().ToUnixTimeSeconds());
        Updates.Add(1, SuccessTag);
    }

    #endregion

    #region RecordFailure

    /// <summary>
    /// Records that an update has failed. The time of the last success does not change.
    /// </summary>
    public void RecordFailure()
    {
        Updates.Add(1, FailureTag);
    }

    #endregion

    #region ObserveLastSuccess

    /// <summary>
    /// Reports the time of the last successful update when the metrics are collected.
    /// </summary>
    /// <returns>
    /// The time of the last success, or no measurement at all before the first success,
    /// because a 0 would read as an update in 1970.
    /// </returns>
    private IEnumerable<Measurement<long>> ObserveLastSuccess()
    {
        long lastSuccess = Interlocked.Read(ref _lastSuccessUnixSeconds);

        if (lastSuccess == 0)
        {
            return [];
        }

        return [new(lastSuccess)];
    }

    #endregion
}
