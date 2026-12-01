using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>Fila de retorno de los pa_nom_*: Retorno (numérico o texto) y cErrorMessage en errores.</summary>
internal sealed class NominaProcResultado
{
    public object? Retorno { get; set; }
    public string? CErrorMessage { get; set; }

    public string RetornoTexto => Convert.ToString(Retorno, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
}

internal static class NominaProcedimientos
{
    /// <summary>
    /// Ejecuta un pa_nom_* que maneja su propia transacción (no se envuelve en una transacción .NET) y
    /// devuelve la última fila de resultado; los procedimientos anidados (pa_con_registros) pueden
    /// emitir conjuntos previos.
    /// </summary>
    public static async Task<NominaProcResultado?> EjecutarAsync(
        DbConnection connection,
        string procedimiento,
        IReadOnlyList<(string Nombre, XElement Xml)> parametros,
        CancellationToken cancellationToken)
    {
        var dynamicParameters = new DynamicParameters();
        foreach (var (nombre, xml) in parametros)
        {
            dynamicParameters.Add(nombre, xml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        }

        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(
            procedimiento, dynamicParameters, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        NominaProcResultado? ultimo = null;
        while (!grid.IsConsumed)
        {
            var filas = (await grid.ReadAsync<NominaProcResultado>()).ToList();
            if (filas.Count > 0) ultimo = filas[^1];
        }

        return ultimo;
    }

    public static Result<int> NumeroEntero(NominaProcResultado? resultado, string procedimiento)
    {
        var texto = resultado?.RetornoTexto ?? string.Empty;
        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var numero) && numero > 0
               && string.IsNullOrWhiteSpace(resultado?.CErrorMessage)
            ? Result<int>.Success((int)numero)
            : Result<int>.Failure(NominaErrors.ProcedimientoFallo(procedimiento, resultado?.CErrorMessage));
    }
}
