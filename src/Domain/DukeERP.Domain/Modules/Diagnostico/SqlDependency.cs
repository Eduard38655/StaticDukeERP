namespace DukeERP.Domain.Modules.Diagnostico;

public sealed record SqlDependency(
    string Origen,
    string Destino,
    DisponibilidadDependencia Disponibilidad,
    ClasificacionDependencia Clasificacion);
