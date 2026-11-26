namespace ERP.Infrastructure.Persistence.Configurations;

using ERP.Domain.Purchasing.PurchaseOrders;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
    {
        builder.HasOne(pl => pl.Product)
            .WithMany(p => p.PurchaseOrderLines)
            .HasForeignKey(pl => pl.ProductId)
            .OnDelete(DeleteBehavior.NoAction);


    }
}
