namespace ERP.Api.Controllers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Authentication.Queries;

using MediatR;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    public const string RefreshTokenCookieName = "erp_refresh_token";

    private readonly ISender _sender;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public AuthController(ISender sender, IConfiguration configuration, IHostEnvironment environment)
    {
        _sender = sender;
        _configuration = configuration;
        _environment = environment;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginCommand command, CancellationToken cancellationToken)
    {
        var response = await _sender.Send(command, cancellationToken);
        SetRefreshTokenCookie(response.RefreshToken);
        return Ok(new AuthResponse(response.AccessToken, response.User));
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshTokenRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var refreshToken = ResolveRefreshToken(request?.RefreshToken);
        var response = await _sender.Send(new RefreshTokenCommand(refreshToken), cancellationToken);
        SetRefreshTokenCookie(response.RefreshToken);
        return Ok(new AuthResponse(response.AccessToken, response.User));
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LogoutRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var hasCookie = Request.Cookies.TryGetValue(RefreshTokenCookieName, out var cookieToken) &&
                        !string.IsNullOrWhiteSpace(cookieToken);
        var refreshToken = hasCookie ? cookieToken : request?.RefreshToken;

        if (!hasCookie && string.IsNullOrWhiteSpace(refreshToken))
        {
            DeleteRefreshTokenCookie();
            return Ok(new { message = "Logged out successfully." });
        }

        await _sender.Send(new LogoutCommand(refreshToken!, FromCookie: hasCookie), cancellationToken);
        DeleteRefreshTokenCookie();
        return Ok(new { message = "Logged out successfully." });
    }

    [Authorize]
    [DisableRateLimiting]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var profile = await _sender.Send(new GetCurrentUserProfileQuery(), cancellationToken);
        return Ok(profile);
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        await _sender.Send(command, cancellationToken);
        DeleteRefreshTokenCookie();
        return NoContent();
    }

    [Authorize]
    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        await _sender.Send(new LogoutAllCommand(), cancellationToken);
        DeleteRefreshTokenCookie();
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        await _sender.Send(command, cancellationToken);
        return Ok(new { message = "If an account with that email exists, a password reset link has been sent." });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await _sender.Send(command, cancellationToken);
        DeleteRefreshTokenCookie();
        return NoContent();
    }

    private string ResolveRefreshToken(string? fallbackToken)
    {
        if (Request.Cookies.TryGetValue(RefreshTokenCookieName, out var cookieToken) &&
            !string.IsNullOrWhiteSpace(cookieToken))
        {
            return cookieToken;
        }

        if (!string.IsNullOrWhiteSpace(fallbackToken))
        {
            return fallbackToken;
        }

        throw new UnauthorizedException("Refresh token is missing.");
    }

    private void SetRefreshTokenCookie(string refreshToken)
    {
        Response.Cookies.Append(
            RefreshTokenCookieName,
            refreshToken,
            BuildRefreshTokenCookieOptions(DateTimeOffset.UtcNow.AddDays(7)));
    }

    private void DeleteRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshTokenCookieName, BuildRefreshTokenCookieOptions());
    }

    private CookieOptions BuildRefreshTokenCookieOptions(DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Path = "/api/auth",
        IsEssential = true,
        Secure = _configuration.GetValue("Auth:RequireSecureCookies", !_environment.IsDevelopment()) || Request.IsHttps,
        Expires = expires
    };
}

public sealed record AuthResponse(string AccessToken, CurrentUserProfileDto? User);

public sealed record RefreshTokenRequest(string? RefreshToken = null);

public sealed record LogoutRequest(string? RefreshToken = null);
