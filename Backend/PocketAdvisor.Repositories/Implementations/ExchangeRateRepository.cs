using Microsoft.Extensions.Logging;
using PocketAdvisor.DbContexts;
using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.Repositories.Implementations;

/// <summary>
/// Represents the repository implementation for performing operations on the <see cref="ExchangeRate" /> entities.
/// </summary>
public sealed class ExchangeRateRepository
    : BaseRepository<ExchangeRate, ExchangeRateRepository>, IExchangeRateRepository
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeRateRepository" /> class.
    /// </summary>
    /// <param name="logger">The logger for the class.</param>
    /// <param name="context">The database context instance.</param>
    public ExchangeRateRepository(ILogger<ExchangeRateRepository> logger, PocketAdvisorDbContext context)
        : base(logger, context, c => c.ExchangeRates)
    {

    }

    #endregion
}
