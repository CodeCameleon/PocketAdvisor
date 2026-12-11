using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Responses.ExchangeRates;
using PocketAdvisor.Services.Configurations;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class ExchangeRateServiceTests
{
    private const int BackfillDays = 30;

    private static readonly DateOnly Today = new(2026, 12, 10);

    private FakeExchangeRateClient _client = null!;

    private FakeExchangeRateRepository _exchangeRates = null!;

    private FakeTransactionManager _transactionManager = null!;

    private ExchangeRateService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _client = new();
        _exchangeRates = new();
        _transactionManager = new();
        _service = new(
            NullLogger<ExchangeRateService>.Instance,
            _transactionManager,
            new FakeTimeProvider(new(2026, 12, 10, 15, 30, 0, TimeSpan.Zero)),
            Options.Create(new ExchangeRatesOptions
            {
                ApiUrl = "http://exchange-rates.test/v1/",
                BackfillDays = BackfillDays,
                MaxRateAgeDays = 7,
                RefreshIntervalHours = 6,
                TimeoutSeconds = 30
            }),
            _client,
            _exchangeRates
        );
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
    }

    /// <summary>
    /// Creates a new euro-based exchange rate.
    /// </summary>
    /// <param name="target">The target currency.</param>
    /// <param name="date">The date of the rate.</param>
    /// <param name="rate">The number of target currency units worth one euro.</param>
    /// <returns>The new exchange rate.</returns>
    private static ExchangeRate EuroRate(ECurrencyCode target, DateOnly date, decimal rate)
    {
        return new()
        {
            Base = ECurrencyCode.Eur,
            Target = target,
            Date = date,
            Rate = rate
        };
    }

    [Test]
    public async Task TheRatesOfTheBackfillPeriodAreRequestedInEuro()
    {
        await _service.UpdateExchangeRatesAsync();

        (ECurrencyCode baseCurrency, DateOnly from) = _client.Requests.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(baseCurrency, Is.EqualTo(ECurrencyCode.Eur));
            Assert.That(from, Is.EqualTo(Today.AddDays(-BackfillDays)));
        }
    }

    [Test]
    public async Task TheFetchedRatesAreStoredInOneTransaction()
    {
        _client.Rates.AddRange([
            EuroRate(ECurrencyCode.Huf, Today.AddDays(-1), 385.12m),
            EuroRate(ECurrencyCode.Usd, Today.AddDays(-1), 1.0815m),
            EuroRate(ECurrencyCode.Huf, Today, 386.4m)
        ]);

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.IsSuccess(result);
        int stored = result.Value;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored, Is.EqualTo(3));
            Assert.That(_exchangeRates.Created, Has.Count.EqualTo(3));
            Assert.That(
                _exchangeRates.Created.Single(er => er.Target == ECurrencyCode.Huf && er.Date == Today).Rate,
                Is.EqualTo(386.4m)
            );
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AlreadyStoredRatesAreNotStoredAgain()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today.AddDays(-1), 385.12m));
        _client.Rates.AddRange([
            EuroRate(ECurrencyCode.Huf, Today.AddDays(-1), 385.12m),
            EuroRate(ECurrencyCode.Huf, Today, 386.4m)
        ]);

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.IsSuccess(result);
        int stored = result.Value;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored, Is.EqualTo(1));
            Assert.That(_exchangeRates.Created.Single().Date, Is.EqualTo(Today));
        }
    }

    [Test]
    public async Task NothingIsWrittenWhenEveryRateIsAlreadyStored()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today, 386.4m));
        _client.Rates.Add(EuroRate(ECurrencyCode.Huf, Today, 386.4m));

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.IsSuccess(result);
        int stored = result.Value;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored, Is.Zero);
            Assert.That(_exchangeRates.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task DuplicateRatesOfTheResponseAreStoredOnce()
    {
        _client.Rates.AddRange([
            EuroRate(ECurrencyCode.Huf, Today, 386.4m),
            EuroRate(ECurrencyCode.Huf, Today, 386.4m)
        ]);

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.IsSuccess(result);
        int stored = result.Value;

        Assert.That(stored, Is.EqualTo(1));
    }

    [Test]
    public async Task RatesOfAnotherBaseOrOfAFutureDateAreIgnored()
    {
        _client.Rates.AddRange([
            new()
            {
                Base = ECurrencyCode.Usd,
                Target = ECurrencyCode.Huf,
                Date = Today,
                Rate = 357.3m
            },
            EuroRate(ECurrencyCode.Huf, Today.AddDays(1), 386.4m)
        ]);

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.IsSuccess(result);
        int stored = result.Value;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored, Is.Zero);
            Assert.That(_exchangeRates.Created, Is.Empty);
        }
    }

    /// <summary>
    /// The failures of the external source that are reported as a failed result.
    /// </summary>
    private static IEnumerable<TestCaseData> ExternalSourceFailures()
    {
        yield return new TestCaseData(new HttpRequestException("Service unavailable"))
            .SetName("AnUnreachableSourceIsReportedAsAFailedResult");
        yield return new TestCaseData(new InvalidDataException("Unexpected response"))
            .SetName("AnInvalidResponseIsReportedAsAFailedResult");
        yield return new TestCaseData(new TaskCanceledException("Timeout"))
            .SetName("ATimeoutIsReportedAsAFailedResult");
    }

    [TestCaseSource(nameof(ExternalSourceFailures))]
    public async Task AFailureOfTheExternalSourceIsReportedWithoutWritingToTheDatabase(Exception exception)
    {
        _client.Exception = exception;

        Result<int> result = await _service.UpdateExchangeRatesAsync();

        ResultAssert.HasGeneralError(result, Messages.Service("ExchangeRatesUnavailable"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_exchangeRates.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public void ACancellationRequestedByTheCallerIsNotReportedAsAFailure()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        _client.Exception = new TaskCanceledException("Cancelled", null, cancellation.Token);

        Assert.ThrowsAsync<TaskCanceledException>(() => _service.UpdateExchangeRatesAsync(cancellation.Token));
    }

    [Test]
    public void AnUnexpectedExceptionOfTheClientIsNotHidden()
    {
        _client.Exception = new InvalidOperationException("Bug");

        Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateExchangeRatesAsync());
    }

    [Test]
    public async Task TheSuggestionUsesTheRateOfTheRequestedDate()
    {
        DateOnly wednesday = Today.AddDays(-1);
        _exchangeRates.Seed(
            EuroRate(ECurrencyCode.Huf, wednesday.AddDays(-1), 390m),
            EuroRate(ECurrencyCode.Huf, wednesday, 400m),
            EuroRate(ECurrencyCode.Huf, Today, 410m)
        );

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Eur,
            wednesday
        );

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Value.Rate, Is.EqualTo(0.0025m));
            Assert.That(result.Value.Date, Is.EqualTo(wednesday));
        }
    }

    [Test]
    public async Task FromTheBaseCurrencyTheStoredRateIsSuggestedDirectly()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today, 400m));

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Eur,
            ECurrencyCode.Huf,
            Today
        );

        ResultAssert.IsSuccess(result);
        Assert.That(result.Value.Rate, Is.EqualTo(400m));
    }

    [Test]
    public async Task OnAWeekendTheRateOfTheLastBankingDayIsSuggested()
    {
        DateOnly friday = new(2026, 12, 4);
        _exchangeRates.Seed(
            EuroRate(ECurrencyCode.Huf, friday, 400m),
            EuroRate(ECurrencyCode.Usd, friday, 1.25m)
        );

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Usd,
            friday.AddDays(2)
        );

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Value.Rate, Is.EqualTo(0.003125m));
            Assert.That(result.Value.Date, Is.EqualTo(friday));
        }
    }

    [Test]
    public async Task TheCrossRateComesFromTheNearestDayThatHasBothCurrencies()
    {
        _exchangeRates.Seed(
            EuroRate(ECurrencyCode.Huf, Today.AddDays(-1), 395m),
            EuroRate(ECurrencyCode.Usd, Today.AddDays(-1), 1.25m),
            EuroRate(ECurrencyCode.Huf, Today, 400m)
        );

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Usd,
            Today
        );

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            // 1.25 / 395 = 0.00316455696..., rounded to ten decimal places.
            Assert.That(result.Value.Rate, Is.EqualTo(0.0031645570m));
            Assert.That(result.Value.Date, Is.EqualTo(Today.AddDays(-1)));
        }
    }

    [Test]
    public async Task ARateAsOldAsTheAcceptedMaximumIsStillSuggested()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today.AddDays(-7), 400m));

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Eur,
            Today
        );

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task NothingIsSuggestedWhenTheNewestRateIsTooOld()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today.AddDays(-8), 400m));

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Eur,
            Today
        );

        ResultAssert.IsNotFound(result);
    }

    [Test]
    public async Task ARatePublishedAfterTheRequestedDateIsNotSuggested()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today, 400m));

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Eur,
            Today.AddDays(-1)
        );

        ResultAssert.IsNotFound(result);
    }

    [Test]
    public async Task NothingIsSuggestedForACurrencyWithoutStoredRates()
    {
        _exchangeRates.Seed(EuroRate(ECurrencyCode.Huf, Today, 400m));

        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Jpy,
            Today
        );

        ResultAssert.IsNotFound(result);
    }

    [Test]
    public async Task TheSameCurrencyIsWorthExactlyOneUnit()
    {
        Result<ExchangeRateResponse> result = await _service.GetExchangeRateAsync(
            ECurrencyCode.Huf,
            ECurrencyCode.Huf,
            Today
        );

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Value.Rate, Is.EqualTo(1m));
            Assert.That(result.Value.Date, Is.EqualTo(Today));
        }
    }
}
