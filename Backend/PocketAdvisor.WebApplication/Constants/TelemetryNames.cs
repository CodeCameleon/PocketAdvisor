namespace PocketAdvisor.WebApplication.Constants;

/// <summary>
/// Represents the names under which the API publishes its telemetry.
/// </summary>
public static class TelemetryNames
{
    /// <summary>
    /// The name of the service in the telemetry (the <c>service.name</c> resource attribute).
    /// </summary>
    public const string ServiceName = "pocketadvisor-api";

    /// <summary>
    /// The name of the meter of the application's own metrics.
    /// </summary>
    public const string MeterName = "PocketAdvisor.WebApplication";
}
