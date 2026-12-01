using System.Security.Claims;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Api.Modules.Platform;

public sealed class OperationalContextAccessor : IOperationalContextAccessor
{
        private const string SucursalHeader = "X-Duke-Sucursal";
    private const string TerminalHeader = "X-Duke-Terminal";
    internal const string ValidatedKey = "DukeERP.ContextoValidado";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public OperationalContextAccessor(IHttpContextAccessor httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(httpContextAccessor);
        _httpContextAccessor = httpContextAccessor;
    }

    public Result<OperationalContext> GetContext()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            return Result<OperationalContext>.Failure(Error.Validation(
                "Platform.ContextUnavailable",
                "No hay una solicitud HTTP activa para resolver el contexto operativo."));
        }

        var usuario = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var sucursal = httpContext.Request.Headers[SucursalHeader].ToString();
        var terminal = httpContext.Request.Headers[TerminalHeader].ToString();

        if (string.IsNullOrWhiteSpace(usuario) ||
            string.IsNullOrWhiteSpace(sucursal) ||
            string.IsNullOrWhiteSpace(terminal))
        {
            return Result<OperationalContext>.Failure(Error.Validation(
                "Platform.ContextHeadersMissing",
                $"La sesi?n y las cabeceras {SucursalHeader} y {TerminalHeader} son obligatorias."));
        }

        // OperationalContextValidationFilter deja aquí la sucursal y el terminal ya verificados en SQL.
        if (httpContext.Items[ValidatedKey] is ValidatedContext validado &&
            validado.Sucursal == sucursal && validado.Terminal == terminal)
        {
            return Result<OperationalContext>.Success(
                new OperationalContext(usuario, sucursal, terminal, validado.Moneda, Validado: true));
        }

        return Result<OperationalContext>.Success(
            new OperationalContext(usuario, sucursal, terminal, Moneda: null, Validado: false));
    }
}
