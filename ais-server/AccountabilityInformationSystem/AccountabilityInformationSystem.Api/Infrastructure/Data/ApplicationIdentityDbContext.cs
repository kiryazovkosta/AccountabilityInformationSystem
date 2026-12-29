using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data;

public sealed class ApplicationIdentityDbContext(DbContextOptions<ApplicationIdentityDbContext> options)
    : IdentityDbContext(options), IDataProtectionKeyContext
{
    public DbSet<RefreshToken> RefreshTokens { get; set; }

    /// <summary>
    /// ASP.NET Core data protection key ring (AIS-007). The keys encrypt the stored authenticator secrets,
    /// so they live in the database next to them instead of on the App Service file system.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(SchemasConstants.Identity);

        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .IsRequired()
                .HasMaxLength(EntitiesConstants.IdMaxLength);

            entity.Property(e => e.UserId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(e => e.Token)
                .IsRequired()
                .HasMaxLength(EntitiesConstants.TokenMaxlength);

            entity.HasIndex(e => e.Token).IsUnique();

            entity.Property(e => e.PreviousToken)
                .HasMaxLength(EntitiesConstants.TokenMaxlength);

            entity.HasIndex(e => e.PreviousToken);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
