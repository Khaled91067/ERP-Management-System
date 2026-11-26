

namespace ERP.Infrastructure.Persistence.Configurations
{
    using ERP.Domain.Catalog.Products;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class ProductConfiguration: IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder.Property(p => p.Name)
                   .IsRequired()
                   .HasMaxLength(200);

            builder.Property(p => p.Sku)
                   .IsRequired()
                   .HasMaxLength(50);

            builder.HasIndex(p => p.Sku)
                   .IsUnique()
                   .HasFilter("[IsDeleted] = 0");

            builder.HasOne(p => p.Category)
                   .WithMany(c => c.Products)
                   .HasForeignKey(p => p.CategoryId)
                   .OnDelete(DeleteBehavior.NoAction);

            builder.Property(p => p.RowVersion)
                   .IsRowVersion();

            builder.Navigation(p => p.OrderLines)
                   .HasField("_orderLineList")
                   .UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.Navigation(p => p.PurchaseOrderLines)
                   .HasField("_purchaseOrderLineList")
                   .UsePropertyAccessMode(PropertyAccessMode.Field);
        }
    }
}
