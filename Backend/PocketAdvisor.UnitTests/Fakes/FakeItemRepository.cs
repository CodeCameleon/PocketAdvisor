using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the item repository for unit testing purposes.
/// </summary>
internal sealed class FakeItemRepository
    : InMemoryRepository<Item>, IItemRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(Item entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
