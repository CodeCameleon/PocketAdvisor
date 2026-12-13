using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.WebApplication.Middlewares;

namespace PocketAdvisor.UnitTests.Web;

[TestFixture]
public sealed class RequestLoggingMiddlewareTests
{
    private const string AccountNameRoute = "api/accounts/{id:guid}/name";

    private const string AccountId = "3f2b1c4e-8d5a-4f6b-9c7d-0e1f2a3b4c5d";

    private const string SecretQueryValue = "secret-reset-token";

    /// <summary>
    /// Creates an endpoint with the given route template, as routing would select it.
    /// </summary>
    /// <param name="routeTemplate">The route template of the endpoint.</param>
    /// <returns>The new endpoint.</returns>
    private static RouteEndpoint CreateEndpoint(string routeTemplate)
    {
        return new(
            _ => Task.CompletedTask,
            RoutePatternFactory.Parse(routeTemplate),
            0,
            EndpointMetadataCollection.Empty,
            routeTemplate
        );
    }

    /// <summary>
    /// Runs the middleware in front of a pipeline that routes the request to the given endpoint and
    /// answers with the given status code, then returns the single event the middleware logged.
    /// </summary>
    /// <param name="context">The context of the request.</param>
    /// <param name="endpoint">The endpoint the request is routed to, or <see langword="null" /> if none.</param>
    /// <param name="statusCode">The status code the pipeline answers with.</param>
    /// <returns>The logged event.</returns>
    private static async Task<CapturedLogEvent> InvokeAsync(HttpContext context, Endpoint? endpoint,
        int statusCode)
    {
        CapturingLogger<RequestLoggingMiddleware> logger = new();
        RequestLoggingMiddleware middleware = new(
            c =>
            {
                c.SetEndpoint(endpoint);
                c.Response.StatusCode = statusCode;

                return Task.CompletedTask;
            },
            logger
        );

        await middleware.InvokeAsync(context);

        Assert.That(logger.Events, Has.Count.EqualTo(1));

        return logger.Events[0];
    }

    /// <summary>
    /// Creates the context of a request to the name of an account, with a query string.
    /// </summary>
    /// <returns>The new context.</returns>
    private static DefaultHttpContext CreateAccountNameRequest()
    {
        return new()
        {
            Request =
            {
                Method = HttpMethods.Patch,
                Path = $"/api/accounts/{AccountId}/name",
                QueryString = new($"?token={SecretQueryValue}")
            }
        };
    }

    [Test]
    public async Task TheRouteTemplateIsLoggedInsteadOfTheRequestedPath()
    {
        CapturedLogEvent logEvent = await InvokeAsync(
            CreateAccountNameRequest(),
            CreateEndpoint(AccountNameRoute),
            StatusCodes.Status204NoContent
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(logEvent.EventId.Name, Is.EqualTo("HttpRequestCompleted"));
            Assert.That(logEvent.Level, Is.EqualTo(LogLevel.Information));
            Assert.That(logEvent.Properties["Method"], Is.EqualTo(HttpMethods.Patch));
            Assert.That(logEvent.Properties["Route"], Is.EqualTo(AccountNameRoute));
            Assert.That(
                logEvent.Properties["StatusCode"],
                Is.EqualTo(StatusCodes.Status204NoContent)
            );
            Assert.That(
                logEvent.Properties["DurationMs"],
                Is.TypeOf<double>().And.GreaterThanOrEqualTo(0d)
            );
        }
    }

    [Test]
    public async Task NeitherTheIdentifiersNorTheQueryStringOfTheRequestAreLogged()
    {
        CapturedLogEvent logEvent = await InvokeAsync(
            CreateAccountNameRequest(),
            CreateEndpoint(AccountNameRoute),
            StatusCodes.Status204NoContent
        );

        string everything = string.Join(' ', logEvent.Properties.Values.Append(logEvent.Message));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(everything, Does.Not.Contain(AccountId));
            Assert.That(everything, Does.Not.Contain(SecretQueryValue));
        }
    }

    [Test]
    public async Task TheStatusCodeSetLaterInThePipelineIsLogged()
    {
        CapturedLogEvent logEvent = await InvokeAsync(
            CreateAccountNameRequest(),
            CreateEndpoint(AccountNameRoute),
            StatusCodes.Status500InternalServerError
        );

        Assert.That(
            logEvent.Properties["StatusCode"],
            Is.EqualTo(StatusCodes.Status500InternalServerError)
        );
    }

    [Test]
    public async Task ARequestThatMatchedNoEndpointIsLoggedAsUnmatched()
    {
        DefaultHttpContext context = new()
        {
            Request =
            {
                Method = HttpMethods.Get,
                Path = "/wp-admin/install.php"
            }
        };

        CapturedLogEvent logEvent = await InvokeAsync(context, null, StatusCodes.Status404NotFound);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                logEvent.Properties["Route"],
                Is.EqualTo(RequestLoggingMiddleware.UnmatchedRoute)
            );
            Assert.That(logEvent.Message, Does.Not.Contain("wp-admin"));
        }
    }

    [TestCase("/health")]
    [TestCase("/health/live")]
    public async Task TheHealthCheckRequestsAreOnlyLoggedAtTheDebugLevel(string routeTemplate)
    {
        DefaultHttpContext context = new()
        {
            Request =
            {
                Method = HttpMethods.Get,
                Path = routeTemplate
            }
        };

        CapturedLogEvent logEvent = await InvokeAsync(
            context,
            CreateEndpoint(routeTemplate),
            StatusCodes.Status200OK
        );

        Assert.That(logEvent.Level, Is.EqualTo(LogLevel.Debug));
    }

    [Test]
    public async Task TheTraceIdOfTheCurrentActivityIsLogged()
    {
        using Activity activity = new Activity("RequestLoggingMiddlewareTests")
            .SetIdFormat(ActivityIdFormat.W3C)
            .Start();

        CapturedLogEvent logEvent = await InvokeAsync(
            CreateAccountNameRequest(),
            CreateEndpoint(AccountNameRoute),
            StatusCodes.Status204NoContent
        );

        Assert.That(logEvent.Properties["TraceId"], Is.EqualTo(activity.TraceId.ToHexString()));
    }
}
