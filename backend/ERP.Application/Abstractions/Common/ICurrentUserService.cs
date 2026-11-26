namespace ERP.Application.Abstractions.Common;

using System.Collections.Generic;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    bool IsInRole(string role);
    IReadOnlyCollection<string> Permissions { get; }
}
