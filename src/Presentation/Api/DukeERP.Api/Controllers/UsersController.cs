using AuthenticationService = DukeERP.Application.Modules.Users.AuthenticationService;
using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Users;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Users;

[ApiController]
[Route("api/users")]
public sealed class UsersController(AuthenticationService service, IAuthenticationRepository repository,
    LoginThrottle throttle, IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    public IActionResult GetCsrf() => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var address = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!throttle.TryAttempt(request.Username ?? string.Empty, address))
        {
            Response.Headers.RetryAfter = "900";
            return Problem(statusCode: 429, title: "LoginRateLimited", detail: "Demasiados intentos. Intenta de nuevo más tarde.");
        }
        var account = await service.LoginAsync(request.Username ?? string.Empty, request.Password ?? string.Empty,
            address, cancellationToken);
        if (account is null)
            return Problem(statusCode: 401, title: "InvalidCredentials", detail: "El usuario o la clave son incorrectos.");
        return await SignInAsync(account, cancellationToken);
    }

    [RequireAccess(0, allowPasswordChange: true)]
    [HttpGet("session")]
    public async Task<IActionResult> GetSession(CancellationToken cancellationToken)
    {
        var account = CurrentAccount();
        var result = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(await SessionAsync(account, result.Properties?.ExpiresUtc ?? DateTimeOffset.UtcNow, cancellationToken));
    }

    [RequireAccess(0, allowPasswordChange: true)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await repository.RevokeSessionsAsync(CurrentAccount().EmployeeCode,
            HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [RequireAccess(0, allowPasswordChange: true)]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var error = await service.ChangePasswordAsync(CurrentAccount(), request,
            HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        if (error is not null) return Problem(statusCode: 400, title: "PasswordChangeFailed", detail: error);
        var account = await repository.FindByIdAsync(CurrentAccount().EmployeeCode, cancellationToken);
        if (account is null || account.IsLocked || account.IsInactive) return Unauthorized();
        return await SignInAsync(account, cancellationToken);
    }

    private AuthenticationAccount CurrentAccount() => (AuthenticationAccount)HttpContext.Items[DukeCookieEvents.AccountKey]!;

    private async Task<IActionResult> SignInAsync(AuthenticationAccount account, CancellationToken cancellationToken)
    {
        var expires = DateTimeOffset.UtcNow.AddHours(8);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, account.EmployeeCode.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, account.Username),
            new Claim(DukeCookieEvents.VersionClaim, account.SecurityVersion.ToString())
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = false, ExpiresUtc = expires, AllowRefresh = false });
        return Ok(await SessionAsync(account, expires, cancellationToken));
    }

    private async Task<SessionResponse> SessionAsync(AuthenticationAccount account, DateTimeOffset expires,
        CancellationToken cancellationToken) => new(account.EmployeeCode, account.Username, account.DisplayName,
            account.MustChangePassword, expires, await repository.GetPermissionsAsync(account.EmployeeCode, cancellationToken));
}
