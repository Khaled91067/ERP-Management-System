namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Domain.HR.Employees;

public interface IEmployeeRepository : IGenericRepository<Employee>
{
    Task<Employee?> GetByIdWithDepartmentAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Employee?> GetByIdWithDepartmentNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<Employee>> GetPagedBySearchAsync(
        int? departmentId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
