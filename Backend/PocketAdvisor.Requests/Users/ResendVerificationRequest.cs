namespace PocketAdvisor.Requests.Users;

/// <summary>
/// The request model for sending a new email verification email.
/// </summary>
public sealed class ResendVerificationRequest
{
    /// <summary>
    /// The email address of the user requesting a new verification email.
    /// </summary>
    public string? Email { get; set; }
}
