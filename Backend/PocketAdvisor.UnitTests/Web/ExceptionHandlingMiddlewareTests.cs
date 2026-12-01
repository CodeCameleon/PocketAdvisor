using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using PocketAdvisor.WebApplication.Middlewares;

namespace PocketAdvisor.UnitTests.Web;

[TestFixture]
public sealed class ExceptionHandlingMiddlewareTests
{
    private const string SensitiveMessage = "Connection to db-host:5432 failed for user 'pocketadvisor'.";

    /// <summary>
    /// The same settings as the API: camelCase property names.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Builds the problem details without the MVC infrastructure.
    /// </summary>
    private sealed class TestProblemDetailsFactory
        : ProblemDetailsFactory
    {
        public override ProblemDetails CreateProblemDetails(HttpContext httpContext, int? statusCode = null,
            string? title = null, string? type = null, string? detail = null, string? instance = null)
        {
            return new()
            {
                Status = statusCode ?? 500,
                Title = title,
                Detail = detail
            };
        }

        public override ValidationProblemDetails CreateValidationProblemDetails(HttpContext httpContext,
            ModelStateDictionary modelStateDictionary, int? statusCode = null, string? title = null,
            string? type = null, string? detail = null, string? instance = null)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Creates the middleware in front of the specified next step of the pipeline.
    /// </summary>
    /// <param name="next">The next step of the pipeline, which the middleware calls.</param>
    /// <param name="environmentName">The name of the environment the application runs in.</param>
    /// <returns>The new middleware.</returns>
    private static ExceptionHandlingMiddleware CreateMiddleware(RequestDelegate next, string environmentName)
    {
        Mock<IHostEnvironment> environment = new();
        environment.SetupGet(e => e.EnvironmentName).Returns(environmentName);

        return new(
            next,
            NullLogger<ExceptionHandlingMiddleware>.Instance,
            environment.Object,
            new TestProblemDetailsFactory()
        );
    }

    /// <summary>
    /// Creates a request context whose response body can be read back.
    /// </summary>
    /// <returns>The new context.</returns>
    private static DefaultHttpContext CreateContext()
    {
        DefaultHttpContext context = new()
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        return context;
    }

    /// <summary>
    /// Reads the problem details that the middleware wrote to the response.
    /// </summary>
    /// <param name="context">The context of the handled request.</param>
    /// <returns>The problem details of the response.</returns>
    private static async Task<ProblemDetails> ReadProblemDetailsAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;

        ProblemDetails? problemDetails = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            context.Response.Body,
            JsonOptions
        );

        return problemDetails ?? throw new InvalidOperationException("The response has no problem details.");
    }

    [Test]
    public async Task ARequestWithoutErrorsIsPassedThroughUnchanged()
    {
        DefaultHttpContext context = CreateContext();
        ExceptionHandlingMiddleware middleware = CreateMiddleware(
            c =>
            {
                c.Response.StatusCode = StatusCodes.Status201Created;

                return Task.CompletedTask;
            },
            Environments.Production
        );

        await middleware.InvokeAsync(context);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status201Created));
            Assert.That(context.Response.Body.Length, Is.Zero);
        }
    }

    [Test]
    public async Task AnUnhandledExceptionBecomesAProblemResponseWithStatus500()
    {
        DefaultHttpContext context = CreateContext();
        ExceptionHandlingMiddleware middleware = CreateMiddleware(
            _ => throw new InvalidOperationException(SensitiveMessage),
            Environments.Production
        );

        await middleware.InvokeAsync(context);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                context.Response.StatusCode,
                Is.EqualTo(StatusCodes.Status500InternalServerError)
            );
            Assert.That(
                context.Response.ContentType,
                Is.EqualTo("application/problem+json")
            );
        }
    }

    [Test]
    public async Task OutsideDevelopmentTheExceptionDetailsAreNotRevealed()
    {
        DefaultHttpContext context = CreateContext();
        ExceptionHandlingMiddleware middleware = CreateMiddleware(
            _ => throw new InvalidOperationException(SensitiveMessage),
            Environments.Production
        );

        await middleware.InvokeAsync(context);

        ProblemDetails problemDetails = await ReadProblemDetailsAsync(context);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(problemDetails.Detail, Does.Not.Contain("db-host"));
            Assert.That(problemDetails.Detail, Is.Not.Empty);
        }
    }

    [Test]
    public async Task InDevelopmentTheExceptionMessageIsShown()
    {
        DefaultHttpContext context = CreateContext();
        ExceptionHandlingMiddleware middleware = CreateMiddleware(
            _ => throw new InvalidOperationException(SensitiveMessage),
            Environments.Development
        );

        await middleware.InvokeAsync(context);

        ProblemDetails problemDetails = await ReadProblemDetailsAsync(context);

        Assert.That(problemDetails.Detail, Is.EqualTo(SensitiveMessage));
    }
}
