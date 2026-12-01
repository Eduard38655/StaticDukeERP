using DukeERP.Application.Modules.Users;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;

namespace DukeERP.Api.Modules.Security;

public sealed class AccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAuthenticationRepository repository, IAntiforgery antiforgery)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint is null)
        {
            await next(context);
            return;
        }
        context.Response.Headers.CacheControl = "no-store";
        var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        if (!anonymous)
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                await DenyAsync(context, 401, "SessionRequired", "Inicia sesión para continuar.");
                return;
            }
            var requirement = endpoint.Metadata.GetMetadata<RequireAccessAttribute>();
            var account = context.Items[DukeCookieEvents.AccountKey] as AuthenticationAccount;
            if (account is null)
            {
                await DenyAsync(context, 401, "SessionRequired", "La sesión ya no es válida.");
                return;
            }
            if (account.MustChangePassword && requirement?.AllowPasswordChange != true)
            {
                await DenyAsync(context, 403, "PasswordChangeRequired", "Debes cambiar la clave antes de continuar.");
                return;
            }
            if (requirement is null || requirement.Code < 0 ||
                !requirement.IsAllowed(requirement.Code == 0 ? [] :
                    await repository.GetPermissionsAsync(account.EmployeeCode, context.RequestAborted)))
            {
                await DenyAsync(context, 403, "CapabilityDenied", "No tienes permiso para esta operación.");
                return;
            }
        }
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
            !HttpMethods.IsOptions(context.Request.Method))
        {
            try { await antiforgery.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException)
            {
                await DenyAsync(context, 400, "AntiforgeryInvalid", "Actualiza la página e intenta de nuevo.");
                return;
            }
        }
        await next(context);
    }

    private static Task DenyAsync(HttpContext context, int status, string code, string detail) =>
        Results.Problem(statusCode: status, title: code, detail: detail,
            extensions: new Dictionary<string, object?> { ["code"] = code, ["traceId"] = context.TraceIdentifier })
            .ExecuteAsync(context);
}
