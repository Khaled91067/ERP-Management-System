
namespace ERP.Infrastructure.Persistence;

using System.Linq.Expressions;

using ERP.Application.Abstractions.Common;
using ERP.Domain.AuditLogs;
using ERP.Domain.Catalog.Categories;
using ERP.Domain.Catalog.Products;
using ERP.Domain.HR.Departments;
using ERP.Domain.HR.Employees;
using ERP.Domain.Identity.Users;
using ERP.Domain.Notifications;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Purchasing.Suppliers;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;
using ERP.Domain.Shared.Abstractions;
using ERP.Domain.Shared.ValueObjects;
using ERP.Domain.Webhooks;
using ERP.Infrastructure.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    private readonly ICurrentUserService? _currentUserService;
    private bool _isSavingAuditLogs;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService? currentUserService = null) : base(options)
    {
        _currentUserService = currentUserService;
    }

    public DbSet<AuditLog> AuditLogs { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<Department> Departments { get; set; }
    public DbSet<Employee> Employees { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<InvoiceLine> InvoiceLines { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderLine> OrderLines { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<PurchaseOrderLine> PurchaseOrderLines { get; set; }
    public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
    public DbSet<Supplier> Suppliers { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<WebhookEndpoint> WebhookEndpoints { get; set; }
    public DbSet<WebhookDelivery> WebhookDeliveries { get; set; }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<Money>()
            .HaveConversion<MoneyConverter>()
            .HavePrecision(18, 2);

        configurationBuilder.Properties<Email>()
            .HaveConversion<EmailConverter>()
            .HaveMaxLength(256);
    }

    private sealed class MoneyConverter() : ValueConverter<Money, decimal>(
        m => m.Amount,
        v => new Money(v));

    private sealed class EmailConverter() : ValueConverter<Email, string>(
        e => e.Value,
        v => new Email(v));
   
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<int>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<int>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<int>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<int>>().ToTable("UserTokens");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(
                    Expression.Equal(
                        Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)),
                        Expression.Constant(false)),
                    parameter);
                builder.Entity(entityType.ClrType).HasQueryFilter(filter);
            }
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_isSavingAuditLogs)
        {
            return await base.SaveChangesAsync(cancellationToken);
        }

        var deferredAudits = PrepareAuditEntries();

        if (deferredAudits.Count > 0 && Database.CurrentTransaction is null && Database.IsRelational())
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            var result = await base.SaveChangesAsync(cancellationToken);

            _isSavingAuditLogs = true;
            try
            {
                AuditLogs.AddRange(deferredAudits.Select(a => a.ToAuditLog()));
                await base.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                _isSavingAuditLogs = false;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }

        var saveResult = await base.SaveChangesAsync(cancellationToken);

        if (deferredAudits.Count > 0)
        {
            _isSavingAuditLogs = true;
            try
            {
                AuditLogs.AddRange(deferredAudits.Select(a => a.ToAuditLog()));
                await base.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                _isSavingAuditLogs = false;
            }
        }

        return saveResult;
    }

    public override int SaveChanges()
    {
        if (_isSavingAuditLogs)
        {
            return base.SaveChanges();
        }

        var deferredAudits = PrepareAuditEntries();

        if (deferredAudits.Count > 0 && Database.CurrentTransaction is null && Database.IsRelational())
        {
            using var transaction = Database.BeginTransaction();
            var result = base.SaveChanges();

            _isSavingAuditLogs = true;
            try
            {
                AuditLogs.AddRange(deferredAudits.Select(a => a.ToAuditLog()));
                base.SaveChanges();
            }
            finally
            {
                _isSavingAuditLogs = false;
            }

            transaction.Commit();
            return result;
        }

        var saveResult = base.SaveChanges();

        if (deferredAudits.Count > 0)
        {
            _isSavingAuditLogs = true;
            try
            {
                AuditLogs.AddRange(deferredAudits.Select(a => a.ToAuditLog()));
                base.SaveChanges();
            }
            finally
            {
                _isSavingAuditLogs = false;
            }
        }

        return saveResult;
    }

    private List<PendingAuditEntry> PrepareAuditEntries()
    {
        OnBeforeSaving();

        var pendingAudits = AuditTrailBuilder.CaptureEntries(
            ChangeTracker,
            _currentUserService?.UserId,
            _currentUserService?.UserName);

        var immediateAudits = pendingAudits.Where(a => !a.HasTemporaryKey).ToList();
        if (immediateAudits.Count > 0)
        {
            AuditLogs.AddRange(immediateAudits.Select(a => a.ToAuditLog()));
        }

        return pendingAudits.Where(a => a.HasTemporaryKey).ToList();
    }

    private void OnBeforeSaving()
    {
        var hasMutatedAuditLogs = ChangeTracker.Entries<AuditLog>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted);
        if (hasMutatedAuditLogs)
        {
            throw new InvalidOperationException("Audit logs are immutable and cannot be modified or deleted.");
        }

        var currentUserId = _currentUserService?.UserId ?? _currentUserService?.UserName;
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = currentUserId;
                    break;
                case EntityState.Modified:
                    entry.Entity.LastModifiedAt = now;
                    entry.Entity.LastModifiedBy = currentUserId;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAt = now;
                entry.Entity.DeletedBy = currentUserId;
            }
        }
    }
}
