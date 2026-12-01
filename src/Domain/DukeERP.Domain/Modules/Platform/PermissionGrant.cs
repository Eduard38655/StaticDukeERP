namespace DukeERP.Domain.Modules.Platform;

public sealed record PermissionGrant(
    string Programa,
    bool Consultar,
    bool Crear,
    bool Modificar,
    bool Cancelar,
    bool Imprimir);
