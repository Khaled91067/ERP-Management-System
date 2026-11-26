namespace ERP.Application.Abstractions.Authentication;

using System.Threading;
using System.Threading.Tasks;

public interface ITokenService
{
    Task<string> GenerateTokenAsync(int userId, CancellationToken cancellationToken = default);

    string GenerateRefreshToken();

    string HashRefreshToken(string rawToken);
}
