namespace DukeERP.Domain.Modules.Diagnostico;

public enum TipoObjetoSql
{
    Tabla,
    Vista,
    Procedimiento,
    Funcion
}

public enum EstadoObjetoSql
{
    Ok,
    Roto
}

public enum DisponibilidadDependencia
{
    Disponible,
    Ausente
}

public enum ClasificacionDependencia
{
    DependenciaReal,
    ArtefactoAnalizador
}

public enum CondicionInicio
{
    Bloqueado,
    RequiereRevision,
    Listo
}
