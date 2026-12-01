using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the account repository for unit testing purposes.
/// </summary>
internal sealed class FakeAccountRepository
    : InMemoryRepository<Account>, IAccountRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(Account entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
