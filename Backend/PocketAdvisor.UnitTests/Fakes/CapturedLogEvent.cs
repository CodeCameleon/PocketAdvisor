using Microsoft.Extensions.Logging;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// A log event written to a <see cref="CapturingLogger{T}" />.
/// </summary>
/// <param name="Level">The level of the event.</param>
/// <param name="EventId">The identifier of the event.</param>
/// <param name="Message">The formatted message of the event.</param>
/// <param name="Properties">The structured values of the event, by the names of the message template.</param>
internal sealed record CapturedLogEvent(LogLevel Level, EventId EventId, string Message,
    IReadOnlyDictionary<string, object?> Properties);
