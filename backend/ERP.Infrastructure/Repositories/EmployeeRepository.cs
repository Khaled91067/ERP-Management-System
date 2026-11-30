namespace ERP.Infrastructure.Repositories;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Domain.HR.Employees;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class EmployeeRepository : GenericRepository<Employee>, IEmployeeRepository
{
    public EmployeeRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<Employee?> GetByIdWithDepartmentAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Employees
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<Employee?> GetByIdWithDepartmentNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public Task<PagedResult<Employee>> GetPagedBySearchAsync(
        int? departmentId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var options = new QueryOptions<Employee>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
        };
        options.Includes.Add(e => e.Department);

        if (departmentId.HasValue)
        {
            options.Filters.Add(e => e.DepartmentId == departmentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            options.Filters.Add(e =>
                e.FirstName.Contains(term) ||
                e.LastName.Contains(term) ||
                ((string)(object)e.Email).Contains(term) ||
                e.Position.Contains(term));
        }

        return GetPagedAsync(options, page, pageSize, cancellationToken);
    }
}
