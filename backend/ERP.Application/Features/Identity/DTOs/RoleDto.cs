namespace ERP.Application.Features.Identity.DTOs;

public sealed record RoleDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Permissions { get; init; } = string.Empty;

    public RoleDto() { }
}
