using System.Net;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Users;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class UserTests
{
    /// <summary>
    /// Reads the user with the given email address from the database.
    /// </summary>
    /// <param name="email">The email address, as stored.</param>
    /// <returns>The user, or <see langword="null" /> if there is none.</returns>
    private static Task<User?> FindUserAsync(string email)
    {
        return TestDatabase.QueryAsync(context =>
            context.Users.SingleOrDefaultAsync(u => u.Email == email)
        );
    }

    /// <summary>
    /// Counts the tokens of the given type that belong to the user with the given email address.
    /// </summary>
    /// <param name="email">The email address, as stored.</param>
    /// <param name="type">The type of the tokens.</param>
    /// <returns>The number of tokens.</returns>
    private static Task<int> CountTokensAsync(string email, ETokenType type)
    {
        return TestDatabase.QueryAsync(context =>
            context.Tokens.CountAsync(t => t.User!.Email == email && t.Type == type)
        );
    }

    [Test]
    public async Task RegistrationStoresAnUnverifiedUserWithANormalizedEmailAndAPasswordHash()
    {
        string email = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();

        await TestApi.ExpectAsync(
            TestApi.RegisterAsync(client, email.ToUpperInvariant()),
            HttpStatusCode.Created
        );

        User? user = await FindUserAsync(email);

        Assert.That(user, Is.Not.Null, "The email address should be stored in lower case.");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(user!.IsEmailVerified, Is.False);
            Assert.That(user.Role, Is.EqualTo(EUserRole.User));
            Assert.That(user.PasswordHash, Is.Not.Empty);
            Assert.That(user.PasswordHash, Does.Not.Contain(TestApi.Password));
            Assert.That(
                await CountTokensAsync(email, ETokenType.EmailVerification),
                Is.EqualTo(1)
            );
            Assert.That(
                await EmailStub.CountEmailVerificationEmailsAsync(email),
                Is.EqualTo(1)
            );
        }
    }

    [Test]
    public async Task AnEmailAddressCanOnlyBeRegisteredOnceRegardlessOfCase()
    {
        string email = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();

        await TestApi.ExpectAsync(TestApi.RegisterAsync(client, email), HttpStatusCode.Created);

        using HttpResponseMessage response = await TestApi.RegisterAsync(client, email.ToUpperInvariant());

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(CreateUserRequest.Email),
            Messages.Service("EmailAlreadyExists")
        );
        Assert.That(
            await TestDatabase.QueryAsync(context => context.Users.CountAsync(u => u.Email == email)),
            Is.EqualTo(1)
        );
    }

    [Test]
    public async Task AnInvalidRegistrationIsRejectedWithAValidationProblemAndStoresNothing()
    {
        using HttpClient client = TestApi.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(Routes.Users, new CreateUserRequest
        {
            Email = "not-an-email-address",
            Password = "weak",
            ConfirmPassword = "different"
        });

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(CreateUserRequest.Email),
            Messages.Request("EmailInvalid")
        );
        await HttpAssert.HasValidationErrorAsync(response, nameof(CreateUserRequest.Password));
        await HttpAssert.HasValidationErrorAsync(response, nameof(CreateUserRequest.ConfirmPassword));
        Assert.That(await FindUserAsync("not-an-email-address"), Is.Null);
    }

    [Test]
    public async Task TheVerificationTokenVerifiesTheEmailAddressOnlyOnce()
    {
        string email = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();
        await TestApi.ExpectAsync(TestApi.RegisterAsync(client, email), HttpStatusCode.Created);
        string token = await EmailStub.GetEmailVerificationTokenAsync(email);

        await TestApi.ExpectAsync(TestApi.VerifyEmailAsync(client, token), HttpStatusCode.NoContent);
        using HttpResponseMessage secondAttempt = await TestApi.VerifyEmailAsync(client, token);

        await HttpAssert.HasValidationErrorAsync(
            secondAttempt,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        User? user = await FindUserAsync(email);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(user?.IsEmailVerified, Is.True);
            Assert.That(await CountTokensAsync(email, ETokenType.EmailVerification), Is.Zero);
        }
    }

    [Test]
    public async Task AnUnknownVerificationTokenIsRejected()
    {
        using HttpClient client = TestApi.CreateClient();
        string unknownToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        using HttpResponseMessage response = await TestApi.VerifyEmailAsync(client, unknownToken);

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
    }

    [Test]
    public async Task AResentVerificationLinkVerifiesTheEmailAddressAndRevokesTheOldOne()
    {
        string email = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();
        await TestApi.ExpectAsync(TestApi.RegisterAsync(client, email), HttpStatusCode.Created);
        string oldToken = await EmailStub.GetEmailVerificationTokenAsync(email);

        await TestApi.ExpectAsync(
            client.PostAsJsonAsync(Routes.ResendVerification, new ResendVerificationRequest
            {
                Email = email.ToUpperInvariant()
            }),
            HttpStatusCode.NoContent
        );
        string newToken = await EmailStub.GetEmailVerificationTokenAsync(email);

        using HttpResponseMessage oldAttempt = await TestApi.VerifyEmailAsync(client, oldToken);
        await HttpAssert.HasValidationErrorAsync(
            oldAttempt,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        await TestApi.ExpectAsync(
            TestApi.VerifyEmailAsync(client, newToken),
            HttpStatusCode.NoContent
        );

        User? user = await FindUserAsync(email);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(newToken, Is.Not.EqualTo(oldToken));
            Assert.That(await EmailStub.CountEmailVerificationEmailsAsync(email), Is.EqualTo(2));
            Assert.That(user?.IsEmailVerified, Is.True);
            Assert.That(await CountTokensAsync(email, ETokenType.EmailVerification), Is.Zero);
        }
    }

    [Test]
    public async Task AResendVerificationRequestDoesNotRevealWhetherTheEmailAddressIsRegisteredOrVerified()
    {
        using TestUser verifiedUser = await TestApi.CreateUserAsync();
        string unverifiedEmail = TestApi.NewEmail();
        string unknownEmail = TestApi.NewEmail();
        using HttpClient client = TestApi.CreateClient();
        await TestApi.ExpectAsync(
            TestApi.RegisterAsync(client, unverifiedEmail),
            HttpStatusCode.Created
        );

        using HttpResponseMessage unverified = await client.PostAsJsonAsync(
            Routes.ResendVerification,
            new ResendVerificationRequest { Email = unverifiedEmail }
        );
        using HttpResponseMessage verified = await client.PostAsJsonAsync(
            Routes.ResendVerification,
            new ResendVerificationRequest { Email = verifiedUser.Email }
        );
        using HttpResponseMessage unknown = await client.PostAsJsonAsync(
            Routes.ResendVerification,
            new ResendVerificationRequest { Email = unknownEmail }
        );

        string unverifiedBody = await unverified.Content.ReadAsStringAsync();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(unverified.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(verified.StatusCode, Is.EqualTo(unverified.StatusCode));
            Assert.That(unknown.StatusCode, Is.EqualTo(unverified.StatusCode));
            Assert.That(await verified.Content.ReadAsStringAsync(), Is.EqualTo(unverifiedBody));
            Assert.That(await unknown.Content.ReadAsStringAsync(), Is.EqualTo(unverifiedBody));
            Assert.That(
                await EmailStub.CountEmailVerificationEmailsAsync(unverifiedEmail),
                Is.EqualTo(2)
            );
            Assert.That(
                await EmailStub.CountEmailVerificationEmailsAsync(verifiedUser.Email),
                Is.EqualTo(1),
                "Only the email of the registration may have been sent to a verified address."
            );
            Assert.That(await EmailStub.CountEmailVerificationEmailsAsync(unknownEmail), Is.Zero);
        }
    }

    [Test]
    public async Task AnInvalidResendVerificationRequestIsRejectedWithAValidationProblem()
    {
        using HttpClient client = TestApi.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.ResendVerification,
            new ResendVerificationRequest { Email = "not-an-email-address" }
        );

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(ResendVerificationRequest.Email),
            Messages.Request("EmailInvalid")
        );
    }

    [Test]
    public async Task APasswordResetReplacesThePasswordAndConsumesTheToken()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using HttpClient client = TestApi.CreateClient();

        await TestApi.ExpectAsync(
            client.PostAsJsonAsync(Routes.ForgotPassword, new ForgotPasswordRequest
            {
                Email = user.Email
            }),
            HttpStatusCode.NoContent
        );
        ResetPasswordRequest reset = new()
        {
            Token = await EmailStub.GetPasswordResetTokenAsync(user.Email),
            Password = TestApi.NewPassword,
            ConfirmPassword = TestApi.NewPassword
        };

        await TestApi.ExpectAsync(
            client.PostAsJsonAsync(Routes.ResetPassword, reset),
            HttpStatusCode.NoContent
        );

        // A second client, so the steps stay within the rate limit of the authentication endpoints per client.
        using HttpClient secondClient = TestApi.CreateClient();

        using HttpResponseMessage oldPasswordLogin = await TestApi.LoginAsync(secondClient, user.Email);
        await HttpAssert.HasErrorMessageAsync(
            oldPasswordLogin,
            Messages.Service("InvalidCredentials")
        );

        using HttpResponseMessage newPasswordLogin = await TestApi.LoginAsync(
            secondClient,
            user.Email,
            TestApi.NewPassword
        );
        await TestApi.ReadLoginResultAsync(newPasswordLogin);

        using HttpResponseMessage reusedToken = await secondClient.PostAsJsonAsync(
            Routes.ResetPassword,
            reset
        );
        await HttpAssert.HasValidationErrorAsync(
            reusedToken,
            nameof(ResetPasswordRequest.Token),
            Messages.Service("InvalidPasswordResetToken")
        );
    }

    [Test]
    public async Task APasswordResetRequestDoesNotRevealWhetherTheEmailAddressIsRegistered()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using HttpClient client = TestApi.CreateClient();
        string unknownEmail = TestApi.NewEmail();

        using HttpResponseMessage known = await client.PostAsJsonAsync(
            Routes.ForgotPassword,
            new ForgotPasswordRequest { Email = user.Email }
        );
        using HttpResponseMessage unknown = await client.PostAsJsonAsync(
            Routes.ForgotPassword,
            new ForgotPasswordRequest { Email = unknownEmail }
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(known.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(unknown.StatusCode, Is.EqualTo(known.StatusCode));
            Assert.That(
                await unknown.Content.ReadAsStringAsync(),
                Is.EqualTo(await known.Content.ReadAsStringAsync())
            );
            Assert.That(await EmailStub.CountPasswordResetEmailsAsync(unknownEmail), Is.Zero);
            Assert.That(
                await EmailStub.CountPasswordResetEmailsAsync(user.Email),
                Is.EqualTo(1)
            );
        }
    }
}
