namespace ERP.Application.Features.Authentication.DTOs;

using System.Collections.Generic;

public sealed record CurrentUserProfileDto(
    int Id,
    string FullName,
    string Email,
    bool IsActive,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);
