namespace DukeERP.Infrastructure.Persistence;

public sealed class LegacyProcResult
{
    public string? Retorno { get; set; }

    public string? CErrorMessage { get; set; }

    /// <summary>Nombre del procedimiento donde ocurrió el error (OBJECT_NAME(@@PROCID) en el BEGIN CATCH).</summary>
    public string? CErrorProcedure { get; set; }

    /// <summary>Línea del procedimiento donde ocurrió el error (ERROR_LINE() en el BEGIN CATCH).</summary>
    public int? CErrorLine { get; set; }
}
