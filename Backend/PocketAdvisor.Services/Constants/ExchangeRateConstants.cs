using PocketAdvisor.Enums;

namespace PocketAdvisor.Services.Constants;

/// <summary>
/// Represents the constants used for storing and applying the exchange rates.
/// </summary>
public static class ExchangeRateConstants
{
    /// <summary>
    /// The base currency of the stored exchange rates.<br />
    /// The reference rates of the European Central Bank are published against the euro,
    /// so the rate between any two other currencies is derived from their euro rates.
    /// </summary>
    public const ECurrencyCode BaseCurrency = ECurrencyCode.Eur;

    /// <summary>
    /// The number of decimal places of the exchange rate stored on a cross-currency transfer.
    /// </summary>
    public const int TransferRateDecimals = 10;

    /// <summary>
    /// The number of decimal places a converted amount is rounded to.
    /// </summary>
    public const int AmountDecimals = 2;
}
