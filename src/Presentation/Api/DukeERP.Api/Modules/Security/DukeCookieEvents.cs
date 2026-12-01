using System.Globalization;
using System.Security.Claims;
using DukeERP.Application.Modules.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DukeERP.Api.Modules.Security;

public sealed class DukeCookieEvents(IAuthenticationRepository repository) : CookieAuthenticationEvents
{
    public const string AccountKey = "Duke.AuthenticationAccount";
    public const string VersionClaim = "duke.security-version";

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            context.RejectPrincipal();
            return;
        }
        var account = await repository.FindByIdAsync(code, context.HttpContext.RequestAborted);
        if (account is null || account.IsLocked || account.IsInactive ||
            account.SecurityVersion.ToString() != context.Principal?.FindFirstValue(VersionClaim))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        context.HttpContext.Items[AccountKey] = account;
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
