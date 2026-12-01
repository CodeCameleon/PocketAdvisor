using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the token repository for unit testing purposes.
/// </summary>
internal sealed class FakeTokenRepository
    : InMemoryRepository<Token>, ITokenRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(Token entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
