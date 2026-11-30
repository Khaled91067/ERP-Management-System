namespace ERP.Infrastructure.Services;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Notifications;
using ERP.Domain.Shared.Constants;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class DailyMaintenanceBackgroundService : BackgroundService
{
    private static readonly TimeSpan DefaultInitialDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan DefaultRevokedTokenRetention = TimeSpan.FromDays(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DailyMaintenanceBackgroundService> _logger;
    private readonly TimeSpan _initialDelay;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _revokedTokenRetention;

    public DailyMaintenanceBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<DailyMaintenanceBackgroundService> logger)
        : this(scopeFactory, logger, DefaultInitialDelay, DefaultInterval, DefaultRevokedTokenRetention)
    {
    }

    internal DailyMaintenanceBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<DailyMaintenanceBackgroundService> logger,
        TimeSpan initialDelay,
        TimeSpan interval,
        TimeSpan revokedTokenRetention)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _initialDelay = initialDelay;
        _interval = interval;
        _revokedTokenRetention = revokedTokenRetention;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (_initialDelay > TimeSpan.Zero)
            {
                await Task.Delay(_initialDelay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunMaintenanceCycleAsync(stoppingToken);

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public async Task RunMaintenanceCycleAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var utcNow = DateTime.UtcNow;

            await using var scope = _scopeFactory.CreateAsyncScope();
            var invoiceRepository = scope.ServiceProvider.GetRequiredService<IInvoiceRepository>();
            var refreshTokenRepository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var notificationDispatcher = scope.ServiceProvider.GetService<INotificationDispatcher>();

            var overdueInvoices = await invoiceRepository.MarkOverdueSentInvoicesAsync(utcNow, cancellationToken);

            var deletedTokensCount = await refreshTokenRepository.DeleteExpiredOrOldRevokedAsync(
                utcNow,
                _revokedTokenRetention,
                cancellationToken);

            if (deletedTokensCount > 0)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            if (overdueInvoices.Count > 0)
            {
                await cacheService.RemoveByPrefixAsync(CacheKeys.Finance.InvoicesPrefix(), cancellationToken);
                foreach (var invoice in overdueInvoices)
                {
                    await cacheService.RemoveAsync(CacheKeys.Finance.InvoiceById(invoice.Id), cancellationToken);
                    if (notificationDispatcher is not null)
                    {
                        await notificationDispatcher.NotifyUsersWithPermissionAsync(
                            Permissions.Invoices.Pay,
                            NotificationType.InvoiceOverdue,
                            $"Invoice INV-{invoice.Id:D5} Overdue",
                            $"Invoice INV-{invoice.Id:D5} ({invoice.TotalAmount:N2} {CurrencyConstants.DefaultCurrency}) "
                            + $"passed its due date ({invoice.DueDate:yyyy-MM-dd}).",
                            actionRoute: "/invoices",
                            referenceKey: $"invoice-overdue-{invoice.Id}",
                            cancellationToken);
                    }
                }
            }

            _logger.LogInformation(
                "Daily maintenance cycle completed. Marked {OverdueCount} invoice(s) as overdue "
                + "and purged {PurgedTokensCount} refresh token(s).",
                overdueInvoices.Count,
                deletedTokensCount);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred during the daily maintenance background cycle.");
        }
    }
}
