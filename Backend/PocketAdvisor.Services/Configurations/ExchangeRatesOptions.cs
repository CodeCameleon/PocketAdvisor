using System.ComponentModel.DataAnnotations;

namespace PocketAdvisor.Services.Configurations;

/// <summary>
/// Represents the exchange rate-related settings bound from configuration.
/// </summary>
public sealed class ExchangeRatesOptions
    : IBaseOptions
{
    /// <inheritdoc />
    public static string SectionName => "ExchangeRates";

    /// <summary>
    /// The base URL of the Frankfurter API.
    /// </summary>
    [Required]
    [Url]
    public required string ApiUrl { get; init; }

    /// <summary>
    /// The number of past days whose exchange rates are fetched and stored on every update.
    /// </summary>
    [Range(1, 366)]
    public required int BackfillDays { get; init; }

    /// <summary>
    /// The maximum age in days of the newest stored exchange rate that is still accepted.
    /// </summary>
    [Range(1, 31)]
    public required int MaxRateAgeDays { get; init; }

    /// <summary>
    /// The number of hours between two updates of the exchange rates.
    /// </summary>
    [Range(1, 168)]
    public required int RefreshIntervalHours { get; init; }

    /// <summary>
    /// The maximum time in seconds a single request to the exchange rate API may take.
    /// </summary>
    [Range(1, 300)]
    public required int TimeoutSeconds { get; init; }
}
