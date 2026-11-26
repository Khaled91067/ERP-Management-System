namespace ERP.Application.Features.Identity.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Identity.Commands;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class UpdateRoleCommandHandler(
    IRoleRepository roleRepository,
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRoleCommand, bool>
{
    public async Task<bool> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        var existingRole = await roleRepository.GetByIdAsync(request.Id, cancellationToken);
        if (existingRole is null)
            return false;

        var trimmedName = request.Name.Trim();
        var isCallerAdmin = currentUserService.IsInRole(RoleConstants.Administrator);
        var existingIsAdmin = existingRole.Name.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase);
        var newIsAdmin = trimmedName.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase);

        if (existingIsAdmin && !newIsAdmin)
            throw new BusinessRuleValidationException("The Administrator role cannot be renamed.");

        if (!isCallerAdmin)
        {
            if (existingIsAdmin || newIsAdmin)
                throw new ForbiddenException("Only an Administrator can modify or assign the Administrator role.");

            if (currentUserService.IsInRole(existingRole.Name))
                throw new ForbiddenException("You cannot modify your own role.");

            var callerPermissions = currentUserService.Permissions;
            var requestedPermissions = RolePermissionHelper.ParsePermissions(request.Permissions);
            if (requestedPermissions.Any(p => !callerPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
                throw new ForbiddenException("You cannot grant permissions you do not hold.");
        }

        var updated = await roleRepository.UpdateAsync(request.Id, request.Name, request.Permissions, cancellationToken);
        if (!updated)
            return false;

        var permissionsChanged = !RolePermissionHelper.AreEquivalent(existingRole.Permissions, request.Permissions);
        var nameChanged = !string.Equals(existingRole.Name, trimmedName, StringComparison.OrdinalIgnoreCase);
        if (permissionsChanged || nameChanged)
        {
            var userIds = await userRepository.GetActiveUserIdsInRoleAsync(request.Id, cancellationToken);
            if (userIds.Count > 0)
            {
                await refreshTokenRepository.RevokeAllForUsersAsync(userIds, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        return true;
    }
}
