using AccountabilityInformationSystem.Api.Domain.Entities.Excise;
using AccountabilityInformationSystem.Api.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data.Configurations.Excise;

public sealed class CnCodeConfiguration : IEntityTypeConfiguration<CnCode>
{
    public void Configure(EntityTypeBuilder<CnCode> builder)
    {
        builder.ToTable("CnCodes", "excise");

        builder.HasKey(cn => cn.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .HasMaxLength(EntitiesConstants.IdMaxLength);

        builder.Property(e => e.Code)
            .IsRequired()
            .HasMaxLength(EntitiesConstants.CnCodeConstants.CodeLength);

        builder.HasIndex(e => e.Code)
            .IsUnique();

        builder.Property(e => e.DescriptionBg)
            .IsRequired()
            .HasMaxLength(EntitiesConstants.ExciseDescriptionMaxLength);

        builder.Property(e => e.DescriptionEn)
            .IsRequired()
            .HasMaxLength(EntitiesConstants.ExciseDescriptionMaxLength);

        builder.Property(e => e.CreatedBy)
            .HasMaxLength(EntitiesConstants.CreatedByMaxLength);

        builder.Property(e => e.ModifiedBy)
            .HasMaxLength(EntitiesConstants.ModifiedByMaxLength)
            .IsRequired(false);

        builder.HasMany(e => e.Products)
            .WithOne(e => e.CnCode)
            .HasForeignKey(e => e.CnCodeId)
            .IsRequired(false);
    }
}
