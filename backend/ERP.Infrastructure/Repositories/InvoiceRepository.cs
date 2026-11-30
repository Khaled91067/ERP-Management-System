namespace ERP.Infrastructure.Repositories;

using System.Data;
using System.Text.Json;

using ERP.Domain.AuditLogs;
using ERP.Domain.Sales.Invoices;

using Microsoft.EntityFrameworkCore.Storage;

public sealed class InvoiceRepository : GenericRepository<Invoice>, IInvoiceRepository
{
    public InvoiceRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<Invoice?> GetByIdWithLinesAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Invoices
            .Include(i => i.Customer)
            .Include(i => i.InvoiceLines)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task<Invoice?> GetByIdWithLinesNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.InvoiceLines)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public Task<bool> ExistsNonCancelledForOrderAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        return _context.Invoices.AnyAsync(
            i => i.OrderId == orderId && i.Status != InvoiceStatus.Cancelled,
            cancellationToken);
    }

    private async Task<IReadOnlyList<Invoice>> GetOverdueSentInvoicesAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var todayUtc = utcNow.Date;
        return await _context.Invoices
            .Where(i => i.Status == InvoiceStatus.Sent && i.DueDate < todayUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OverdueInvoiceResult>> MarkOverdueSentInvoicesAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (!_context.Database.IsSqlServer())
        {
            var overdue = await GetOverdueSentInvoicesAsync(utcNow, cancellationToken);
            foreach (var invoice in overdue)
            {
                invoice.MarkAsOverdue();
                Update(invoice);
            }

            if (overdue.Count > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }

            return overdue
                .Select(i => new OverdueInvoiceResult(i.Id, i.CustomerId, i.TotalAmount.Amount, i.DueDate))
                .ToList();
        }

        var connection = _context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "dbo.usp_MarkOverdueInvoices";
            command.CommandType = CommandType.StoredProcedure;
            command.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

            var nowParam = command.CreateParameter();
            nowParam.ParameterName = "@NowUtc";
            nowParam.Value = utcNow;
            command.Parameters.Add(nowParam);

            var results = new List<OverdueInvoiceResult>();
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    results.Add(new OverdueInvoiceResult(
                        reader.GetInt32(0),
                        reader.GetInt32(1),
                        reader.GetDecimal(2),
                        reader.GetDateTime(3)));
                }
            }

            if (results.Count > 0)
            {
                var changesJson = JsonSerializer.Serialize(
                    new Dictionary<string, AuditFieldDiff>
                    {
                        ["Status"] = new() { Old = InvoiceStatus.Sent.ToString(), New = InvoiceStatus.Overdue.ToString() }
                    },
                    AuditTrailBuilder.JsonOptions);

                var auditLogs = results.Select(r => AuditLog.Create(
                    actorId: null,
                    actorName: "System",
                    action: AuditActions.Updated,
                    entityType: nameof(Invoice),
                    entityId: r.Id.ToString(),
                    changesJson: changesJson,
                    occurredAt: utcNow));

                _context.AuditLogs.AddRange(auditLogs);
                await _context.SaveChangesAsync(cancellationToken);
            }

            return results;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
