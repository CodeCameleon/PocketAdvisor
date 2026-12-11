using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Services.Clients.Implementations;
using PocketAdvisor.UnitTests.Fakes;

namespace PocketAdvisor.UnitTests.Clients;

[TestFixture]
public sealed class FrankfurterExchangeRateClientTests
{
    private const string TimeSeriesBody = """
        {
          "amount": 1.0,
          "base": "EUR",
          "start_date": "2026-12-07",
          "end_date": "2026-12-08",
          "rates": {
            "2026-12-07": { "HUF": 385.12, "USD": 1.0815 },
            "2026-12-08": { "HUF": 386.4, "USD": 1.079 }
          }
        }
        """;

    private static readonly DateOnly From = new(2026, 12, 7);

    private FakeHttpMessageHandler _handler = null!;

    private HttpClient _httpClient = null!;

    private FrankfurterExchangeRateClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _handler = new();
        _httpClient = new(_handler)
        {
            BaseAddress = new("http://exchange-rates.test/v1/")
        };
        _client = new(NullLogger<FrankfurterExchangeRateClient>.Instance, _httpClient);
    }

    [TearDown]
    public void TearDown()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Test]
    public async Task TheOpenEndedTimeSeriesOfTheBaseCurrencyIsRequested()
    {
        _handler.Body = TimeSeriesBody;

        await _client.GetExchangeRatesAsync(ECurrencyCode.Eur, From);

        Assert.That(
            _handler.RequestUris.Single(),
            Is.EqualTo(new Uri("http://exchange-rates.test/v1/2026-12-07..?base=EUR"))
        );
    }

    [Test]
    public async Task EveryRateOfEveryDayIsReturned()
    {
        _handler.Body = TimeSeriesBody;

        IReadOnlyList<ExchangeRate> rates = await _client.GetExchangeRatesAsync(ECurrencyCode.Eur, From);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rates, Has.Count.EqualTo(4));
            Assert.That(
                rates.Select(r => r.Base),
                Is.All.EqualTo(ECurrencyCode.Eur)
            );

            ExchangeRate huf = rates.Single(r =>
                r.Target == ECurrencyCode.Huf &&
                r.Date == new DateOnly(2026, 12, 8)
            );
            Assert.That(huf.Rate, Is.EqualTo(386.4m));
        }
    }

    [Test]
    public async Task CurrenciesThatAreNotSupportedAreSkipped()
    {
        _handler.Body = """
            { "base": "EUR", "rates": { "2026-12-07": { "HUF": 385.12, "XAU": 0.0004, "123": 1.5 } } }
            """;

        IReadOnlyList<ExchangeRate> rates = await _client.GetExchangeRatesAsync(ECurrencyCode.Eur, From);

        Assert.That(rates.Single().Target, Is.EqualTo(ECurrencyCode.Huf));
    }

    [Test]
    public void AnUnsuccessfulResponseThrows()
    {
        _handler.StatusCode = HttpStatusCode.ServiceUnavailable;

        Assert.ThrowsAsync<HttpRequestException>(() => _client.GetExchangeRatesAsync(ECurrencyCode.Eur, From));
    }

    [TestCase("not json")]
    [TestCase("""{ "base": "USD", "rates": {} }""")]
    [TestCase("""{ "base": "EUR" }""")]
    [TestCase("""{ "base": "EUR", "rates": { "yesterday": { "HUF": 385.12 } } }""")]
    [TestCase("""{ "base": "EUR", "rates": { "2026-12-07": { "HUF": -1 } } }""")]
    [TestCase("""{ "base": "EUR", "rates": { "2026-12-07": { "HUF": "385.12" } } }""")]
    public void AResponseInAnUnexpectedFormatThrows(string body)
    {
        _handler.Body = body;

        Assert.ThrowsAsync<InvalidDataException>(() => _client.GetExchangeRatesAsync(ECurrencyCode.Eur, From));
    }
}
