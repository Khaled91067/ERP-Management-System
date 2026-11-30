namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.HR.Dtos;
using ERP.Domain.HR.Departments;

public interface IDepartmentRepository : IGenericRepository<Department>
{
    Task<bool> ExistsByNameAsync(
        string name,
        CancellationToken cancellationToken = default);

    Task<bool> HasEmployeesAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<DepartmentDto>> GetPagedWithEmployeeCountAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
