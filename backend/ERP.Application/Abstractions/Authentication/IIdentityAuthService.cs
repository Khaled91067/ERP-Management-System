namespace ERP.Application.Abstractions.Authentication;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.Authentication.DTOs;

public interface IIdentityAuthService
{
    Task<int> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveUserAsync(int userId, CancellationToken cancellationToken = default);

    Task<CurrentUserProfileDto?> GetCurrentUserProfileAsync(int userId, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task UpdateSecurityStampAsync(int userId, CancellationToken cancellationToken = default);

    Task<(int UserId, string Email, string ResetToken)?> GeneratePasswordResetTokenAsync(
        string email,
        CancellationToken cancellationToken = default);

    Task<int> ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default);
}
