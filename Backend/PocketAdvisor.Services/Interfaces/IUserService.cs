using FluentResults;
using PocketAdvisor.Requests.Users;
using PocketAdvisor.Responses.Users;

namespace PocketAdvisor.Services.Interfaces;

/// <summary>
/// Defines the service interface for performing operations related to users.
/// </summary>
public interface IUserService
    : IBaseService
{
    /// <summary>
    /// Creates a new user in the system and sends out the email verification email asynchronously.
    /// </summary>
    /// <param name="request">The data of the user to create.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" /> indicating the success or failure of the operation.
    /// </returns>
    Task<Result> CreateUserAsync(CreateUserRequest request);

    /// <summary>
    /// Generates a password reset token for the given email address and sends out
    /// the password reset email asynchronously.
    /// </summary>
    /// <param name="request">The email address of the user requesting a password reset.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" /> indicating the success or failure of the operation.
    /// </returns>
    Task<Result> ForgotPasswordAsync(ForgotPasswordRequest request);

    /// <summary>
    /// Authenticates a user and issues a JSON Web Token and refresh token asynchronously.
    /// </summary>
    /// <param name="request">The credentials of the user to authenticate.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result{TValue}" /> indicating the success or failure of the operation.
    /// If successful, the result contains the issued <see cref="SessionResponse" />.
    /// </returns>
    Task<Result<SessionResponse>> LoginAsync(LoginRequest request);

    /// <summary>
    /// Revokes the given refresh token, ending the session it belongs asynchronously.
    /// </summary>
    /// <param name="request">The refresh token presented by the client.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" />, which is always successful. Regardless if the refresh token was valid or not.
    /// </returns>
    Task<Result> LogoutAsync(RefreshRequest request);

    /// <summary>
    /// Validates a refresh token, rotates it, and issues a new JSON Web Token and refresh token asynchronously.
    /// </summary>
    /// <param name="request">The refresh token presented by the client.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result{TValue}" /> indicating the success or failure of the operation.
    /// If successful, the result contains the newly issued <see cref="SessionResponse" />.
    /// </returns>
    Task<Result<SessionResponse>> RefreshAsync(RefreshRequest request);

    /// <summary>
    /// Generates a new email verification token for the given email address, revoking the previous ones,
    /// and sends out the email verification email asynchronously.
    /// </summary>
    /// <param name="request">The email address of the user requesting a new verification email.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" /> indicating the success or failure of the operation.
    /// </returns>
    Task<Result> ResendVerificationAsync(ResendVerificationRequest request);

    /// <summary>
    /// Resets the password of a user using the supplied password reset token asynchronously.
    /// </summary>
    /// <param name="request">The password reset token and the new password presented by the client.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" /> indicating the success or failure of the operation.
    /// </returns>
    Task<Result> ResetPasswordAsync(ResetPasswordRequest request);

    /// <summary>
    /// Verifies the email address of a user using the supplied verification token asynchronously.
    /// </summary>
    /// <param name="request">The email verification token presented by the client.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains a
    /// <see cref="Result" /> indicating the success or failure of the operation.
    /// </returns>
    Task<Result> VerifyEmailAsync(VerifyEmailRequest request);
}
