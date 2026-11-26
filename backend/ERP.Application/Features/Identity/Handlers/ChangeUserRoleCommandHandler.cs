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

public sealed class ChangeUserRoleCommandHandler(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IRefreshTokenRepository refreshTokenRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork) : IRequestHandler<ChangeUserRoleCommand, bool>
{
    public async Task<bool> Handle(ChangeUserRoleCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId == request.Id.ToString())
            throw new BusinessRuleValidationException("You cannot change your own role.");

        var targetUser = await userRepository.GetByIdAsync(request.Id, cancellationToken);
        if (targetUser is null)
            return false;

        var targetRole = await roleRepository.GetByIdAsync(request.RoleId, cancellationToken);
        if (targetRole is null)
            throw new NotFoundException("Role", request.RoleId);

        var isCallerAdmin = currentUserService.IsInRole(RoleConstants.Administrator);
        var targetRoles = await userRepository.GetRoleNamesAsync(request.Id, cancellationToken);
        var targetIsAdmin = targetRoles.Any(r => r.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase));
        var assigningAdmin = targetRole.Name.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase);

        if (!isCallerAdmin)
        {
            if (assigningAdmin)
                throw new ForbiddenException("Only an Administrator can assign the Administrator role.");

            if (targetIsAdmin)
                throw new ForbiddenException("Only an Administrator can modify an Administrator's role.");

            var callerPermissions = currentUserService.Permissions;
            var targetRolePermissions = RolePermissionHelper.ParsePermissions(targetRole.Permissions);
            if (targetRolePermissions.Any(p => !callerPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
                throw new ForbiddenException("You cannot assign a role containing permissions you do not hold.");
        }

        if (targetIsAdmin && !assigningAdmin &&
            await userRepository.CountActiveUsersInRoleAsync(RoleConstants.Administrator, cancellationToken) <= 1)
        {
            throw new BusinessRuleValidationException("Cannot demote the last active Administrator.");
        }

        var updated = await userRepository.ChangeRoleAsync(request.Id, request.RoleId, cancellationToken);
        if (!updated)
            return false;

        await refreshTokenRepository.RevokeAllForUsersAsync([request.Id], cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
