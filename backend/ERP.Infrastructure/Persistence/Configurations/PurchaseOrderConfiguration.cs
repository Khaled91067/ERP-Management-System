
namespace ERP.Infrastructure.Persistence.Configurations
{
    using ERP.Domain.Purchasing.PurchaseOrders;
    using ERP.Infrastructure.Identity;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class PurchaseOrderConfiguration
    : IEntityTypeConfiguration<PurchaseOrder>
    {
        public void Configure(
            EntityTypeBuilder<PurchaseOrder> builder)
        {
            builder.Property(po => po.Status)
                .HasConversion<string>()
                .HasMaxLength(50);

            builder.HasOne(po => po.Supplier)
                .WithMany(s => s.PurchaseOrders)
                .HasForeignKey(po => po.SupplierId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(po => po.ApprovedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(po => po.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(po => po.PurchaseOrderLines)
                .WithOne(pl => pl.PurchaseOrder)
                .HasForeignKey(pl => pl.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Property(po => po.RowVersion)
                .IsRowVersion();
        }
    }
}
