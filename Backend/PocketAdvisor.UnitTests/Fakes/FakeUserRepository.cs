using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the user repository for unit testing purposes.
/// </summary>
internal sealed class FakeUserRepository
    : InMemoryRepository<User>, IUserRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(User entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
