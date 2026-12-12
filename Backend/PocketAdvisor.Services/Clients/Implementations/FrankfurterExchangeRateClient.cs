using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Enums.Extensions;
using PocketAdvisor.Services.Clients.Interfaces;

namespace PocketAdvisor.Services.Clients.Implementations;

/// <summary>
/// Represents the client implementation for fetching the exchange rates of the European
/// Central Bank through the time series endpoint of the Frankfurter API.
/// </summary>
public sealed partial class FrankfurterExchangeRateClient
    : IExchangeRateClient
{
    #region Constants

    /// <summary>
    /// The format of the dates in the requests and responses of the API.
    /// </summary>
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>
    /// The name of the property containing the base currency in the response.
    /// </summary>
    private const string BaseProperty = "base";

    /// <summary>
    /// The name of the property containing the rates by date in the response.
    /// </summary>
    private const string RatesProperty = "rates";

    /// <summary>
    /// The template of the relative URL of the open-ended time series request,
    /// parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat TimeSeriesPathTemplate = CompositeFormat.Parse("{0}..?base={1}");

    /// <summary>
    /// The message template used when the response is not in the expected format,
    /// parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat InvalidResponseMessageTemplate = CompositeFormat.Parse(
        "The exchange rate API returned an unexpected response: {0}"
    );

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="FrankfurterExchangeRateClient" /> class.
    /// </summary>
    /// <param name="logger">The logger for the class.</param>
    /// <param name="httpClient">
    /// The HTTP client configured with the base address and the timeout of the API.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// If any of the given parameters is <see langword="null" />.
    /// </exception>
    public FrankfurterExchangeRateClient(ILogger<FrankfurterExchangeRateClient> logger, HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpClient);

        Logger = logger;
        HttpClient = httpClient;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The logger for the class.
    /// </summary>
    private ILogger<FrankfurterExchangeRateClient> Logger { get; }

    /// <summary>
    /// The HTTP client configured with the base address and the timeout of the API.
    /// </summary>
    private HttpClient HttpClient { get; }

    #endregion

    #region LogMessages

    /// <summary>
    /// Logs that the exchange rates are being fetched.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="baseCurrency">The ISO code of the base currency.</param>
    /// <param name="from">The first date whose exchange rates are fetched.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "Fetching the {BaseCurrency} exchange rates from {From}...")]
    private static partial void LogFetchingExchangeRates(ILogger logger, string baseCurrency, DateOnly from);

    /// <summary>
    /// Logs the number of fetched exchange rates.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="count">The number of fetched exchange rates.</param>
    /// <param name="skipped">The number of rates skipped because their currency is not supported.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information,
        Message = "Fetched {Count} exchange rates, skipped {Skipped} of unsupported currencies.")]
    private static partial void LogExchangeRatesFetched(ILogger logger, int count, int skipped);

    #endregion

    #region CreateInvalidResponseMessage

    /// <summary>
    /// Creates the message of the exception thrown when the response is not in the expected format.
    /// </summary>
    /// <param name="reason">The reason why the response is invalid.</param>
    /// <returns>The message of the exception.</returns>
    private static string CreateInvalidResponseMessage(string reason)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            InvalidResponseMessageTemplate,
            reason
        );
    }

    #endregion

    #region GetExchangeRatesAsync

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesAsync(ECurrencyCode baseCurrency,
        DateOnly from, CancellationToken cancellationToken = default)
    {
        string isoCode = baseCurrency.GetIsoCode();

        LogFetchingExchangeRates(Logger, isoCode, from);

        string path = string.Format(
            CultureInfo.InvariantCulture,
            TimeSeriesPathTemplate,
            from.ToString(DateFormat, CultureInfo.InvariantCulture),
            isoCode
        );

        using HttpResponseMessage response = await HttpClient.GetAsync(
            new Uri(path, UriKind.Relative), cancellationToken
        );
        response.EnsureSuccessStatusCode();

        await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                CreateInvalidResponseMessage("the body is not valid JSON."),
                exception
            );
        }

        using (document)
        {
            return ParseExchangeRates(document.RootElement, baseCurrency, isoCode);
        }
    }

    #endregion

    #region ParseExchangeRates

    /// <summary>
    /// Parses the exchange rates from the root element of a time series response.
    /// </summary>
    /// <param name="root">The root element of the response.</param>
    /// <param name="baseCurrency">The requested base currency.</param>
    /// <param name="isoCode">The ISO code of the requested base currency.</param>
    /// <returns>The parsed exchange rates.</returns>
    /// <exception cref="InvalidDataException">
    /// If the response is not in the expected format.
    /// </exception>
    private ReadOnlyCollection<ExchangeRate> ParseExchangeRates(JsonElement root, ECurrencyCode baseCurrency,
        string isoCode)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(BaseProperty, out JsonElement baseElement) ||
            baseElement.ValueKind != JsonValueKind.String ||
            !string.Equals(baseElement.GetString(), isoCode, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                CreateInvalidResponseMessage("the base currency does not match.")
            );
        }

        if (!root.TryGetProperty(RatesProperty, out JsonElement ratesElement) ||
            ratesElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(
                CreateInvalidResponseMessage("the rates are missing.")
            );
        }

        List<ExchangeRate> exchangeRates = [];
        int skipped = 0;

        foreach (JsonProperty day in ratesElement.EnumerateObject())
        {
            if (!DateOnly.TryParseExact(day.Name, DateFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateOnly date) ||
                day.Value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(
                    CreateInvalidResponseMessage("a date entry is invalid.")
                );
            }

            foreach (JsonProperty quote in day.Value.EnumerateObject())
            {
                if (!quote.Name.TryParseCurrencyCode(out ECurrencyCode target) || target == baseCurrency)
                {
                    skipped++;
                    continue;
                }

                if (quote.Value.ValueKind != JsonValueKind.Number ||
                    !quote.Value.TryGetDecimal(out decimal rate) || rate <= 0)
                {
                    throw new InvalidDataException(
                        CreateInvalidResponseMessage("a rate is not a positive number.")
                    );
                }

                exchangeRates.Add(new()
                {
                    Base = baseCurrency,
                    Target = target,
                    Date = date,
                    Rate = rate
                });
            }
        }

        LogExchangeRatesFetched(Logger, exchangeRates.Count, skipped);

        return exchangeRates.AsReadOnly();
    }

    #endregion
}
