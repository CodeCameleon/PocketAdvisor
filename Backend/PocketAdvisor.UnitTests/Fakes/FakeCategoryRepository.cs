using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The in-memory replacement of the category repository for unit testing purposes.
/// </summary>
internal sealed class FakeCategoryRepository
    : InMemoryRepository<Category>, ICategoryRepository
{
    #region AssignKey

    /// <inheritdoc />
    protected override void AssignKey(Category entity)
    {
        if (entity.Id == Guid.Empty)
        {
            entity.Id = Guid.NewGuid();
        }
    }

    #endregion
}
