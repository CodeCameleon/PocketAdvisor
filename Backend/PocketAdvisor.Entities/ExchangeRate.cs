using Microsoft.EntityFrameworkCore;
using PocketAdvisor.Enums;

namespace PocketAdvisor.Entities;

/// <summary>
/// The database entity representing a daily exchange rate in the system.
/// </summary>
public class ExchangeRate
{
    /// <summary>
    /// The currency code of the base currency.
    /// </summary>
    public required ECurrencyCode Base { get; set; }

    /// <summary>
    /// The currency code of the target currency.
    /// </summary>
    public required ECurrencyCode Target { get; set; }

    /// <summary>
    /// The date on which the exchange rate was published.
    /// </summary>
    public required DateOnly Date { get; set; }

    /// <summary>
    /// The number of target currency units worth one unit of the base currency.
    /// </summary>
    [Precision(18, 6)]
    public required decimal Rate { get; set; }
}
