using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Users;
using SameSiteMode = Microsoft.Net.Http.Headers.SameSiteMode;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class SessionTests
{
    /// <summary>
    /// Counts the refresh tokens stored for the user with the given email address.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <returns>The number of refresh tokens.</returns>
    private static Task<int> CountRefreshTokensAsync(string email)
    {
        return TestDatabase.QueryAsync(context =>
            context.Tokens.CountAsync(t =>
                t.User!.Email == email && t.Type == ETokenType.Refresh
            )
        );
    }

    [Test]
    public async Task LoginIssuesATokenForTheUserAndARefreshCookieOnlyForTheSessionEndpoints()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        string email = user.Email;
        Guid userId = await TestDatabase.QueryAsync(context =>
            context.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync()
        );

        using HttpResponseMessage response = await TestApi.LoginAsync(user.Client, user.Email);
        LoginResult login = await TestApi.ReadLoginResultAsync(response);

        JwtSecurityToken token = new JwtSecurityTokenHandler().ReadJwtToken(login.JsonWebToken);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Subject, Is.EqualTo(userId.ToString()));
            Assert.That(
                token.Claims.Any(c => (c.Type == "role" || c.Type == ClaimTypes.Role)
                                      && c.Value == nameof(EUserRole.User)),
                Is.True,
                "The token should carry the role of the user."
            );
            Assert.That(
                token.ValidTo,
                Is.EqualTo(DateTime.UtcNow.AddMinutes(15)).Within(TimeSpan.FromMinutes(1))
            );

            Assert.That(
                login.Cookie.HttpOnly,
                Is.True,
                "JavaScript must not be able to read the refresh token."
            );
            Assert.That(
                login.Cookie.Secure,
                Is.True,
                "The refresh token must only be sent over HTTPS."
            );
            Assert.That(
                login.Cookie.SameSite,
                Is.EqualTo(SameSiteMode.Strict)
            );
            Assert.That(
                login.Cookie.Path.ToString(),
                Is.EqualTo("/api/sessions")
            );
            Assert.That(
                login.Cookie.Expires,
                Is.EqualTo(DateTimeOffset.UtcNow.AddDays(14)).Within(TimeSpan.FromMinutes(1))
            );
        }
    }

    [Test]
    public async Task TheProtectedEndpointsRequireAValidToken()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        string validToken = user.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        string[] parts = validToken.Split('.');
        string alteredSignature = (parts[2][0] == 'A' ? "B" : "A") + parts[2][1..];
        string alteredToken = $"{parts[0]}.{parts[1]}.{alteredSignature}";

        using HttpClient anonymous = TestApi.CreateClient();
        using HttpClient altered = TestApi.CreateClient();
        altered.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alteredToken);

        using (Assert.EnterMultipleScope())
        {
            using HttpResponseMessage withToken = await user.Client.GetAsync(Routes.Accounts);
            using HttpResponseMessage withoutToken = await anonymous.GetAsync(Routes.Accounts);
            using HttpResponseMessage withAlteredToken = await altered.GetAsync(Routes.Accounts);

            Assert.That(withToken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(withoutToken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(withAlteredToken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    [Test]
    public async Task ATokenSignedWithAnotherKeyIsRejected()
    {
        SymmetricSecurityKey foreignKey = new(Encoding.UTF8.GetBytes(
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
        ));
        JwtSecurityToken forged = new(
            claims: [new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())],
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new(foreignKey, SecurityAlgorithms.HmacSha256)
        );
        using HttpClient client = TestApi.CreateClient();
        client.DefaultRequestHeaders.Authorization = new(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(forged)
        );

        using HttpResponseMessage response = await client.GetAsync(Routes.Accounts);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AWrongPasswordIsRejectedWithoutStartingASession()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using HttpClient client = TestApi.CreateClient();

        using HttpResponseMessage response = await TestApi.LoginAsync(client, user.Email, TestApi.NewPassword);

        await HttpAssert.HasErrorMessageAsync(response, Messages.Service("InvalidCredentials"));
        Assert.That(RefreshTokenCookie.Find(response), Is.Null);
    }

    [Test]
    public async Task AUserWithAnUnverifiedEmailAddressCannotLogIn()
    {
        string email = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();
        await TestApi.ExpectAsync(TestApi.RegisterAsync(client, email), HttpStatusCode.Created);

        using HttpResponseMessage response = await TestApi.LoginAsync(client, email);

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(LoginRequest.Email),
            Messages.Service("EmailNotVerified")
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RefreshTokenCookie.Find(response), Is.Null);
            Assert.That(await CountRefreshTokensAsync(email), Is.Zero);
        }
    }

    [Test]
    public async Task RefreshRotatesTheRefreshTokenSoTheOldOneCannotBeReused()
    {
        using TestUser user = await TestApi.CreateUserAsync();

        using HttpResponseMessage refreshed = await RefreshTokenCookie.PostAsync(
            user.Client,
            Routes.Refresh,
            user.RefreshCookie
        );
        LoginResult rotated = await TestApi.ReadLoginResultAsync(refreshed);

        Assert.That(rotated.CookieValue, Is.Not.EqualTo(user.RefreshCookie));

        using HttpResponseMessage reused = await RefreshTokenCookie.PostAsync(
            user.Client,
            Routes.Refresh,
            user.RefreshCookie
        );
        await HttpAssert.HasValidationErrorAsync(
            reused,
            nameof(RefreshRequest.RefreshToken),
            Messages.Service("InvalidRefreshToken")
        );
        SetCookieHeaderValue? deleted = RefreshTokenCookie.Find(reused);
        Assert.That(
            deleted?.Expires,
            Is.LessThan(DateTimeOffset.UtcNow),
            "A rejected refresh should delete the cookie."
        );

        using HttpResponseMessage refreshedAgain = await RefreshTokenCookie.PostAsync(
            user.Client,
            Routes.Refresh,
            rotated.CookieValue
        );
        await TestApi.ReadLoginResultAsync(refreshedAgain);
    }

    [Test]
    public async Task RefreshWithoutACookieIsRejected()
    {
        using HttpClient client = TestApi.CreateClient();

        using HttpResponseMessage response = await RefreshTokenCookie.PostAsync(
            client,
            Routes.Refresh,
            cookieValue: null
        );

        await HttpAssert.HasValidationErrorAsync(response, nameof(RefreshRequest.RefreshToken));
    }

    [Test]
    public async Task LogoutRevokesTheRefreshTokenAndDeletesTheCookie()
    {
        using TestUser user = await TestApi.CreateUserAsync();

        using HttpResponseMessage logout = await RefreshTokenCookie.PostAsync(
            user.Client,
            Routes.Logout,
            user.RefreshCookie
        );

        await HttpAssert.HasStatusAsync(logout, HttpStatusCode.NoContent);
        SetCookieHeaderValue? deleted = RefreshTokenCookie.Find(logout);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                deleted?.Expires,
                Is.LessThan(DateTimeOffset.UtcNow),
                "Logout should delete the cookie."
            );
            Assert.That(await CountRefreshTokensAsync(user.Email), Is.Zero);
        }

        using HttpResponseMessage refresh = await RefreshTokenCookie.PostAsync(
            user.Client,
            Routes.Refresh,
            user.RefreshCookie
        );
        await HttpAssert.HasValidationErrorAsync(
            refresh,
            nameof(RefreshRequest.RefreshToken),
            Messages.Service("InvalidRefreshToken")
        );
    }

    [Test]
    public async Task LogoutWithoutASessionStillSucceeds()
    {
        using HttpClient client = TestApi.CreateClient();

        using HttpResponseMessage response = await RefreshTokenCookie.PostAsync(
            client,
            Routes.Logout,
            cookieValue: null
        );

        await HttpAssert.HasStatusAsync(response, HttpStatusCode.NoContent);
    }
}
