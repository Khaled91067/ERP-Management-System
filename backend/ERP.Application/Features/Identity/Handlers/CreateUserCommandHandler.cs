namespace ERP.Application.Features.Identity.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Identity.Commands;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class CreateUserCommandHandler(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateUserCommand, int>
{
    public async Task<int> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        if (!currentUserService.IsInRole(RoleConstants.Administrator))
        {
            var targetRole = await roleRepository.GetByIdAsync(request.RoleId, cancellationToken)
                ?? throw new NotFoundException("Role", request.RoleId);

            if (targetRole.Name.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase))
                throw new ForbiddenException("Only an Administrator can assign the Administrator role.");

            var callerPermissions = currentUserService.Permissions;
            var targetRolePermissions = RolePermissionHelper.ParsePermissions(targetRole.Permissions);
            if (targetRolePermissions.Any(p => !callerPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
                throw new ForbiddenException("You cannot assign a role containing permissions you do not hold.");
        }

        return await userRepository.CreateAsync(
            request.FirstName,
            request.LastName,
            request.Email,
            request.Password,
            request.RoleId,
            cancellationToken);
    }
}
