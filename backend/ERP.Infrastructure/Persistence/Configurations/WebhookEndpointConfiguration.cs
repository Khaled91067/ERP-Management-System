namespace ERP.Infrastructure.Persistence.Configurations;

using ERP.Domain.Webhooks;

public sealed class WebhookEndpointConfiguration : IEntityTypeConfiguration<WebhookEndpoint>
{
    public void Configure(EntityTypeBuilder<WebhookEndpoint> builder)
    {
        builder.ToTable("WebhookEndpoints");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Url)
            .IsRequired()
            .HasMaxLength(2048);

        builder.Property(e => e.Description)
            .HasMaxLength(500);

        builder.Property(e => e.EventTypesJson)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(e => e.EncryptedSecret)
            .IsRequired()
            .HasMaxLength(2048);

        builder.Property(e => e.DisabledReason)
            .HasMaxLength(500);

        builder.Property(e => e.RowVersion)
            .IsRowVersion();

        builder.HasIndex(e => e.IsEnabled);
    }
}
