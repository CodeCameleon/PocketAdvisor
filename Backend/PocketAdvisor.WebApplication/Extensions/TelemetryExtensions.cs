using System.Reflection;
using Microsoft.AspNetCore.Http.Features;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using PocketAdvisor.WebApplication.Constants;
using PocketAdvisor.WebApplication.Telemetry;

namespace PocketAdvisor.WebApplication.Extensions;

/// <summary>
/// The extension methods for the metrics of the application.
/// </summary>
public static class TelemetryExtensions
{
    #region Constants

    /// <summary>
    /// The path of the scrape endpoint on the metrics port.
    /// </summary>
    private const string MetricsPath = "/metrics";

    /// <summary>
    /// The meters whose instruments are exported. Each one answers a question of the
    /// dashboards (see Documentation/OBSERVABILITY.md), the rest of the meters are not collected.
    /// </summary>
    private static readonly string[] MeterNames =
    [
        // http.server.request.duration and http.server.active_requests: the rate, the errors and the
        // duration of the requests, by route template, and the requests in flight.
        "Microsoft.AspNetCore.Hosting",
        // kestrel.active_connections and kestrel.queued_connections: the connections of the server.
        "Microsoft.AspNetCore.Server.Kestrel",
        // aspnetcore.rate_limiting.requests: the requests the rate limiter let through or rejected.
        "Microsoft.AspNetCore.RateLimiting",
        // http.client.request.duration: the calls to the dependencies (Frankfurter and Resend APIs).
        "System.Net.Http",
        // dotnet.process.cpu.time, dotnet.process.memory.working_set, dotnet.gc.* and
        // dotnet.thread_pool.*: the utilization and the saturation of the process.
        "System.Runtime",
        // The application's own metrics, such as those of the exchange rate worker.
        TelemetryNames.MeterName
    ];

    #endregion

    #region AddPocketAdvisorTelemetry

    /// <summary>
    /// Adds the metrics of the application and their Prometheus exporter to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    public static void AddPocketAdvisorTelemetry(this IServiceCollection services)
    {
        services.AddSingleton<ExchangeRateMetrics>();

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(
                serviceName: TelemetryNames.ServiceName,
                serviceVersion: GetServiceVersion()
            ))
            .WithMetrics(metrics => metrics
                .AddMeter(MeterNames)
                .AddPrometheusExporter()
            );
    }

    #endregion

    #region UsePocketAdvisorMetricsEndpoint

    /// <summary>
    /// Adds the Prometheus scrape endpoint on the metrics port to the request pipeline.
    /// </summary>
    /// <param name="application">The application builder.</param>
    /// <param name="metricsPort">The port that serves the metrics.</param>
    public static void UsePocketAdvisorMetricsEndpoint(this IApplicationBuilder application, int metricsPort)
    {
        application.MapWhen(
            context => context.Connection.LocalPort == metricsPort,
            metricsApplication =>
            {
                metricsApplication.Use(DisableHttpMetrics);
                metricsApplication.UseOpenTelemetryPrometheusScrapingEndpoint(
                    context => context.Request.Path == MetricsPath
                );
                metricsApplication.Run(RespondNotFound);
            }
        );
    }

    #endregion

    #region DisableHttpMetrics

    /// <summary>
    /// Leaves the current request out of the HTTP metrics of ASP.NET Core.
    /// </summary>
    /// <param name="context">The HTTP context of the request.</param>
    /// <param name="next">The next middleware delegate in the pipeline.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static Task DisableHttpMetrics(HttpContext context, RequestDelegate next)
    {
        IHttpMetricsTagsFeature? metricsTagsFeature = context.Features.Get<IHttpMetricsTagsFeature>();

        metricsTagsFeature?.MetricsDisabled = true;

        return next(context);
    }

    #endregion

    #region RespondNotFound

    /// <summary>
    /// Answers a request to the metrics port that is not a scrape with 404.
    /// </summary>
    /// <param name="context">The HTTP context of the request.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static Task RespondNotFound(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;

        return Task.CompletedTask;
    }

    #endregion

    #region GetServiceVersion

    /// <summary>
    /// Gets the version of the application, which the image build sets from <c>APP_VERSION</c>.
    /// </summary>
    /// <returns>The informational version of the assembly, or <see langword="null" /> if it has none.</returns>
    private static string? GetServiceVersion()
    {
        AssemblyInformationalVersionAttribute? attribute = typeof(TelemetryExtensions).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>();

        return attribute?.InformationalVersion;
    }

    #endregion
}
