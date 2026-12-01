using DukeERP.Api.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DukeERP.Api.Modules.Platform.Authorization;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequireCapabilityAttribute(string programa, Capability capacidad) : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var contextAccessor = context.HttpContext.RequestServices.GetRequiredService<IOperationalContextAccessor>();
        var operationalContext = contextAccessor.GetContext();
        if (operationalContext.IsFailure)
        {
            context.Result = operationalContext.Error.ToProblemResult(context.HttpContext);
            return;
        }

        var permissionService = context.HttpContext.RequestServices.GetRequiredService<IPermissionService>();
        var permission = await permissionService.HasCapabilityAsync(
            operationalContext.Value!.Usuario,
            programa,
            capacidad,
            context.HttpContext.RequestAborted);

        if (permission.IsFailure)
        {
            context.Result = permission.Error.ToProblemResult(context.HttpContext);
            return;
        }

        if (!permission.Value)
        {
            context.Result = Error.Forbidden(
                "Platform.CapabilityDenied",
                $"El usuario '{operationalContext.Value.Usuario}' no tiene la capacidad '{capacidad}' sobre '{programa}'.")
                .ToProblemResult(context.HttpContext);
            return;
        }

        await next();
    }
}
