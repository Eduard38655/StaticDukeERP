using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Application.Modules.Platform;

public sealed class PermissionService : IPermissionService
{
    private readonly IPlatformQueries _queries;

    public PermissionService(IPlatformQueries queries)
    {
        ArgumentNullException.ThrowIfNull(queries);
        _queries = queries;
    }

    public async Task<Result<bool>> HasCapabilityAsync(
        string usuario,
        string programa,
        Capability capacidad,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
        ArgumentException.ThrowIfNullOrWhiteSpace(programa);

        var permisos = await _queries.GetPermissionsAsync(usuario, cancellationToken);
        if (permisos.IsFailure)
        {
            return Result<bool>.Failure(permisos.Error);
        }

        var permiso = permisos.Value!.FirstOrDefault(p =>
            string.Equals(p.Programa, programa, StringComparison.OrdinalIgnoreCase));

        if (permiso is null)
        {
            return Result<bool>.Success(false);
        }

        var concedido = capacidad switch
        {
            Capability.Consultar => permiso.Consultar,
            Capability.Crear => permiso.Crear,
            Capability.Modificar => permiso.Modificar,
            Capability.Cancelar => permiso.Cancelar,
            Capability.Imprimir => permiso.Imprimir,
            _ => false
        };

        return Result<bool>.Success(concedido);
    }
}
