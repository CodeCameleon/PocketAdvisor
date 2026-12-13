using System.Diagnostics.Metrics;
using NUnit.Framework;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.WebApplication.Telemetry;

namespace PocketAdvisor.UnitTests.Telemetry;

[TestFixture]
public sealed class ExchangeRateMetricsTests
{
    private static readonly DateTimeOffset Now = new(
        2026, 12, 13, 10, 30, 0, TimeSpan.Zero
    );

    /// <summary>
    /// Creates the meters of the tests, marked with itself as their scope,
    /// so the listener only sees the instruments of the current test.
    /// </summary>
    private sealed class TestMeterFactory
        : IMeterFactory
    {
        private readonly List<Meter> _meters = [];

        public Meter Create(MeterOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            Meter meter = new(options.Name, options.Version, options.Tags, this);
            _meters.Add(meter);

            return meter;
        }

        public void Dispose()
        {
            foreach (Meter meter in _meters)
            {
                meter.Dispose();
            }
        }
    }

    /// <summary>
    /// Records every measurement of the instruments created by the given factory.
    /// </summary>
    private sealed class MeasurementRecorder
        : IDisposable
    {
        private readonly MeterListener _listener = new();

        public MeasurementRecorder(IMeterFactory meterFactory)
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, meterFactory))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                string? outcome = null;

                foreach (KeyValuePair<string, object?> tag in tags)
                {
                    if (tag.Key == ExchangeRateMetrics.OutcomeTagName)
                    {
                        outcome = tag.Value as string;
                    }
                }

                Measurements.Add((instrument.Name, value, outcome));
            });
            _listener.Start();
        }

        /// <summary>
        /// The recorded measurements: the name of the instrument, the value, and the value of the
        /// outcome tag, or <see langword="null" /> if it has none.
        /// </summary>
        public List<(string Instrument, long Value, string? Outcome)> Measurements { get; } = [];

        /// <summary>
        /// Collects the observable instruments, as an export does.
        /// </summary>
        public void Collect()
        {
            _listener.RecordObservableInstruments();
        }

        public void Dispose()
        {
            _listener.Dispose();
        }
    }

    /// <summary>
    /// Creates the expected form of a recorded measurement, with the exact types of the recorder,
    /// so a literal 1 is compared as a <see langword="long" />.
    /// </summary>
    /// <param name="instrument">The name of the instrument.</param>
    /// <param name="value">The measured value.</param>
    /// <param name="outcome">The value of the outcome tag, or <see langword="null" /> if it has none.</param>
    /// <returns>The expected measurement.</returns>
    private static (string Instrument, long Value, string? Outcome) Measurement(string instrument, long value,
        string? outcome = null)
    {
        return (instrument, value, outcome);
    }

    [Test]
    public void BothOutcomesAreReportedAsZeroBeforeTheFirstUpdate()
    {
        using TestMeterFactory meterFactory = new();
        using MeasurementRecorder recorder = new(meterFactory);

        _ = new ExchangeRateMetrics(meterFactory, new FakeTimeProvider(Now));

        Assert.That(recorder.Measurements, Is.EquivalentTo([
            Measurement(ExchangeRateMetrics.UpdatesInstrumentName, 0, ExchangeRateMetrics.SuccessOutcome),
            Measurement(ExchangeRateMetrics.UpdatesInstrumentName, 0, ExchangeRateMetrics.FailureOutcome)
        ]));
    }

    [Test]
    public void BeforeTheFirstSuccessTheTimeOfTheLastSuccessIsNotReported()
    {
        using TestMeterFactory meterFactory = new();
        using MeasurementRecorder recorder = new(meterFactory);
        ExchangeRateMetrics metrics = new(meterFactory, new FakeTimeProvider(Now));

        metrics.RecordFailure();
        recorder.Collect();

        Assert.That(
            recorder.Measurements.Select(m => m.Instrument),
            Has.No.Member(ExchangeRateMetrics.LastSuccessInstrumentName)
        );
    }

    [Test]
    public void ASuccessIsCountedAndSetsTheTimeOfTheLastSuccess()
    {
        using TestMeterFactory meterFactory = new();
        using MeasurementRecorder recorder = new(meterFactory);
        ExchangeRateMetrics metrics = new(meterFactory, new FakeTimeProvider(Now));

        metrics.RecordSuccess();
        recorder.Collect();

        Assert.That(recorder.Measurements, Is.SupersetOf([
            Measurement(ExchangeRateMetrics.UpdatesInstrumentName, 1, ExchangeRateMetrics.SuccessOutcome),
            Measurement(ExchangeRateMetrics.LastSuccessInstrumentName, Now.ToUnixTimeSeconds())
        ]));
    }

    [Test]
    public void AFailureIsCountedAndKeepsTheTimeOfTheLastSuccess()
    {
        using TestMeterFactory meterFactory = new();
        using MeasurementRecorder recorder = new(meterFactory);
        ExchangeRateMetrics metrics = new(meterFactory, new FakeTimeProvider(Now));

        metrics.RecordSuccess();
        metrics.RecordFailure();
        recorder.Collect();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                recorder.Measurements,
                Has.Member(Measurement(
                    ExchangeRateMetrics.UpdatesInstrumentName,
                    1,
                    ExchangeRateMetrics.FailureOutcome
                ))
            );
            Assert.That(
                recorder.Measurements.Where(m =>
                    m.Instrument == ExchangeRateMetrics.LastSuccessInstrumentName
                ),
                Is.EqualTo([
                    Measurement(ExchangeRateMetrics.LastSuccessInstrumentName, Now.ToUnixTimeSeconds())
                ])
            );
        }
    }
}
