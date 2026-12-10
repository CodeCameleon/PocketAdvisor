using FluentValidation;
using PocketAdvisor.Requests.Resources;

namespace PocketAdvisor.Requests.Users;

/// <summary>
/// The validator for the <see cref="ResendVerificationRequest" /> model.
/// </summary>
public sealed class ResendVerificationRequestValidator
    : AbstractValidator<ResendVerificationRequest>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResendVerificationRequestValidator" /> class.
    /// </summary>
    public ResendVerificationRequestValidator()
    {
        RuleFor(rvr => rvr.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(ValidationMessages.EmailRequired)
            .MaximumLength(100).WithMessage(ValidationMessages.EmailTooLong)
            .EmailAddress().WithMessage(ValidationMessages.EmailInvalid);
    }
}
