namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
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
}
