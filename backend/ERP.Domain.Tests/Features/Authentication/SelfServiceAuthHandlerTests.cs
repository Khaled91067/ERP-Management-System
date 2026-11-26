namespace ERP.Domain.Tests.Features.Authentication;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.Commands.Handlers;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Authentication.Queries;
using ERP.Application.Features.Authentication.Queries.Handlers;
using ERP.Domain.Identity.Users;

using FluentAssertions;

using Xunit;

public class SelfServiceAuthHandlerTests
{
    [Fact]
    public async Task GetCurrentUserProfile_WhenAuthenticated_ReturnsLiveProfile()
    {
        var expected = new CurrentUserProfileDto(7, "Jane Doe", "jane@erpco.com", true, ["Sales"], ["Orders.Read"]);
        var authService = new SpyIdentityAuthService { ProfileResult = expected };
        var handler = new GetCurrentUserProfileQueryHandler(authService, new StubCurrentUserService("7"));

        var result = await handler.Handle(new GetCurrentUserProfileQuery(), TestContext.Current.CancellationToken);

        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetCurrentUserProfile_WhenUnauthenticatedOrMissing_ThrowsUnauthorizedException()
    {
        var authService = new SpyIdentityAuthService { ProfileResult = null };
        var unauthHandler = new GetCurrentUserProfileQueryHandler(authService, new StubCurrentUserService(null));
        var missingUserHandler = new GetCurrentUserProfileQueryHandler(authService, new StubCurrentUserService("7"));

        await FluentActions.Invoking(() => unauthHandler.Handle(new GetCurrentUserProfileQuery(), TestContext.Current.CancellationToken))
            .Should().ThrowAsync<UnauthorizedException>();

        await FluentActions.Invoking(() => missingUserHandler.Handle(new GetCurrentUserProfileQuery(), TestContext.Current.CancellationToken))
            .Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task ChangePassword_CallsIdentityService_RevokesAllUserTokens_AndSaves()
    {
        var authService = new SpyIdentityAuthService();
        var tokenRepo = new SpyRefreshTokenRepository();
        var uow = new SpyUnitOfWork();
        var handler = new ChangePasswordCommandHandler(authService, tokenRepo, new StubCurrentUserService("9"), uow);

        await handler.Handle(new ChangePasswordCommand("OldPass123", "NewPass123"), TestContext.Current.CancellationToken);

        authService.ChangedPasswordForUserId.Should().Be(9);
        tokenRepo.RevokedUserIds.Should().Contain(9);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task LogoutAll_UpdatesSecurityStamp_RevokesAllUserTokens_AndSaves()
    {
        var authService = new SpyIdentityAuthService();
        var tokenRepo = new SpyRefreshTokenRepository();
        var uow = new SpyUnitOfWork();
        var handler = new LogoutAllCommandHandler(authService, tokenRepo, new StubCurrentUserService("11"), uow);

        await handler.Handle(new LogoutAllCommand(), TestContext.Current.CancellationToken);

        authService.UpdatedStampForUserId.Should().Be(11);
        tokenRepo.RevokedUserIds.Should().Contain(11);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task ForgotPassword_WhenEmailDoesNotExist_DoesNotSendEmail()
    {
        var authService = new SpyIdentityAuthService { ResetTokenResult = null };
        var emailSender = new SpyEmailSender();
        var handler = new ForgotPasswordCommandHandler(authService, emailSender);

        await handler.Handle(new ForgotPasswordCommand("unknown@erpco.com"), TestContext.Current.CancellationToken);

        emailSender.SentEmails.Should().BeEmpty();
    }

    [Fact]
    public async Task ForgotPassword_WhenUserExists_SendsResetTokenEmail()
    {
        var authService = new SpyIdentityAuthService { ResetTokenResult = (15, "user@erpco.com", "RESET-XYZ") };
        var emailSender = new SpyEmailSender();
        var handler = new ForgotPasswordCommandHandler(authService, emailSender);

        await handler.Handle(new ForgotPasswordCommand("user@erpco.com"), TestContext.Current.CancellationToken);

        var sent = Assert.Single(emailSender.SentEmails);
        sent.To.Should().Be("user@erpco.com");
        sent.Body.Should().Contain("RESET-XYZ");
    }

    [Fact]
    public async Task ResetPassword_ResetsPassword_RevokesAllUserTokens_AndSaves()
    {
        var authService = new SpyIdentityAuthService { ResetPasswordUserId = 21 };
        var tokenRepo = new SpyRefreshTokenRepository();
        var uow = new SpyUnitOfWork();
        var handler = new ResetPasswordCommandHandler(authService, tokenRepo, uow);

        await handler.Handle(new ResetPasswordCommand("user@erpco.com", "RESET-XYZ", "BrandNew123"), TestContext.Current.CancellationToken);

        tokenRepo.RevokedUserIds.Should().Contain(21);
        uow.SaveCount.Should().Be(1);
    }

    private sealed class StubCurrentUserService(string? userId) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? UserName => "user@erpco.com";
        public bool IsInRole(string role) => false;
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
    }

    private sealed class SpyIdentityAuthService : IIdentityAuthService
    {
        public CurrentUserProfileDto? ProfileResult { get; init; }
        public (int UserId, string Email, string ResetToken)? ResetTokenResult { get; init; }
        public int ResetPasswordUserId { get; init; }
        public int? ChangedPasswordForUserId { get; private set; }
        public int? UpdatedStampForUserId { get; private set; }

        public Task<int> AuthenticateAsync(string email, string password, CancellationToken cancellationToken = default)
            => Task.FromResult(1);
        public Task<bool> IsActiveUserAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<CurrentUserProfileDto?> GetCurrentUserProfileAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(ProfileResult);

        public Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
        {
            ChangedPasswordForUserId = userId;
            return Task.CompletedTask;
        }

        public Task UpdateSecurityStampAsync(int userId, CancellationToken cancellationToken = default)
        {
            UpdatedStampForUserId = userId;
            return Task.CompletedTask;
        }

        public Task<(int UserId, string Email, string ResetToken)?> GeneratePasswordResetTokenAsync(string email, CancellationToken cancellationToken = default)
            => Task.FromResult(ResetTokenResult);

        public Task<int> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default)
            => Task.FromResult(ResetPasswordUserId);
    }

    private sealed class SpyRefreshTokenRepository : IRefreshTokenRepository
    {
        public List<int> RevokedUserIds { get; } = [];
        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) => Task.FromResult<RefreshToken?>(null);
        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken)
        {
            RevokedUserIds.AddRange(userIds);
            return Task.CompletedTask;
        }
        public Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class SpyEmailSender : IEmailSender
    {
        public List<(string To, string Subject, string Body)> SentEmails { get; } = [];
        public Task SendAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
        {
            SentEmails.Add((toEmail, subject, body));
            return Task.CompletedTask;
        }
    }

    private sealed class SpyUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
