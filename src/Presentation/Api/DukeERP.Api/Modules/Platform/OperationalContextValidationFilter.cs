using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;

namespace DukeERP.Api.Modules.Platform;

// Valida sucursal y terminal de las cabeceras contra los maestros antes de cada acción autenticada.
// Sin esto el contexto llega con Validado = false y los procesos legacy lo rechazan siempre.
public sealed class OperationalContextValidationFilter(
    IOperationalContextAccessor accessor, IPlatformQueries queries, IMemoryCache cache) : IAsyncActionFilter
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            var raw = accessor.GetContext();
            if (raw.IsSuccess && raw.Value is { } contexto)
            {
                var key = $"duke-contexto:{contexto.Sucursal}|{contexto.Terminal}";
                if (!cache.TryGetValue(key, out string? moneda))
                {
                    var result = await queries.ValidateContextAsync(contexto, context.HttpContext.RequestAborted);
                    if (result.IsSuccess && result.Value is not null)
                    {
                        moneda = result.Value.Moneda;
                        cache.Set(key, moneda, CacheDuration);
                    }
                    else
                    {
                        key = null;
                    }
                }
                if (key is not null)
                    context.HttpContext.Items[OperationalContextAccessor.ValidatedKey] =
                        new ValidatedContext(contexto.Sucursal, contexto.Terminal, moneda);
            }
        }
        await next();
    }
}

internal sealed record ValidatedContext(string Sucursal, string Terminal, string? Moneda);
