using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DukeERP.Api.Modules.Security;

// Only audit/operation actor fields are replaced. Selected salespeople and employees remain business data.
public sealed class AuthenticatedActorFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!int.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),
            NumberStyles.None, CultureInfo.InvariantCulture, out var actor)) return;
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            foreach (var property in argument.GetType().GetProperties())
            {
                if (property.PropertyType == typeof(int) && property.CanWrite &&
                    (property.Name.Equals("Codusu", StringComparison.OrdinalIgnoreCase) ||
                     property.Name.Equals("CodigoUsuario", StringComparison.OrdinalIgnoreCase)))
                {
                    property.SetValue(argument, actor);
                }
            }
        }
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
