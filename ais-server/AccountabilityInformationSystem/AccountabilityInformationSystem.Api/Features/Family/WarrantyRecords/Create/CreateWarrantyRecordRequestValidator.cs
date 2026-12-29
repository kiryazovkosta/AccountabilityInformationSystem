using AccountabilityInformationSystem.Api.Shared.Constants;
using FluentValidation;
using AccountabilityInformationSystem.Api.Shared.Extensions;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;

internal sealed class CreateWarrantyRecordRequestValidator : AbstractValidator<CreateWarrantyRecordRequest>
{
    public CreateWarrantyRecordRequestValidator()
    {
        RuleFor(x => x.WarrantyBrandId)
            .NotEmpty()
            .MaximumLength(EntitiesConstants.IdMaxLength);

        RuleFor(x => x.Model)
            .NotEmpty()
            .MaximumLength(EntitiesConstants.WarrantyRecord.ModelMaxLength)
            .WithMessage($"Model must not exceed {EntitiesConstants.WarrantyRecord.ModelMaxLength} characters.");

        RuleFor(x => x.PurchaseDate)
            .NotEmpty()
            .InclusiveBetween(EntitiesConstants.WarrantyRecord.PurchaseDateMin, EntitiesConstants.WarrantyRecord.PurchaseDateMax)
            .WithMessage($"Purchase date must be between {EntitiesConstants.WarrantyRecord.PurchaseDateMin:yyyy-MM-dd} and {EntitiesConstants.WarrantyRecord.PurchaseDateMax:yyyy-MM-dd}.");

        RuleFor(x => x.Receipt)
            .MaxFileSize(2 * 1024 * 1024)
            .AllowedExtensions([".jpg", ".jpeg", ".png", ".pdf"])
            .AllowedContentTypes(["image/jpeg", "image/png", "application/pdf"])
            .HasMatchingFileSignature(["image/jpeg", "image/png", "application/pdf"]);

        RuleFor(x => x.FrontImage)
            .MaxFileSize(2 * 1024 * 1024)
            .AllowedExtensions([".jpg", ".jpeg", ".png"])
            .AllowedContentTypes(["image/jpeg", "image/png"])
            .HasMatchingFileSignature(["image/jpeg", "image/png"]);

        RuleFor(x => x.BackImage)
            .MaxFileSize(2 * 1024 * 1024)
            .AllowedExtensions([".jpg", ".jpeg", ".png" ])
            .AllowedContentTypes(["image/jpeg", "image/png"])
            .HasMatchingFileSignature(["image/jpeg", "image/png"]);

        RuleFor(x => x.Duration)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Duration must be at least 1 month.")
            .LessThanOrEqualTo(EntitiesConstants.WarrantyRecord.DurationMaxMonths)
            .WithMessage($"Duration must not exceed {EntitiesConstants.WarrantyRecord.DurationMaxMonths} months.");
    }
}
