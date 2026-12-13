using System.Diagnostics;

namespace PocketAdvisor.WebApplication.Middlewares;

/// <summary>
/// Represents the middleware that writes one structured log event for every finished request.
/// </summary>
public sealed partial class RequestLoggingMiddleware
{
    #region Constants

    /// <summary>
    /// The route logged for a request that matched no endpoint.
    /// </summary>
    public const string UnmatchedRoute = "(unmatched)";

    /// <summary>
    /// The path prefix of the health check endpoints. The probes call them every few seconds,
    /// so their requests are only logged at the Debug level.
    /// </summary>
    private const string HealthPathPrefix = "/health";

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestLoggingMiddleware" /> class.
    /// </summary>
    /// <param name="next">The next middleware delegate in the pipeline.</param>
    /// <param name="logger">The logger the request events are written to.</param>
    /// <exception cref="ArgumentNullException">
    /// If any of the given parameters is <see langword="null" />.
    /// </exception>
    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(logger);

        Logger = logger;
        Next = next;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The logger the request events are written to.
    /// </summary>
    private ILogger<RequestLoggingMiddleware> Logger { get; }

    /// <summary>
    /// The next middleware delegate in the pipeline.
    /// </summary>
    private RequestDelegate Next { get; }

    #endregion

    #region LogMessages

    /// <summary>
    /// Logs that a request has been completed.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="level">The level of the event.</param>
    /// <param name="method">The HTTP method of the request.</param>
    /// <param name="route">The route template of the matched endpoint.</param>
    /// <param name="statusCode">The status code of the response.</param>
    /// <param name="durationMs">The time the request took in the application, in milliseconds.</param>
    /// <param name="traceId">The W3C trace identifier of the request.</param>
    [LoggerMessage(EventId = 1, EventName = "HttpRequestCompleted",
        Message = "HTTP {Method} {Route} responded {StatusCode} in {DurationMs} ms. TraceId: {TraceId}")]
    private static partial void LogRequestCompleted(ILogger logger, LogLevel level, string method, string route,
        int statusCode, double durationMs, string traceId);

    #endregion

    #region InvokeAsync

    /// <summary>
    /// Invokes the middleware: runs the rest of the pipeline, then logs the result of the request.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        long startTimestamp = Stopwatch.GetTimestamp();

        await Next(context);

        string route = GetRoute(context);
        LogLevel level = route.StartsWith(HealthPathPrefix, StringComparison.Ordinal)
            ? LogLevel.Debug
            : LogLevel.Information;

        if (!Logger.IsEnabled(level))
        {
            return;
        }

        string method = context.Request.Method;
        int statusCode = context.Response.StatusCode;
        double durationMs = Math.Round(Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds, 1);
        string traceId = GetTraceId(context);

        LogRequestCompleted(Logger, level, method, route, statusCode, durationMs, traceId);
    }

    #endregion

    #region GetRoute

    /// <summary>
    /// Gets the route template of the endpoint the request was routed to.
    /// </summary>
    /// <param name="context">The HTTP context of the request.</param>
    /// <returns>The route template, or <see cref="UnmatchedRoute" /> if no endpoint matched.</returns>
    private static string GetRoute(HttpContext context)
    {
        if (context.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } routeTemplate })
        {
            return routeTemplate;
        }

        return UnmatchedRoute;
    }

    #endregion

    #region GetTraceId

    /// <summary>
    /// Gets the W3C trace identifier of the request.
    /// </summary>
    /// <param name="context">The HTTP context of the request.</param>
    /// <returns>
    /// The trace identifier of the current activity, or the request identifier of
    /// ASP.NET Core if there is no activity.
    /// </returns>
    private static string GetTraceId(HttpContext context)
    {
        Activity? activity = Activity.Current;

        if (activity is null)
        {
            return context.TraceIdentifier;
        }

        return activity.TraceId.ToHexString();
    }

    #endregion
}
