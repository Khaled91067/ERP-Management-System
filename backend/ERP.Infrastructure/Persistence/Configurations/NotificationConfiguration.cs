namespace ERP.Infrastructure.Persistence.Configurations;

using ERP.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");

        builder.Property(n => n.UserId)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(n => n.Type)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(n => n.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(n => n.Message)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(n => n.ActionRoute)
            .HasMaxLength(200);

        builder.Property(n => n.ReferenceKey)
            .HasMaxLength(150);

        builder.Property(n => n.IsRead)
            .HasDefaultValue(false);

        builder.HasIndex(n => n.UserId);

        builder.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });

        builder.HasIndex(n => new { n.UserId, n.ReferenceKey })
            .HasFilter("[ReferenceKey] IS NOT NULL AND [IsRead] = 0");
    }
}
