namespace ERP.Application.Features.Authentication.Queries;

using ERP.Application.Features.Authentication.DTOs;

using MediatR;

public sealed record GetCurrentUserProfileQuery() : IRequest<CurrentUserProfileDto>;
