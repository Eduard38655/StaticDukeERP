namespace DukeERP.Domain.Modules.Platform;

public sealed record AuditRecord(
    string Usuario,
    string Operacion,
    string Entidad,
    DateTime Fecha,
    string Resultado);
