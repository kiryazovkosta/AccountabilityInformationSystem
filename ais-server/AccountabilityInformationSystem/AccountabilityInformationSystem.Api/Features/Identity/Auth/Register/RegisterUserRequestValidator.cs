using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;

internal sealed class RegisterUserRequestValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty()
            .WithMessage("Username is required.")
            .MaximumLength(EntitiesConstants.UsernameMaxLength)
            .WithMessage($"Username must not exceed {EntitiesConstants.UsernameMaxLength} characters.");

        RuleFor(x => x.Email)
            .NotEmpty()
            .WithMessage("Email is required.")
            .EmailAddress()
            .WithMessage("A valid email address is required.")
            .MaximumLength(EntitiesConstants.EmailMaxLength)
            .WithMessage($"Email must not exceed {EntitiesConstants.EmailMaxLength} characters.");

        RuleFor(x => x.FirstName)
            .NotEmpty()
            .WithMessage("First name is required.")
            .MaximumLength(EntitiesConstants.FirstNameMaxLength)
            .WithMessage($"First name must not exceed {EntitiesConstants.FirstNameMaxLength} characters.")
            .Matches(EntitiesConstants.PersonNamePattern)
            .WithMessage(PersonNameMessage("First name"));

        RuleFor(x => x.MiddleName)
            .MaximumLength(EntitiesConstants.MiddleNameMaxLength)
            .WithMessage($"Middle name must not exceed {EntitiesConstants.MiddleNameMaxLength} characters.")
            .Matches(EntitiesConstants.PersonNamePattern)
            .WithMessage(PersonNameMessage("Middle name"))
            .When(x => !string.IsNullOrEmpty(x.MiddleName));

        RuleFor(x => x.LastName)
            .NotEmpty()
            .WithMessage("Last name is required.")
            .MaximumLength(EntitiesConstants.LastNameMaxLength)
            .WithMessage($"Last name must not exceed {EntitiesConstants.LastNameMaxLength} characters.")
            .Matches(EntitiesConstants.PersonNamePattern)
            .WithMessage(PersonNameMessage("Last name"));

        RuleFor(x => x.Image)
            .MaximumLength(EntitiesConstants.ImageMaxLength)
            .WithMessage($"Image must not exceed {EntitiesConstants.ImageMaxLength} characters.")
            .MustBeHttpsUrl("Image");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("Password is required.")
            .MustFollowPasswordPolicy();

        RuleFor(x => x.ConfirmPassword)
            .NotEmpty()
            .WithMessage("Confirm password is required.")
            .Equal(x => x.Password)
            .WithMessage("Passwords do not match.");
    }

    private static string PersonNameMessage(string field) =>
        $"{field} may only contain letters, spaces, hyphens, apostrophes and dots.";
}
