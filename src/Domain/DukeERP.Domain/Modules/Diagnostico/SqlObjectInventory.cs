namespace DukeERP.Domain.Modules.Diagnostico;

public sealed record SqlObjectInventory(
    string Base,
    string Esquema,
    string Nombre,
    TipoObjetoSql Tipo,
    string ModuloPropietario,
    EstadoObjetoSql Estado);
