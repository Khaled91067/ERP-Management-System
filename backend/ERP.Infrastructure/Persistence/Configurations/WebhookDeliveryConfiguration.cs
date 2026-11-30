namespace ERP.Infrastructure.Persistence.Configurations;

using ERP.Domain.Webhooks;

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> builder)
    {
        builder.ToTable("WebhookDeliveries");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.EventId)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(d => d.EventType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(d => d.PayloadJson)
            .IsRequired();

        builder.Property(d => d.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(d => d.LastError)
            .HasMaxLength(1000);

        builder.HasIndex(d => d.EventId)
            .IsUnique();

        builder.HasIndex(d => new { d.Status, d.NextAttemptAt });

        builder.HasIndex(d => new { d.WebhookEndpointId, d.CreatedAt });

        builder.HasOne(d => d.WebhookEndpoint)
            .WithMany(e => e.Deliveries)
            .HasForeignKey(d => d.WebhookEndpointId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
