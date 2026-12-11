namespace PocketAdvisor.Responses.ExchangeRates;

/// <summary>
/// The response model that represents the suggested exchange rate between two currencies.
/// </summary>
public sealed class ExchangeRateResponse
{
    /// <summary>
    /// The number of target currency units worth one unit of the source currency.
    /// </summary>
    public required decimal Rate { get; set; }

    /// <summary>
    /// The date of the stored rates the suggestion is derived from. It can be earlier than the requested date
    /// on weekends, bank holidays, and before the rates of the day are published.
    /// </summary>
    public required DateOnly Date { get; set; }
}
