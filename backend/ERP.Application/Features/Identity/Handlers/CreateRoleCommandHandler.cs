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

using MediatR;

public sealed class CreateRoleCommandHandler(
    IRoleRepository roleRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateRoleCommand, int>
{
    public Task<int> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        if (!currentUserService.IsInRole(RoleConstants.Administrator))
        {
            if (request.Name.Trim().Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase))
                throw new ForbiddenException("Only an Administrator can create the Administrator role.");

            var callerPermissions = currentUserService.Permissions;
            var requestedPermissions = RolePermissionHelper.ParsePermissions(request.Permissions);
            if (requestedPermissions.Any(p => !callerPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
                throw new ForbiddenException("You cannot grant permissions you do not hold.");
        }

        return roleRepository.CreateAsync(request.Name, request.Permissions, cancellationToken);
    }
}
