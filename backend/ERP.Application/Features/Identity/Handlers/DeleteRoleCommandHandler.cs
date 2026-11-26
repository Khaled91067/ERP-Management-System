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

public sealed class DeleteRoleCommandHandler(
    IRoleRepository roleRepository,
    IUserRepository userRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<DeleteRoleCommand, bool>
{
    public async Task<bool> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var existingRole = await roleRepository.GetByIdAsync(request.Id, cancellationToken);
        if (existingRole is null)
            return false;

        if (existingRole.Name.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleValidationException("The Administrator role cannot be deleted.");

        if (!currentUserService.IsInRole(RoleConstants.Administrator))
        {
            if (currentUserService.IsInRole(existingRole.Name))
                throw new ForbiddenException("You cannot delete your own role.");

            var callerPermissions = currentUserService.Permissions;
            var rolePermissions = RolePermissionHelper.ParsePermissions(existingRole.Permissions);
            if (rolePermissions.Any(p => !callerPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
                throw new ForbiddenException("You cannot delete a role that holds permissions you do not possess.");
        }

        var activeUsersInRole = await userRepository.GetActiveUserIdsInRoleAsync(request.Id, cancellationToken);
        if (activeUsersInRole.Count > 0)
            throw new BusinessRuleValidationException("A role assigned to users cannot be deleted.");

        return await roleRepository.DeleteAsync(request.Id, cancellationToken);
    }
}
