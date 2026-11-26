namespace ERP.Domain.Tests.Features.Authentication;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.Commands.Handlers;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Domain.Identity.Users;

using FluentAssertions;

using Xunit;

public class RefreshTokenCommandHandlerTests
{
    [Fact]
    public async Task Login_StoresSha256TokenHashAndFamilyId_NeverPlaintextToken()
    {
        var tokenRepo = new InMemoryRefreshTokenRepository();
        var tokenService = new FakeTokenService();
        var uow = new FakeUnitOfWork();

        var handler = new LoginCommandHandler(
            new FakeIdentityAuthService(userId: 7, isActive: true),
            tokenService,
            uow,
            tokenRepo);

        var response = await handler.Handle(new LoginCommand("user@erpco.com", "Password123!"), CancellationToken.None);

        var stored = Assert.Single(tokenRepo.Tokens);
        stored.TokenHash.Should().Be(tokenService.HashRefreshToken(response.RefreshToken));
        stored.TokenHash.Should().NotBe(response.RefreshToken);
        stored.TokenHash.Should().HaveLength(64);
        stored.TokenFamilyId.Should().NotBe(Guid.Empty);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Refresh_NormalRotation_PreservesTokenFamilyId_AndRevokesPreviousToken()
    {
        var tokenRepo = new InMemoryRefreshTokenRepository();
        var tokenService = new FakeTokenService();
        var uow = new FakeUnitOfWork();

        var familyId = Guid.NewGuid();
        var rawInitial = "raw-token-1";
        var initialHash = tokenService.HashRefreshToken(rawInitial);
        var initialEntity = new RefreshToken(initialHash, 7, DateTime.UtcNow.AddDays(7), familyId);
        await tokenRepo.AddAsync(initialEntity, CancellationToken.None);

        var handler = new RefreshTokenCommandHandler(
            tokenRepo,
            new FakeIdentityAuthService(userId: 7, isActive: true),
            tokenService,
            uow);

        var rotated = await handler.Handle(new RefreshTokenCommand(rawInitial), CancellationToken.None);

        rotated.RefreshToken.Should().NotBe(rawInitial);
        var rotatedHash = tokenService.HashRefreshToken(rotated.RefreshToken);

        initialEntity.IsRevoked.Should().BeTrue();
        initialEntity.ReplacedByTokenHash.Should().Be(rotatedHash);

        tokenRepo.Tokens.Should().HaveCount(2);
        var newEntity = tokenRepo.Tokens.Single(t => t.TokenHash == rotatedHash);
        newEntity.TokenFamilyId.Should().Be(familyId);
        newEntity.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Refresh_WhenReplayingRevokedToken_RevokesEntireTokenFamily()
    {
        var tokenRepo = new InMemoryRefreshTokenRepository();
        var tokenService = new FakeTokenService();
        var uow = new FakeUnitOfWork();

        var familyId = Guid.NewGuid();
        var unrelatedFamilyId = Guid.NewGuid();

        var rawReplayed = "raw-replayed-token";
        var replayedHash = tokenService.HashRefreshToken(rawReplayed);
        var replayedEntity = new RefreshToken(replayedHash, 7, DateTime.UtcNow.AddDays(7), familyId);

        var rawLegitimateCurrent = "raw-legitimate-active-token";
        var currentHash = tokenService.HashRefreshToken(rawLegitimateCurrent);
        replayedEntity.Revoke(currentHash);

        var currentEntity = new RefreshToken(currentHash, 7, DateTime.UtcNow.AddDays(7), familyId);
        var unrelatedSessionEntity = new RefreshToken(
            tokenService.HashRefreshToken("raw-other-device-token"),
            7,
            DateTime.UtcNow.AddDays(7),
            unrelatedFamilyId);

        await tokenRepo.AddAsync(replayedEntity, CancellationToken.None);
        await tokenRepo.AddAsync(currentEntity, CancellationToken.None);
        await tokenRepo.AddAsync(unrelatedSessionEntity, CancellationToken.None);

        var handler = new RefreshTokenCommandHandler(
            tokenRepo,
            new FakeIdentityAuthService(userId: 7, isActive: true),
            tokenService,
            uow);

        var act = () => handler.Handle(new RefreshTokenCommand(rawReplayed), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage("*reuse detected*");
        currentEntity.IsRevoked.Should().BeTrue();
        unrelatedSessionEntity.IsRevoked.Should().BeFalse();
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Logout_HashesIncomingTokenBeforeLookup()
    {
        var tokenRepo = new InMemoryRefreshTokenRepository();
        var tokenService = new FakeTokenService();
        var uow = new FakeUnitOfWork();

        var rawToken = "raw-logout-token";
        var entity = new RefreshToken(tokenService.HashRefreshToken(rawToken), 7, DateTime.UtcNow.AddDays(7));
        await tokenRepo.AddAsync(entity, CancellationToken.None);

        var handler = new LogoutCommandHandler(
            tokenRepo,
            tokenService,
            new FakeCurrentUserService("7"),
            uow);

        await handler.Handle(new LogoutCommand(rawToken), CancellationToken.None);

        entity.IsRevoked.Should().BeTrue();
        uow.SaveCount.Should().Be(1);
    }

    private sealed class FakeTokenService : ITokenService
    {
        private int _counter;

        public Task<string> GenerateTokenAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult($"jwt-for-{userId}");

        public string GenerateRefreshToken() => $"generated-raw-refresh-token-{++_counter}";

        public string HashRefreshToken(string rawToken)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim())));
    }

    private sealed class FakeIdentityAuthService(int userId, bool isActive) : IIdentityAuthService
    {
        public Task<int> AuthenticateAsync(string email, string password, CancellationToken cancellationToken = default)
            => Task.FromResult(userId);

        public Task<bool> IsActiveUserAsync(int targetUserId, CancellationToken cancellationToken = default)
            => Task.FromResult(isActive && targetUserId == userId);

        public Task<CurrentUserProfileDto?> GetCurrentUserProfileAsync(int targetUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<CurrentUserProfileDto?>(null);

        public Task ChangePasswordAsync(int targetUserId, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task UpdateSecurityStampAsync(int targetUserId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<(int UserId, string Email, string ResetToken)?> GeneratePasswordResetTokenAsync(string email, CancellationToken cancellationToken = default)
            => Task.FromResult<(int UserId, string Email, string ResetToken)?>(null);

        public Task<int> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default)
            => Task.FromResult(userId);
    }

    private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? UserName => "user@erpco.com";
        public bool IsInRole(string role) => false;
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
    }

    private sealed class InMemoryRefreshTokenRepository : IRefreshTokenRepository
    {
        public List<RefreshToken> Tokens { get; } = [];

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
            => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));

        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken)
        {
            Tokens.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken)
        {
            var ids = userIds.ToHashSet();
            foreach (var token in Tokens.Where(t => ids.Contains(t.UserId) && t.RevokedAt == null))
                token.Revoke();
            return Task.CompletedTask;
        }

        public Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken)
        {
            foreach (var token in Tokens.Where(t => t.TokenFamilyId == tokenFamilyId && t.RevokedAt == null))
                token.Revoke();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
