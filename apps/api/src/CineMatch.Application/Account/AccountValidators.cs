using CineMatch.Application.Auth;
using CineMatch.Domain.Common;
using FluentValidation;

namespace CineMatch.Application.Account;

internal static class PasswordRules
{
    /// <summary>The same rule set as registration, so a password valid there is valid here.</summary>
    public static IRuleBuilderOptions<T, string> Strong<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .Length(RegisterRequestValidator.MinPasswordLength, 128)
        .Matches("[A-Za-z]").WithMessage("Password must contain a letter.")
        .Matches("[0-9]").WithMessage("Password must contain a digit.");
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator() => RuleFor(x => x.DisplayName)
        .NotEmpty().Length(2, 50).Must(ContentFilter.IsAllowed).WithMessage(ContentFilter.Message);
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).Strong()
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must differ from the current one.");
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.NewPassword).Strong();
    }
}

public sealed class DeleteAccountRequestValidator : AbstractValidator<DeleteAccountRequest>
{
    public DeleteAccountRequestValidator() => RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
}
