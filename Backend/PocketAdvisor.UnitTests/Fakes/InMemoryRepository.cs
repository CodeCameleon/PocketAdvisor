using System.Linq.Expressions;
using PocketAdvisor.Repositories.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// An in-memory replacement of the database repositories.
/// </summary>
/// <typeparam name="TEntity">The entity type that the repository manages.</typeparam>
internal abstract class InMemoryRepository<TEntity>
    : IBaseRepository<TEntity>
    where TEntity : class
{
    #region Fields

    /// <summary>
    /// The field containing the entities created through the repository, in the order of creation.
    /// </summary>
    private readonly List<TEntity> _created = [];

    /// <summary>
    /// The field containing the entities deleted through the repository, in the order of deletion.
    /// </summary>
    private readonly List<TEntity> _deleted = [];

    /// <summary>
    /// The field containing the entities currently stored in the repository.
    /// </summary>
    private readonly List<TEntity> _entities = [];

    /// <summary>
    /// The field containing the entities updated through the repository, in the order of the calls.
    /// </summary>
    private readonly List<TEntity> _updated = [];

    #endregion

    #region Properties

    /// <summary>
    /// The entities created through the repository, in the order of creation.
    /// </summary>
    public IReadOnlyList<TEntity> Created => _created;

    /// <summary>
    /// The entities deleted through the repository, in the order of deletion.
    /// </summary>
    public IReadOnlyList<TEntity> Deleted => _deleted;

    /// <summary>
    /// The entities currently stored in the repository.
    /// </summary>
    public IReadOnlyList<TEntity> Entities => _entities;

    /// <summary>
    /// The entities updated through the repository, in the order of the calls.
    /// </summary>
    public IReadOnlyList<TEntity> Updated => _updated;

    #endregion

    #region Seed

    /// <summary>
    /// Adds existing entities to the repository without recording them as created.
    /// </summary>
    /// <param name="entities">The entities that already exist before the test.</param>
    public void Seed(params TEntity[] entities)
    {
        _entities.AddRange(entities);
    }

    #endregion

    #region CreateAsync

    /// <inheritdoc />
    public Task CreateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        AssignKey(entity);
        _entities.Add(entity);
        _created.Add(entity);

        return Task.CompletedTask;
    }

    #endregion

    #region ExistsAsync

    /// <inheritdoc />
    public Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return Task.FromResult(Query().Any(predicate));
    }

    #endregion

    #region GetSingleOrDefaultAsync

    /// <inheritdoc />
    public Task<TEntity?> GetSingleOrDefaultAsync(Expression<Func<TEntity, bool>> predicate,
        bool asTracking = false, Func<IQueryable<TEntity>, IQueryable<TEntity>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return Task.FromResult(Query(includes).SingleOrDefault(predicate));
    }

    #endregion

    #region GetAllAsync

    /// <inheritdoc />
    public Task<IReadOnlyList<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>> predicate,
        bool asSplitQuery = false, Func<IQueryable<TEntity>, IQueryable<TEntity>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        IReadOnlyList<TEntity> entities = Query(includes).Where(predicate).ToList();

        return Task.FromResult(entities);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TResult>> GetAllAsync<TResult>(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(selector);

        IReadOnlyList<TResult> results = Query().Where(predicate).Select(selector).ToList();

        return Task.FromResult(results);
    }

    #endregion

    #region Update

    /// <inheritdoc />
    public void Update(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        _updated.Add(entity);
    }

    #endregion

    #region Delete

    /// <inheritdoc />
    public void Delete(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        _entities.Remove(entity);
        _deleted.Add(entity);
    }

    #endregion

    #region AssignKey

    /// <summary>
    /// Assigns the key that the database would generate when the entity is created.
    /// </summary>
    /// <param name="entity">The entity being created.</param>
    protected abstract void AssignKey(TEntity entity);

    #endregion

    #region Query

    /// <summary>
    /// Creates a queryable object for the entities in the repository, optionally including related entities.
    /// </summary>
    /// <param name="includes">The optional function to include related entities in the query.</param>
    /// <returns>The queryable object for the entities in the repository.</returns>
    private IQueryable<TEntity> Query(Func<IQueryable<TEntity>, IQueryable<TEntity>>? includes = null)
    {
        IQueryable<TEntity> query = _entities.AsQueryable();

        if (includes is not null)
        {
            query = includes(query);
        }

        return query;
    }

    #endregion
}
