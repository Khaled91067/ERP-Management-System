namespace ERP.Application.Features.Identity.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Identity.DTOs;
using ERP.Application.Features.Identity.Queries;

using MediatR;

public sealed class GetUserByIdQueryHandler(IUserRepository userRepository)
    : IRequestHandler<GetUserByIdQuery, UserDto?>
{
    public Task<UserDto?> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        return userRepository.GetByIdAsync(request.Id, cancellationToken);
    }
}
