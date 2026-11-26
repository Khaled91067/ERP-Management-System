namespace ERP.Application.Features.Authentication.Queries.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Common;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Authentication.Queries;

using MediatR;

public sealed class GetCurrentUserProfileQueryHandler(
    IIdentityAuthService identityAuthService,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetCurrentUserProfileQuery, CurrentUserProfileDto>
{
    public async Task<CurrentUserProfileDto> Handle(GetCurrentUserProfileQuery request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(currentUserService.UserId, out var userId))
            throw new UnauthorizedException("User is not authenticated.");

        var profile = await identityAuthService.GetCurrentUserProfileAsync(userId, cancellationToken);
        return profile ?? throw new UnauthorizedException("User is not authenticated.");
    }
}
