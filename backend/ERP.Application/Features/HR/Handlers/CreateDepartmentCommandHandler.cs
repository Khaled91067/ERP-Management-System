namespace ERP.Application.Features.HR.Handlers;

using ERP.Application.Abstractions.Caching;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.HR.Commands;
using ERP.Domain.HR.Departments;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class CreateDepartmentCommandHandler : IRequestHandler<CreateDepartmentCommand, int>
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;

    public CreateDepartmentCommandHandler(
        IDepartmentRepository departmentRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService)
    {
        _departmentRepository = departmentRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
    }

    public async Task<int> Handle(CreateDepartmentCommand request, CancellationToken cancellationToken)
    {
        if (await _departmentRepository.ExistsByNameAsync(request.Name, cancellationToken))
            throw new ConflictException($"Department with name '{request.Name}' already exists.");

        var department = new Department(request.Name);

        _departmentRepository.Add(department);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveByPrefixAsync(CacheKeys.HR.DepartmentsPrefix(), cancellationToken);

        return department.Id;
    }
}


