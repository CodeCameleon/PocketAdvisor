using System.Security.Claims;
using FluentResults;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Moq;
using NUnit.Framework;
using PocketAdvisor.Services.Constants;
using PocketAdvisor.Services.Interfaces;
using PocketAdvisor.WebApplication.Controllers;

namespace PocketAdvisor.UnitTests.Web;

[TestFixture]
public sealed class BaseControllerTests
{
    private const string NameRequired = "Name is required.";

    private const string NameTooLong = "Name is too long.";

    private const string BalanceNegative = "Balance is negative.";

    private const string InvalidCredentials = "Invalid credentials.";

    private static readonly string[] ExpectedNameErrors = [NameRequired, NameTooLong];

    private static readonly string[] ExpectedBalanceErrors = [BalanceNegative];

    private static readonly string[] ExpectedGeneralErrors = [InvalidCredentials];

    /// <summary>
    /// Exposes the protected members of <see cref="BaseController{TService}" /> to the tests.
    /// </summary>
    private sealed class TestController(IBaseService service)
        : BaseController<IBaseService>(service)
    {
        public Guid GetCurrentUserId()
        {
            return CurrentUserId;
        }

        public IActionResult MapFailure(Result result)
        {
            return HandleFailure(result);
        }
    }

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
                Status = statusCode,
                Title = title,
                Detail = detail
            };
        }

        public override ValidationProblemDetails CreateValidationProblemDetails(HttpContext httpContext,
            ModelStateDictionary modelStateDictionary, int? statusCode = null, string? title = null,
            string? type = null, string? detail = null, string? instance = null)
        {
            return new(modelStateDictionary)
            {
                Status = statusCode ?? 400
            };
        }
    }

    /// <summary>
    /// Creates a controller for a request of a user with the specified claims.
    /// </summary>
    /// <param name="claims">The claims of the user who sent the request.</param>
    /// <returns>The new controller.</returns>
    private static TestController CreateController(params Claim[] claims)
    {
        return new(new Mock<IBaseService>().Object)
        {
            ControllerContext = new()
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new(new ClaimsIdentity(claims, "Test"))
                }
            },
            ProblemDetailsFactory = new TestProblemDetailsFactory()
        };
    }

    /// <summary>
    /// Creates a new error with the specified message and one metadata entry.
    /// </summary>
    /// <param name="message">The message of the error.</param>
    /// <param name="metadataKey">The key of the metadata entry.</param>
    /// <param name="value">The value of the metadata entry.</param>
    /// <returns>The new error.</returns>
    private static Error ErrorWith(string message, string metadataKey, object value)
    {
        return new(message)
        {
            Metadata = { [metadataKey] = value }
        };
    }

    [Test]
    public void TheCurrentUserIsTakenFromTheNameIdentifierClaim()
    {
        Guid userId = Guid.NewGuid();
        TestController controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString())
        );

        Assert.That(controller.GetCurrentUserId(), Is.EqualTo(userId));
    }

    [Test]
    public void AMissingUserClaimIsRejected()
    {
        TestController controller = CreateController();

        Assert.That(controller.GetCurrentUserId, Throws.InstanceOf<UnauthorizedAccessException>());
    }

    [Test]
    public void AUserClaimThatIsNotAnIdentifierIsRejected()
    {
        TestController controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, "admin")
        );

        Assert.That(controller.GetCurrentUserId, Throws.InstanceOf<UnauthorizedAccessException>());
    }

    [Test]
    public void ANotFoundErrorBecomesHttp404()
    {
        Result result = Result.Fail(ErrorWith(string.Empty, ErrorMetadataKeys.NotFound, true));

        Assert.That(CreateController().MapFailure(result), Is.TypeOf<NotFoundResult>());
    }

    [Test]
    public void AConflictErrorBecomesHttp409()
    {
        Result result = Result.Fail(ErrorWith(string.Empty, ErrorMetadataKeys.Conflict, true));

        Assert.That(CreateController().MapFailure(result), Is.TypeOf<ConflictResult>());
    }

    [Test]
    public void AConflictTakesPrecedenceOverNotFound()
    {
        Result result = Result.Fail(ErrorWith(string.Empty, ErrorMetadataKeys.NotFound, true))
            .WithError(ErrorWith(string.Empty, ErrorMetadataKeys.Conflict, true));

        Assert.That(CreateController().MapFailure(result), Is.TypeOf<ConflictResult>());
    }

    [Test]
    public void ValidationErrorsBecomeHttp400WithTheErrorsGroupedByProperty()
    {
        Result result = Result.Fail(ErrorWith(NameRequired, ErrorMetadataKeys.PropertyName, "Name"))
            .WithError(ErrorWith(NameTooLong, ErrorMetadataKeys.PropertyName, "Name"))
            .WithError(ErrorWith(BalanceNegative, ErrorMetadataKeys.PropertyName, "Balance"));

        IActionResult actionResult = CreateController().MapFailure(result);

        Assert.That(actionResult, Is.TypeOf<BadRequestObjectResult>());
        ValidationProblemDetails details = (ValidationProblemDetails)((BadRequestObjectResult)actionResult).Value!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(details.Errors["Name"], Is.EquivalentTo(ExpectedNameErrors));
            Assert.That(details.Errors["Balance"], Is.EqualTo(ExpectedBalanceErrors));
        }
    }

    [Test]
    public void AnErrorWithoutPropertyIsReportedUnderAnEmptyKey()
    {
        Result result = Result.Fail(InvalidCredentials);

        IActionResult actionResult = CreateController().MapFailure(result);

        Assert.That(actionResult, Is.TypeOf<BadRequestObjectResult>());
        ValidationProblemDetails details = (ValidationProblemDetails)((BadRequestObjectResult)actionResult).Value!;

        Assert.That(details.Errors[string.Empty], Is.EqualTo(ExpectedGeneralErrors));
    }
}
