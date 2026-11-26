namespace ERP.Infrastructure.Persistence.Configurations
{
    using ERP.Infrastructure.Identity;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class RoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
    {
        public void Configure(EntityTypeBuilder<ApplicationRole> builder)
        {
            builder.Property(r => r.Permissions)
                .IsRequired()
                .HasDefaultValue("[]");

            builder.HasIndex(r => r.NormalizedName)
                .HasDatabaseName("RoleNameIndex")
                .IsUnique()
                .HasFilter("[NormalizedName] IS NOT NULL AND [IsDeleted] = 0");
        }
    }
}
