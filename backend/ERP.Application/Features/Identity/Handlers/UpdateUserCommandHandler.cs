namespace ERP.Application.Features.Identity.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Identity.Commands;

using MediatR;

public sealed class UpdateUserCommandHandler(IUserRepository userRepository)
    : IRequestHandler<UpdateUserCommand, bool>
{
    public Task<bool> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        return userRepository.UpdateProfileAsync(
            request.Id,
            request.FirstName,
            request.LastName,
            request.Email,
            cancellationToken);
    }
}
