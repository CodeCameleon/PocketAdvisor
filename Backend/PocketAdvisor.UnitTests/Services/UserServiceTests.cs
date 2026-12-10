using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Users;
using PocketAdvisor.Responses.Users;
using PocketAdvisor.Services.Clients.Interfaces;
using PocketAdvisor.Services.Configurations;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class UserServiceTests
{
    private const string Password = "Str0ng!Pass";

    private const string NewPassword = "N3w!Password";

    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

    private static readonly JsonWebTokenOptions JsonWebToken = new()
    {
        Issuer = "pocketadvisor-tests",
        Audience = "pocketadvisor-tests-client"
    };

    private static readonly TokenExpirationsOptions Expirations = new()
    {
        EmailVerificationHours = 24,
        JsonWebMinutes = 15,
        PasswordResetMinutes = 30,
        RefreshDays = 7
    };

    private static readonly TokenSecretsOptions Secrets = new()
    {
        EmailVerification = new('e', 64),
        JsonWeb = new('j', 64),
        PasswordReset = new('p', 64),
        Refresh = new('r', 64)
    };

    private readonly List<SentEmail> _sentEmails = [];

    // A single iteration keeps the tests fast, the hashing algorithm itself is not under test.
    private readonly PasswordHasher<User> _passwordHasher = new(
        Options.Create(new PasswordHasherOptions
        {
            IterationCount = 1
        })
    );

    private FakeTokenRepository _tokens = null!;

    private FakeUserRepository _users = null!;

    private FakeTransactionManager _transactionManager = null!;

    private Mock<IEmailClient> _emailClient = null!;

    private UserService _service = null!;

    /// <summary>
    /// An email sent by the service, and whether the transaction was already committed when it was sent.
    /// </summary>
    /// <param name="Kind">The kind of the email: "verification" or "reset".</param>
    /// <param name="Address">The address the email was sent to.</param>
    /// <param name="Token">The plain token in the email.</param>
    /// <param name="CommittedBeforeSend">Whether the transaction was committed before sending.</param>
    private sealed record SentEmail(string Kind, string Address, string Token, bool CommittedBeforeSend);

    [SetUp]
    public void SetUp()
    {
        _sentEmails.Clear();
        _tokens = new();
        _users = new();
        _transactionManager = new();

        _emailClient = new(MockBehavior.Strict);
        _emailClient
            .Setup(c =>
                c.SendEmailVerificationAsync(It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback<string, string>((address, token) =>
                _sentEmails.Add(new("verification", address, token, _transactionManager.IsCommitted))
            )
            .Returns(Task.CompletedTask);
        _emailClient
            .Setup(c =>
                c.SendPasswordResetAsync(It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback<string, string>((address, token) =>
                _sentEmails.Add(new("reset", address, token, _transactionManager.IsCommitted))
            )
            .Returns(Task.CompletedTask);

        _service = new(
            NullLogger<UserService>.Instance,
            _transactionManager,
            Options.Create(JsonWebToken),
            Options.Create(Expirations),
            Options.Create(Secrets),
            _passwordHasher,
            _emailClient.Object,
            _tokens,
            _users,
            new CreateUserRequestValidator(),
            new ForgotPasswordRequestValidator(),
            new LoginRequestValidator(),
            new RefreshRequestValidator(),
            new ResendVerificationRequestValidator(),
            new ResetPasswordRequestValidator(),
            new VerifyEmailRequestValidator()
        );
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
    }

    /// <summary>
    /// Stores a user with the specified email address and password.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <param name="isEmailVerified">Whether the email address of the user is verified.</param>
    /// <param name="password">The password of the user, stored as a hash.</param>
    /// <returns>The stored user.</returns>
    private User SeedUser(string email, bool isEmailVerified = true, string password = Password)
    {
        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = string.Empty,
            Role = EUserRole.User,
            IsEmailVerified = isEmailVerified
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, password);
        _users.Seed(user);

        return user;
    }

    /// <summary>
    /// Links the tokens to their users, the way the database loads the navigation property.
    /// </summary>
    private void LinkTokensToUsers()
    {
        foreach (Token token in _tokens.Entities)
        {
            token.User = _users.Entities.Single(u => u.Id == token.UserId);
        }
    }

    /// <summary>
    /// Registers a user with the specified email address.
    /// </summary>
    /// <param name="email">The email address to register.</param>
    /// <returns>The plain email verification token sent to the user.</returns>
    private async Task<string> RegisterAsync(string email)
    {
        Result result = await _service.CreateUserAsync(new()
        {
            Email = email,
            Password = Password,
            ConfirmPassword = Password
        });

        ResultAssert.IsSuccess(result);
        LinkTokensToUsers();

        return _sentEmails[^1].Token;
    }

    /// <summary>
    /// Logs in with the specified email address and password.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <param name="password">The password of the user.</param>
    /// <returns>The new session.</returns>
    private async Task<SessionResponse> LoginAsync(string email, string password = Password)
    {
        Result<SessionResponse> result = await _service.LoginAsync(new()
        {
            Email = email,
            Password = password
        });

        ResultAssert.IsSuccess(result);
        LinkTokensToUsers();

        return result.Value;
    }

    /// <summary>
    /// Requests a password reset for the specified email address.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <returns>The plain password reset token sent to the user.</returns>
    private async Task<string> RequestPasswordResetAsync(string email)
    {
        Result result = await _service.ForgotPasswordAsync(new()
        {
            Email = email
        });

        ResultAssert.IsSuccess(result);
        LinkTokensToUsers();

        return _sentEmails[^1].Token;
    }

    /// <summary>
    /// Requests a new email verification email for the specified email address.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <returns>The plain email verification token sent to the user.</returns>
    private async Task<string> ResendVerificationAsync(string email)
    {
        Result result = await _service.ResendVerificationAsync(new()
        {
            Email = email
        });

        ResultAssert.IsSuccess(result);
        LinkTokensToUsers();

        return _sentEmails[^1].Token;
    }

    /// <summary>
    /// Validates a JSON Web Token with the same settings the API uses.
    /// </summary>
    /// <param name="jsonWebToken">The token to validate.</param>
    /// <param name="validatedToken">The validated token.</param>
    /// <returns>The user the token belongs to.</returns>
    private static ClaimsPrincipal ValidateJsonWebToken(string jsonWebToken, out SecurityToken validatedToken)
    {
        TokenValidationParameters parameters = new()
        {
            ValidIssuer = JsonWebToken.Issuer,
            ValidAudience = JsonWebToken.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secrets.JsonWeb)),
            ClockSkew = TimeSpan.Zero
        };

        return new JwtSecurityTokenHandler().ValidateToken(jsonWebToken, parameters, out validatedToken);
    }

    [Test]
    public async Task RegistrationStoresAnUnverifiedUserWithANormalizedEmail()
    {
        await RegisterAsync("  New.User@Example.COM ");

        User user = _users.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(user.Email, Is.EqualTo("new.user@example.com"));
            Assert.That(user.Role, Is.EqualTo(EUserRole.User));
            Assert.That(user.IsEmailVerified, Is.False);
        }
    }

    [Test]
    public async Task RegistrationStoresOnlyAHashOfThePassword()
    {
        await RegisterAsync("user@example.com");

        User user = _users.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(user.PasswordHash, Does.Not.Contain(Password));
            Assert.That(
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, Password),
                Is.EqualTo(PasswordVerificationResult.Success)
            );
        }
    }

    [Test]
    public async Task RegistrationEmailsAVerificationTokenAfterTheUserIsSaved()
    {
        string plainToken = await RegisterAsync("User@Example.com");

        Token storedToken = _tokens.Created.Single();
        SentEmail email = _sentEmails.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(email.Kind, Is.EqualTo("verification"));
            Assert.That(email.Address, Is.EqualTo("user@example.com"));
            Assert.That(plainToken, Has.Length.EqualTo(44));
            Assert.That(
                storedToken.Hash,
                Is.Not.EqualTo(plainToken),
                "Only a hash of the token may be stored."
            );
            Assert.That(storedToken.Type, Is.EqualTo(ETokenType.EmailVerification));
            Assert.That(storedToken.UserId, Is.EqualTo(_users.Created.Single().Id));
            Assert.That(
                storedToken.ExpiryAt,
                Is.EqualTo(
                    DateTime.UtcNow.AddHours(Expirations.EmailVerificationHours)
                ).Within(Tolerance)
            );
            Assert.That(
                email.CommittedBeforeSend,
                Is.True,
                "The email must only be sent once the user is committed."
            );
        }
    }

    [Test]
    public async Task AnEmailAddressCanOnlyBeRegisteredOnce()
    {
        SeedUser("user@example.com");

        Result result = await _service.CreateUserAsync(new()
        {
            Email = " USER@example.com",
            Password = Password,
            ConfirmPassword = Password
        });

        ResultAssert.HasError(
            result,
            nameof(CreateUserRequest.Email),
            Messages.Service("EmailAlreadyExists")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_users.Created, Is.Empty);
            Assert.That(_tokens.Created, Is.Empty);
            Assert.That(_sentEmails, Is.Empty);
        }
    }

    [Test]
    public async Task AnInvalidRegistrationIsRejectedWithoutSideEffects()
    {
        Result result = await _service.CreateUserAsync(new()
        {
            Email = "user@example.com",
            Password = "weak",
            ConfirmPassword = "weak"
        });

        ResultAssert.HasError(
            result,
            nameof(CreateUserRequest.Password),
            Messages.Request("PasswordTooWeak")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_users.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
            Assert.That(_sentEmails, Is.Empty);
        }
    }

    [Test]
    public async Task TheEmailedTokenVerifiesTheEmailAddressOnce()
    {
        string token = await RegisterAsync("user@example.com");

        Result first = await _service.VerifyEmailAsync(new()
        {
            Token = token
        });
        Result second = await _service.VerifyEmailAsync(new()
        {
            Token = token
        });

        ResultAssert.IsSuccess(first);
        ResultAssert.HasError(
            second,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_users.Created.Single().IsEmailVerified, Is.True);
            Assert.That(_tokens.Entities, Is.Empty, "The used token must be deleted.");
        }
    }

    [Test]
    public async Task AnExpiredVerificationTokenIsRejected()
    {
        string token = await RegisterAsync("user@example.com");
        _tokens.Entities.Single().ExpiryAt = DateTime.UtcNow.AddSeconds(-1);

        Result result = await _service.VerifyEmailAsync(new()
        {
            Token = token
        });

        ResultAssert.HasError(
            result,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        Assert.That(_users.Created.Single().IsEmailVerified, Is.False);
    }

    [Test]
    public async Task AnUnknownVerificationTokenIsRejected()
    {
        await RegisterAsync("user@example.com");

        Result result = await _service.VerifyEmailAsync(new()
        {
            Token = Convert.ToBase64String(new byte[32])
        });

        ResultAssert.HasError(
            result,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        Assert.That(_users.Created.Single().IsEmailVerified, Is.False);
    }

    [Test]
    public async Task APasswordResetTokenCannotVerifyAnEmailAddress()
    {
        User user = SeedUser("user@example.com", isEmailVerified: false);
        string resetToken = await RequestPasswordResetAsync(user.Email);

        Result result = await _service.VerifyEmailAsync(new()
        {
            Token = resetToken
        });

        ResultAssert.HasError(
            result,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        Assert.That(user.IsEmailVerified, Is.False);
    }

    [Test]
    public async Task AResendVerificationRequestReplacesThePreviousTokenAndEmailsTheNewOneAfterItIsCommitted()
    {
        User user = SeedUser("user@example.com", isEmailVerified: false);
        Token previousToken = new()
        {
            Id = Guid.NewGuid(),
            Hash = "previous-hash",
            ExpiryAt = DateTime.UtcNow.AddHours(1),
            Type = ETokenType.EmailVerification,
            UserId = user.Id
        };
        _tokens.Seed(previousToken);

        string plainToken = await ResendVerificationAsync(" USER@example.com ");

        Token storedToken = _tokens.Entities.Single();
        SentEmail email = _sentEmails.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_tokens.Deleted, Is.EqualTo([previousToken]));
            Assert.That(email.Kind, Is.EqualTo("verification"));
            Assert.That(email.Address, Is.EqualTo(user.Email));
            Assert.That(storedToken.Hash, Is.Not.EqualTo(plainToken));
            Assert.That(storedToken.Type, Is.EqualTo(ETokenType.EmailVerification));
            Assert.That(storedToken.UserId, Is.EqualTo(user.Id));
            Assert.That(
                storedToken.ExpiryAt,
                Is.EqualTo(
                    DateTime.UtcNow.AddHours(Expirations.EmailVerificationHours)
                ).Within(Tolerance)
            );
            Assert.That(email.CommittedBeforeSend, Is.True);
        }
    }

    [Test]
    public async Task AResentTokenVerifiesTheEmailAddressAndRevokesThePreviousOne()
    {
        string previousToken = await RegisterAsync("user@example.com");
        string newToken = await ResendVerificationAsync("user@example.com");

        Result previous = await _service.VerifyEmailAsync(new()
        {
            Token = previousToken
        });
        Result current = await _service.VerifyEmailAsync(new()
        {
            Token = newToken
        });

        ResultAssert.HasError(
            previous,
            nameof(VerifyEmailRequest.Token),
            Messages.Service("InvalidEmailVerificationToken")
        );
        ResultAssert.IsSuccess(current);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_users.Created.Single().IsEmailVerified, Is.True);
            Assert.That(_tokens.Entities, Is.Empty);
        }
    }

    [Test]
    public async Task AResendVerificationRequestKeepsTheTokensOfOtherTypesAndUsers()
    {
        User user = SeedUser("user@example.com", isEmailVerified: false);
        await RequestPasswordResetAsync(user.Email);
        await RegisterAsync("other@example.com");

        await ResendVerificationAsync(user.Email);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                _tokens.Entities.Count(t => t.UserId == user.Id && t.Type == ETokenType.PasswordReset),
                Is.EqualTo(1)
            );
            Assert.That(
                _tokens.Entities.Count(t => t.UserId == user.Id && t.Type == ETokenType.EmailVerification),
                Is.EqualTo(1)
            );
            Assert.That(
                _tokens.Entities.Count(t => t.UserId != user.Id && t.Type == ETokenType.EmailVerification),
                Is.EqualTo(1),
                "The verification token of another user must remain."
            );
        }
    }

    [TestCase("nobody@example.com")]
    [TestCase("verified@example.com")]
    public async Task AResendVerificationRequestForAnUnknownOrVerifiedEmailSucceedsWithoutAnEmail(string email)
    {
        SeedUser("verified@example.com");

        Result result = await _service.ResendVerificationAsync(new()
        {
            Email = email
        });

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_tokens.Created, Is.Empty);
            Assert.That(_sentEmails, Is.Empty);
        }
    }

    [Test]
    public async Task AnInvalidResendVerificationRequestIsRejected()
    {
        Result result = await _service.ResendVerificationAsync(new()
        {
            Email = "not-an-email"
        });

        ResultAssert.HasError(
            result,
            nameof(ResendVerificationRequest.Email),
            Messages.Request("EmailInvalid")
        );
        Assert.That(_sentEmails, Is.Empty);
    }

    [Test]
    public async Task AnUnknownEmailAndAWrongPasswordGiveTheSameLoginError()
    {
        SeedUser("user@example.com");

        Result<SessionResponse> unknownEmail = await _service.LoginAsync(new()
        {
            Email = "nobody@example.com",
            Password = Password
        });
        Result<SessionResponse> wrongPassword = await _service.LoginAsync(new()
        {
            Email = "user@example.com",
            Password = "Wr0ng!Password"
        });

        // The same answer for both cases does not reveal which email addresses are registered.
        ResultAssert.HasGeneralError(unknownEmail, Messages.Service("InvalidCredentials"));
        ResultAssert.HasGeneralError(wrongPassword, Messages.Service("InvalidCredentials"));
        Assert.That(_tokens.Created, Is.Empty);
    }

    [Test]
    public async Task AnUnverifiedUserCannotLogIn()
    {
        SeedUser("user@example.com", isEmailVerified: false);

        Result<SessionResponse> result = await _service.LoginAsync(new()
        {
            Email = "user@example.com",
            Password = Password
        });

        ResultAssert.HasError(
            result,
            nameof(LoginRequest.Email),
            Messages.Service("EmailNotVerified")
        );
        Assert.That(_tokens.Created, Is.Empty);
    }

    [Test]
    public async Task ALoginReturnsASignedJsonWebTokenForTheUser()
    {
        User user = SeedUser("user@example.com");

        SessionResponse session = await LoginAsync(" User@Example.com ");

        ClaimsPrincipal principal = ValidateJsonWebToken(session.JsonWebToken, out SecurityToken validatedToken);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                principal.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Is.EqualTo(user.Id.ToString())
            );
            Assert.That(principal.IsInRole(nameof(EUserRole.User)), Is.True);
            Assert.That(
                validatedToken.ValidTo,
                Is.EqualTo(
                    DateTime.UtcNow.AddMinutes(Expirations.JsonWebMinutes)
                ).Within(Tolerance)
            );
        }
    }

    [Test]
    public async Task AJsonWebTokenSignedWithAnotherKeyIsNotAccepted()
    {
        SeedUser("user@example.com");
        SessionResponse session = await LoginAsync("user@example.com");

        TokenValidationParameters parameters = new()
        {
            ValidIssuer = JsonWebToken.Issuer,
            ValidAudience = JsonWebToken.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('x', 64)))
        };

        Assert.That(
            () => new JwtSecurityTokenHandler().ValidateToken(session.JsonWebToken, parameters, out _),
            Throws.InstanceOf<SecurityTokenException>()
        );
    }

    [Test]
    public async Task ALoginIssuesARefreshTokenThatIsStoredOnlyAsAHash()
    {
        User user = SeedUser("user@example.com");

        SessionResponse session = await LoginAsync("user@example.com");

        Token storedToken = _tokens.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.RefreshToken, Has.Length.EqualTo(44));
            Assert.That(storedToken.Hash, Is.Not.EqualTo(session.RefreshToken));
            Assert.That(storedToken.Type, Is.EqualTo(ETokenType.Refresh));
            Assert.That(storedToken.UserId, Is.EqualTo(user.Id));
            Assert.That(storedToken.ExpiryAt, Is.EqualTo(session.RefreshTokenExpiryAt));
            Assert.That(
                session.RefreshTokenExpiryAt,
                Is.EqualTo(
                    DateTime.UtcNow.AddDays(Expirations.RefreshDays)
                ).Within(Tolerance)
            );
        }
    }

    [Test]
    public async Task APasswordHashOfAnOlderFormatIsUpgradedAtLogin()
    {
        User user = SeedUser("user@example.com");
        PasswordHasher<User> oldHasher = new(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2
        }));
        string oldHash = oldHasher.HashPassword(user, Password);
        user.PasswordHash = oldHash;

        await LoginAsync("user@example.com");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(user.PasswordHash, Is.Not.EqualTo(oldHash));
            Assert.That(
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, Password),
                Is.EqualTo(PasswordVerificationResult.Success)
            );
        }
    }

    [Test]
    public async Task ARefreshIssuesANewSessionAndInvalidatesTheOldRefreshToken()
    {
        User user = SeedUser("user@example.com");
        SessionResponse session = await LoginAsync("user@example.com");

        Result<SessionResponse> refreshed = await _service.RefreshAsync(new()
        {
            RefreshToken = session.RefreshToken
        });
        LinkTokensToUsers();
        Result<SessionResponse> reused = await _service.RefreshAsync(new()
        {
            RefreshToken = session.RefreshToken
        });

        ResultAssert.IsSuccess(refreshed);
        ResultAssert.HasError(
            reused,
            nameof(RefreshRequest.RefreshToken),
            Messages.Service("InvalidRefreshToken")
        );

        ClaimsPrincipal principal = ValidateJsonWebToken(refreshed.Value.JsonWebToken, out _);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(refreshed.Value.RefreshToken, Is.Not.EqualTo(session.RefreshToken));
            Assert.That(
                principal.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Is.EqualTo(user.Id.ToString())
            );
            Assert.That(
                _tokens.Entities,
                Has.Count.EqualTo(1),
                "Only the new refresh token may remain."
            );
        }
    }

    [Test]
    public async Task AnExpiredRefreshTokenIsRejected()
    {
        SeedUser("user@example.com");
        SessionResponse session = await LoginAsync("user@example.com");
        _tokens.Entities.Single().ExpiryAt = DateTime.UtcNow.AddSeconds(-1);

        Result<SessionResponse> result = await _service.RefreshAsync(new()
        {
            RefreshToken = session.RefreshToken
        });

        ResultAssert.HasError(
            result,
            nameof(RefreshRequest.RefreshToken),
            Messages.Service("InvalidRefreshToken")
        );
    }

    [Test]
    public async Task AnEmailVerificationTokenCannotBeUsedAsARefreshToken()
    {
        string verificationToken = await RegisterAsync("user@example.com");

        Result<SessionResponse> result = await _service.RefreshAsync(new()
        {
            RefreshToken = verificationToken
        });

        ResultAssert.HasError(
            result,
            nameof(RefreshRequest.RefreshToken),
            Messages.Service("InvalidRefreshToken")
        );
    }

    [Test]
    public async Task ALogoutDeletesTheRefreshToken()
    {
        SeedUser("user@example.com");
        SessionResponse session = await LoginAsync("user@example.com");

        Result result = await _service.LogoutAsync(new()
        {
            RefreshToken = session.RefreshToken
        });

        ResultAssert.IsSuccess(result);
        Assert.That(_tokens.Entities, Is.Empty);
    }

    [TestCase(null)]
    [TestCase("too-short")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public async Task ALogoutWithoutAValidRefreshTokenStillSucceeds(string? refreshToken)
    {
        SeedUser("user@example.com");
        await LoginAsync("user@example.com");

        Result result = await _service.LogoutAsync(new()
        {
            RefreshToken = refreshToken
        });

        ResultAssert.IsSuccess(result);
        Assert.That(
            _tokens.Entities,
            Has.Count.EqualTo(1),
            "The tokens of other sessions must remain."
        );
    }

    [Test]
    public async Task AForgottenPasswordRequestEmailsAShortLivedResetToken()
    {
        User user = SeedUser("user@example.com");

        string plainToken = await RequestPasswordResetAsync(" USER@example.com ");

        Token storedToken = _tokens.Created.Single();
        SentEmail email = _sentEmails.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(email.Kind, Is.EqualTo("reset"));
            Assert.That(email.Address, Is.EqualTo(user.Email));
            Assert.That(storedToken.Hash, Is.Not.EqualTo(plainToken));
            Assert.That(storedToken.Type, Is.EqualTo(ETokenType.PasswordReset));
            Assert.That(storedToken.UserId, Is.EqualTo(user.Id));
            Assert.That(
                storedToken.ExpiryAt,
                Is.EqualTo(
                    DateTime.UtcNow.AddMinutes(Expirations.PasswordResetMinutes)
                ).Within(Tolerance)
            );
            Assert.That(email.CommittedBeforeSend, Is.True);
        }
    }

    [Test]
    public async Task AnUnknownEmailSucceedsWithoutCreatingAResetTokenOrSendingAnEmail()
    {
        SeedUser("user@example.com");

        Result result = await _service.ForgotPasswordAsync(new()
        {
            Email = "nobody@example.com"
        });

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_tokens.Created, Is.Empty);
            Assert.That(_sentEmails, Is.Empty);
        }
    }

    [Test]
    public async Task TheResetTokenSetsANewPasswordOnce()
    {
        User user = SeedUser("user@example.com");
        string token = await RequestPasswordResetAsync(user.Email);

        Result first = await _service.ResetPasswordAsync(new()
        {
            Token = token,
            Password = NewPassword,
            ConfirmPassword = NewPassword
        });
        Result second = await _service.ResetPasswordAsync(new()
        {
            Token = token,
            Password = Password,
            ConfirmPassword = Password
        });

        ResultAssert.IsSuccess(first);
        ResultAssert.HasError(
            second,
            nameof(ResetPasswordRequest.Token),
            Messages.Service("InvalidPasswordResetToken")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, NewPassword),
                Is.Not.EqualTo(PasswordVerificationResult.Failed)
            );
            Assert.That(
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, Password),
                Is.EqualTo(PasswordVerificationResult.Failed)
            );
        }
    }

    [Test]
    public async Task AnExpiredResetTokenIsRejected()
    {
        User user = SeedUser("user@example.com");
        string token = await RequestPasswordResetAsync(user.Email);
        string originalHash = user.PasswordHash;
        _tokens.Entities.Single().ExpiryAt = DateTime.UtcNow.AddSeconds(-1);

        Result result = await _service.ResetPasswordAsync(new()
        {
            Token = token,
            Password = NewPassword,
            ConfirmPassword = NewPassword
        });

        ResultAssert.HasError(
            result,
            nameof(ResetPasswordRequest.Token),
            Messages.Service("InvalidPasswordResetToken")
        );
        Assert.That(user.PasswordHash, Is.EqualTo(originalHash));
    }
}
