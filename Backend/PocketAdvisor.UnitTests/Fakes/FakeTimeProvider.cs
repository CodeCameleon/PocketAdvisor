namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The replacement of the time provider for unit testing purposes, which always returns the same time.
/// </summary>
internal sealed class FakeTimeProvider
    : TimeProvider
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="FakeTimeProvider" /> class.
    /// </summary>
    /// <param name="utcNow">The time returned as the current time.</param>
    public FakeTimeProvider(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The time returned as the current time.
    /// </summary>
    private DateTimeOffset UtcNow { get; }

    #endregion

    #region GetUtcNow

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        return UtcNow;
    }

    #endregion
}
