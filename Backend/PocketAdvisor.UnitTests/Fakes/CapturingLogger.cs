using Microsoft.Extensions.Logging;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The replacement of the logger for unit testing purposes, which keeps every event written to it,
/// at every level, together with its structured values.
/// </summary>
/// <typeparam name="T">The category of the logger.</typeparam>
internal sealed class CapturingLogger<T>
    : ILogger<T>
{
    #region Properties

    /// <summary>
    /// The events written to the logger, in order.
    /// </summary>
    public List<CapturedLogEvent> Events { get; } = [];

    #endregion

    #region BeginScope

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    #endregion

    #region IsEnabled

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    #endregion

    #region Log

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        Dictionary<string, object?> properties = [];

        if (state is IReadOnlyList<KeyValuePair<string, object?>> values)
        {
            foreach (KeyValuePair<string, object?> value in values)
            {
                properties[value.Key] = value.Value;
            }
        }

        Events.Add(new(logLevel, eventId, formatter(state, exception), properties));
    }

    #endregion
}
