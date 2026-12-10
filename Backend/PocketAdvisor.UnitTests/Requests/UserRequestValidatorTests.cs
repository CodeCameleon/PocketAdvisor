using FluentValidation.TestHelper;
using NUnit.Framework;
using PocketAdvisor.Requests.Users;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Requests;

[TestFixture]
public sealed class UserRequestValidatorTests
{
    private const string ValidEmail = "user@example.com";

    private const string StrongPassword = "Str0ng!Pass";

    // A token is the Base64 form of 32 random bytes, which is always 44 characters long.
    private static readonly string ValidToken = Convert.ToBase64String(new byte[32]);

    private readonly CreateUserRequestValidator _createUserValidator = new();

    private readonly ForgotPasswordRequestValidator _forgotPasswordValidator = new();

    private readonly LoginRequestValidator _loginValidator = new();

    private readonly RefreshRequestValidator _refreshValidator = new();

    private readonly ResendVerificationRequestValidator _resendVerificationValidator = new();

    private readonly ResetPasswordRequestValidator _resetPasswordValidator = new();

    private readonly VerifyEmailRequestValidator _verifyEmailValidator = new();

    /// <summary>
    /// Generates an email address of the given length.
    /// </summary>
    /// <param name="length">The target length of the email address, including the domain.</param>
    /// <returns>The created email address.</returns>
    private static string EmailOfLength(int length)
    {
        const string Domain = "@example.com";

        return new string('a', length - Domain.Length) + Domain;
    }

    /// <summary>
    /// Turns a test case argument into a token. The test cases cannot hold
    /// computed strings, so the lengths are given as numbers.
    /// </summary>
    /// <param name="token">The test case argument to convert.</param>
    /// <returns>
    /// The token string, or <see langword="null" /> if
    /// the argument was <see langword="null" />.
    /// </returns>
    private static string? TokenFrom(object? token)
    {
        return token switch
        {
            int length => new('A', length),
            _ => (string?)token
        };
    }

    [Test]
    public void AValidRegistrationPasses()
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheEmailIsRequiredForRegistration(string? email)
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = email,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailRequired"));
    }

    [TestCase("not-an-email")]
    [TestCase("user.example.com")]
    public void AMalformedEmailIsRejectedForRegistration(string email)
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = email,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailInvalid"));
    }

    [Test]
    public void AnEmailOfOneHundredCharactersIsAcceptedForRegistration()
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = EmailOfLength(100),
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void AnEmailLongerThanOneHundredCharactersIsRejectedForRegistration()
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = EmailOfLength(101),
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailTooLong"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void ThePasswordIsRequiredForRegistration(string? password)
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = password,
            ConfirmPassword = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordRequired"));
    }

    [TestCase("Sh0rt!x", Description = "Only seven characters")]
    [TestCase("nouppercase1!", Description = "No upper-case letter")]
    [TestCase("NOLOWERCASE1!", Description = "No lower-case letter")]
    [TestCase("NoDigitsHere!", Description = "No digit")]
    [TestCase("NoSpecial123", Description = "No special character")]
    public void AWeakPasswordIsRejectedForRegistration(string password)
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = password,
            ConfirmPassword = password
        }).ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordTooWeak"));
    }

    [TestCase("Abcdef1!", Description = "Exactly eight characters")]
    [TestCase("Árvíztűrő1!", Description = "Accented letters count as letters")]
    [TestCase("Pass word 1", Description = "A space counts as a special character")]
    public void AStrongPasswordIsAcceptedForRegistration(string password)
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = password,
            ConfirmPassword = password
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void APasswordOfOneHundredCharactersIsAcceptedForRegistration()
    {
        string password = StrongPassword + new string('x', 100 - StrongPassword.Length);

        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = password,
            ConfirmPassword = password
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void APasswordLongerThanOneHundredCharactersIsRejectedForRegistration()
    {
        string password = StrongPassword + new string('x', 101 - StrongPassword.Length);

        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = password,
            ConfirmPassword = password
        }).ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordTooLong"));
    }

    [Test]
    public void ThePasswordConfirmationIsRequiredForRegistration()
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = StrongPassword,
            ConfirmPassword = null
        }).ShouldHaveValidationErrorFor(r =>
            r.ConfirmPassword
        ).WithErrorMessage(Messages.Request("ConfirmPasswordRequired"));
    }

    [Test]
    public void AMismatchingPasswordConfirmationIsRejectedForRegistration()
    {
        _createUserValidator.TestValidate(new CreateUserRequest
        {
            Email = ValidEmail,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword + "x"
        }).ShouldHaveValidationErrorFor(r =>
            r.ConfirmPassword
        ).WithErrorMessage(Messages.Request("ConfirmPasswordMismatch"));
    }

    [Test]
    public void AValidLoginPasses()
    {
        _loginValidator.TestValidate(new LoginRequest
        {
            Email = ValidEmail,
            Password = StrongPassword
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TheLoginDoesNotCheckPasswordStrength()
    {
        // Users whose password was set under an older policy must still be able to log in.
        _loginValidator.TestValidate(new LoginRequest
        {
            Email = ValidEmail,
            Password = "weak"
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TheLoginRequiresTheEmailAndThePassword()
    {
        TestValidationResult<LoginRequest> result = _loginValidator.TestValidate(new LoginRequest());

        result.ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailRequired"));
        result.ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordRequired"));
    }

    [Test]
    public void TheLoginRejectsAMalformedEmail()
    {
        _loginValidator.TestValidate(new LoginRequest
        {
            Email = "not-an-email",
            Password = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailInvalid"));
    }

    [Test]
    public void TheLoginRejectsAPasswordLongerThanOneHundredCharacters()
    {
        _loginValidator.TestValidate(new LoginRequest
        {
            Email = ValidEmail,
            Password = new('a', 101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordTooLong"));
    }

    [Test]
    public void AValidForgotPasswordRequestPasses()
    {
        _forgotPasswordValidator.TestValidate(new ForgotPasswordRequest
        {
            Email = ValidEmail
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null, "EmailRequired")]
    [TestCase("", "EmailRequired")]
    [TestCase("not-an-email", "EmailInvalid")]
    public void TheForgotPasswordRequestNeedsAValidEmail(string? email, string expectedMessage)
    {
        _forgotPasswordValidator.TestValidate(new ForgotPasswordRequest
        {
            Email = email
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request(expectedMessage));
    }

    [Test]
    public void AValidResendVerificationRequestPasses()
    {
        _resendVerificationValidator.TestValidate(new ResendVerificationRequest
        {
            Email = ValidEmail
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null, "EmailRequired")]
    [TestCase("", "EmailRequired")]
    [TestCase("not-an-email", "EmailInvalid")]
    public void TheResendVerificationRequestNeedsAValidEmail(string? email, string expectedMessage)
    {
        _resendVerificationValidator.TestValidate(new ResendVerificationRequest
        {
            Email = email
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request(expectedMessage));
    }

    [Test]
    public void AnEmailLongerThanOneHundredCharactersIsRejectedForResendVerification()
    {
        _resendVerificationValidator.TestValidate(new ResendVerificationRequest
        {
            Email = EmailOfLength(101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Email
        ).WithErrorMessage(Messages.Request("EmailTooLong"));
    }

    [Test]
    public void AValidRefreshTokenPasses()
    {
        _refreshValidator.TestValidate(new RefreshRequest
        {
            RefreshToken = ValidToken
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null, "RefreshTokenRequired")]
    [TestCase("", "RefreshTokenRequired")]
    [TestCase(43, "RefreshTokenTooShort")]
    [TestCase(45, "RefreshTokenTooLong")]
    public void TheRefreshTokenMustHaveExactlyFortyFourCharacters(object? token, string expectedMessage)
    {
        _refreshValidator.TestValidate(new RefreshRequest
        {
            RefreshToken = TokenFrom(token)
        }).ShouldHaveValidationErrorFor(r =>
            r.RefreshToken
        ).WithErrorMessage(Messages.Request(expectedMessage));
    }

    [Test]
    public void AValidEmailVerificationTokenPasses()
    {
        _verifyEmailValidator.TestValidate(new VerifyEmailRequest
        {
            Token = ValidToken
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null, "EmailVerificationTokenRequired")]
    [TestCase("", "EmailVerificationTokenRequired")]
    [TestCase(43, "EmailVerificationTokenTooShort")]
    [TestCase(45, "EmailVerificationTokenTooLong")]
    public void TheEmailVerificationTokenMustHaveExactlyFortyFourCharacters(object? token, string expectedMessage)
    {
        _verifyEmailValidator.TestValidate(new VerifyEmailRequest
        {
            Token = TokenFrom(token)
        }).ShouldHaveValidationErrorFor(r =>
            r.Token
        ).WithErrorMessage(Messages.Request(expectedMessage));
    }

    [Test]
    public void AValidPasswordResetPasses()
    {
        _resetPasswordValidator.TestValidate(new ResetPasswordRequest
        {
            Token = ValidToken,
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null, "PasswordResetTokenRequired")]
    [TestCase("", "PasswordResetTokenRequired")]
    [TestCase(43, "PasswordResetTokenTooShort")]
    [TestCase(45, "PasswordResetTokenTooLong")]
    public void ThePasswordResetTokenMustHaveExactlyFortyFourCharacters(object? token, string expectedMessage)
    {
        _resetPasswordValidator.TestValidate(new ResetPasswordRequest
        {
            Token = TokenFrom(token),
            Password = StrongPassword,
            ConfirmPassword = StrongPassword
        }).ShouldHaveValidationErrorFor(r =>
            r.Token
        ).WithErrorMessage(Messages.Request(expectedMessage));
    }

    [Test]
    public void TheNewPasswordMustBeStrongForAReset()
    {
        _resetPasswordValidator.TestValidate(new ResetPasswordRequest
        {
            Token = ValidToken,
            Password = "password",
            ConfirmPassword = "password"
        }).ShouldHaveValidationErrorFor(r =>
            r.Password
        ).WithErrorMessage(Messages.Request("PasswordTooWeak"));
    }

    [Test]
    public void TheNewPasswordMustBeConfirmedForAReset()
    {
        _resetPasswordValidator.TestValidate(new ResetPasswordRequest
        {
            Token = ValidToken,
            Password = StrongPassword,
            ConfirmPassword = "Different1!"
        }).ShouldHaveValidationErrorFor(r =>
            r.ConfirmPassword
        ).WithErrorMessage(Messages.Request("ConfirmPasswordMismatch"));
    }
}
