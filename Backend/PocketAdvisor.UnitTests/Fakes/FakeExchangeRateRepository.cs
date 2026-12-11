using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the exchange rate repository for unit testing purposes.
/// </summary>
internal sealed class FakeExchangeRateRepository
    : InMemoryRepository<ExchangeRate>, IExchangeRateRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(ExchangeRate entity)
    {
        // The key is composed of the base, the target and the date, which are always set by the caller.
    }

    #endregion
}
