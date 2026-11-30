namespace ERP.Infrastructure.Persistence.Configurations;

using ERP.Domain.Sales.Invoices;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.Property(i => i.Status)
                .HasConversion<string>()
                .HasMaxLength(50);

        builder.HasOne(i => i.Customer)
               .WithMany(c => c.Invoices)
               .HasForeignKey(i => i.CustomerId)
               .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(i => i.Order)
               .WithMany(o => o.Invoices)
               .HasForeignKey(i => i.OrderId)
               .IsRequired(false)
               .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(i => i.OrderId)
               .IsUnique()
               .HasDatabaseName("UX_Invoices_OrderId_Active")
               .HasFilter("[OrderId] IS NOT NULL AND [IsDeleted] = 0 AND [Status] <> N'Cancelled'");

        builder.Property(i => i.RowVersion)
               .IsRowVersion();
    }
}
