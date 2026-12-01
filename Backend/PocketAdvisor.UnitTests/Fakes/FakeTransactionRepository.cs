using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the transaction repository for unit testing purposes.
/// </summary>
internal sealed class FakeTransactionRepository
    : InMemoryRepository<Transaction>, ITransactionRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(Transaction entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
