namespace ERP.Infrastructure.Persistence.Configurations
{
    using ERP.Domain.Purchasing.Suppliers;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
    {
        public void Configure(EntityTypeBuilder<Supplier> builder)
        {
            builder.Property(s => s.CompanyName)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(s => s.ContactName)
                .HasMaxLength(200);

            builder.Property(s => s.Phone)
                .HasMaxLength(30);

            builder.Property(s => s.PaymentTerms)
                .HasMaxLength(500);

            builder.HasIndex(s => s.Email)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");
        }
    }
}
