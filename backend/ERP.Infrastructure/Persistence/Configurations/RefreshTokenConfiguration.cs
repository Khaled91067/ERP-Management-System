namespace ERP.Infrastructure.Persistence.Configurations
{
    using ERP.Domain.Identity.Users;
    using ERP.Infrastructure.Identity;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.Property(x => x.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            builder.HasIndex(x => x.TokenHash)
                .IsUnique();

            builder.HasIndex(x => x.TokenFamilyId);

            builder.Property(x => x.ReplacedByTokenHash)
                .HasMaxLength(64);

            builder.HasOne<ApplicationUser>()
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Property(x => x.RowVersion)
                .IsRowVersion();
        }
    }
}
