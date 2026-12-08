using System.Net;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using PocketAdvisor.IntegrationTests.Infrastructure;

namespace PocketAdvisor.IntegrationTests.Api;

/// <summary>
/// Every request of the test run reaches the API from the same address,
/// so all of them share one rate limiting partition.
/// </summary>
[TestFixture]
public sealed class RateLimitingTests
{
    /// <summary>
    /// Waits until every request of the limited window has left the sliding window.<br />
    /// The window is split into segments that expire one by one, so a single accepted request is not
    /// enough: the first segment to expire may hold only a few permits, while the next ones still hold
    /// the rest. Half a window more covers the length of a segment, which the API keeps internal.
    /// </summary>
    private static Task WaitForTheWindowToPassAsync()
    {
        return Task.Delay(TestSettings.RateLimitWindow * 1.5);
    }

    /// <summary>
    /// Sends login requests with unknown credentials until one is rejected by the rate limiter.
    /// </summary>
    /// <param name="client">The client to send the requests with.</param>
    /// <param name="maxRequests">
    /// The number of requests after which the limit must have been reached.
    /// </param>
    /// <returns>
    /// The rejected response, or <see langword="null" /> if no request was rejected. The caller disposes it.
    /// </returns>
    private static async Task<HttpResponseMessage?> SendUntilLimitedAsync(HttpClient client,
        int maxRequests)
    {
        for (int i = 0; i < maxRequests; i++)
        {
            HttpResponseMessage response = await TestApi.LoginAsync(client, TestApi.NewEmail());

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return response;
            }

            using (response)
            {
                await HttpAssert.HasStatusAsync(response, HttpStatusCode.BadRequest);
            }
        }

        return null;
    }

    [TearDown]
    public async Task TearDown()
    {
        // The test waits for the window itself when it passes. After a failed assertion it may not have,
        // so the wait is repeated here, and the failure does not make the following tests fail too.
        if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Passed)
        {
            await WaitForTheWindowToPassAsync();
        }
    }

    [Test]
    public async Task TheAuthenticationEndpointsAreLimitedUntilTheWindowHasPassed()
    {
        using HttpClient client = TestApi.CreateClient();

        // Earlier tests may have used some permits of the current window,
        // so the limit can come sooner, but never later than one
        // request over the permit limit.
        using HttpResponseMessage? limited = await SendUntilLimitedAsync(
            client,
            TestSettings.AuthenticationPermitLimit + 1
        );

        Assert.That(
            limited,
            Is.Not.Null,
            "The rate limiter should reject a request over the permit limit."
        );
        await HttpAssert.HasProblemDetailsAsync(limited!, HttpStatusCode.TooManyRequests);
        Assert.That(
            limited!.Headers.RetryAfter?.Delta,
            Is.GreaterThan(TimeSpan.Zero),
            "The client should be told when to retry."
        );

        using HttpResponseMessage registration = await TestApi.RegisterAsync(client, TestApi.NewEmail());
        using HttpResponseMessage refresh = await RefreshTokenCookie.PostAsync(
            client,
            Routes.Refresh,
            cookieValue: null
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                registration.StatusCode,
                Is.EqualTo(HttpStatusCode.TooManyRequests),
                "Registration shares the limit of the authentication endpoints."
            );
            Assert.That(
                refresh.StatusCode,
                Is.EqualTo(HttpStatusCode.BadRequest),
                "The refresh endpoint has its own, separate limit."
            );
        }

        await WaitForTheWindowToPassAsync();

        using HttpResponseMessage afterTheWindow = await TestApi.LoginAsync(client, TestApi.NewEmail());
        Assert.That(
            afterTheWindow.StatusCode,
            Is.EqualTo(HttpStatusCode.BadRequest),
            "The limit should be lifted once the window has passed."
        );
    }
}
