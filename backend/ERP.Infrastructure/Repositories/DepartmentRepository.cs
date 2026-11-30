namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Application.Features.HR.Dtos;
using ERP.Domain.HR.Departments;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class DepartmentRepository : GenericRepository<Department>, IDepartmentRepository
{
    public DepartmentRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<bool> ExistsByNameAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim();
        return await _context.Departments.AnyAsync(d => d.Name == normalized, cancellationToken);
    }

    public async Task<bool> HasEmployeesAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Employees.AnyAsync(e => e.DepartmentId == departmentId, cancellationToken);
    }

    public async Task<PagedResult<DepartmentDto>> GetPagedWithEmployeeCountAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPage, normalizedPageSize) = PagedResult<DepartmentDto>.NormalizePaging(page, pageSize);

        IQueryable<Department> query = _context.Departments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d => d.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(d => d.Name)
            .ThenBy(d => d.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Employees.Count))
            .ToListAsync(cancellationToken);

        return new PagedResult<DepartmentDto>(items, totalCount, normalizedPage, normalizedPageSize);
    }
}
