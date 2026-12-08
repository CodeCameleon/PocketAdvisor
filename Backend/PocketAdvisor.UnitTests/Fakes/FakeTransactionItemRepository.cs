using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the transaction item repository for unit testing purposes.
/// </summary>
internal sealed class FakeTransactionItemRepository
    : InMemoryRepository<TransactionItem>, ITransactionItemRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(TransactionItem entity)
    {
        // The key is composite and set by the service.
    }

    #endregion
}
