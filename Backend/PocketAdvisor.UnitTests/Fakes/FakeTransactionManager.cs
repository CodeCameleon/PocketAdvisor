using PocketAdvisor.DbContexts.Interfaces;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// Mimics the behaviour of a transaction manager for testing purposes.
/// </summary>
internal sealed class FakeTransactionManager
    : ITransactionManager
{
    #region Fields

    /// <summary>
    /// The field containing whether a transaction is active.
    /// </summary>
    private bool _isActive;

    #endregion

    #region Properties

    /// <summary>
    /// The value indicating whether a transaction has been begun.
    /// </summary>
    public bool IsBegun { get; private set; }

    /// <summary>
    /// The value indicating whether the changes were saved inside the transaction before the commit.
    /// </summary>
    public bool IsSaved { get; private set; }

    /// <summary>
    /// The value indicating whether the transaction was committed.
    /// </summary>
    public bool IsCommitted { get; private set; }

    #endregion

    #region BeginTransactionAsync

    /// <inheritdoc />
    public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_isActive)
        {
            throw new InvalidOperationException("There is already an active transaction.");
        }

        _isActive = true;
        IsBegun = true;

        return Task.CompletedTask;
    }

    #endregion

    #region CommitTransactionAsync

    /// <inheritdoc />
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfNotActive();

        _isActive = false;
        IsCommitted = true;

        return Task.CompletedTask;
    }

    #endregion

    #region DisposeAsync

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        // The fake holds no resources, so there is nothing to release.
        return ValueTask.CompletedTask;
    }

    #endregion

    #region SaveChangesAsync

    /// <inheritdoc />
    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfNotActive();

        IsSaved = true;

        return Task.CompletedTask;
    }

    #endregion

    #region ThrowIfNotActive

    /// <summary>
    /// Only returns if there is an active transaction.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// If there is no active transaction.
    /// </exception>
    private void ThrowIfNotActive()
    {
        if (!_isActive)
        {
            throw new InvalidOperationException("There is no active transaction.");
        }
    }

    #endregion
}
