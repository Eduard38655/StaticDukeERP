using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>Ejecuta procedimientos pa_* que devuelven "Retorno" y, si fallan, "cErrorMessage".</summary>
internal static class LegacyProcedimiento
{
    public static async Task<(bool Exito, string? Mensaje)> EjecutarXmlAsync(DbConnection connection, string procedimiento,
        XElement detalle, object? extra, CancellationToken cancellationToken)
    {
        var parametros = new DynamicParameters(extra);
        parametros.Add("cDetalle_xml", detalle.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        var filas = (await connection.QueryAsync(new CommandDefinition(procedimiento, parametros,
            commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken)))
            .Cast<IDictionary<string, object?>>().ToArray();
        var fila = filas.FirstOrDefault();
        if (fila is null) return (false, "El procedimiento no devolvió resultado.");
        var retorno = fila.TryGetValue("Retorno", out var valor) && valor is not null and not DBNull
            ? Convert.ToDecimal(valor, CultureInfo.InvariantCulture)
            : 0m;
        if (retorno > 0) return (true, null);
        var mensaje = fila.TryGetValue("cErrorMessage", out var texto) && texto is not null and not DBNull
            ? Convert.ToString(texto, CultureInfo.InvariantCulture)
            : null;
        return (false, string.IsNullOrWhiteSpace(mensaje) ? "El procedimiento no registró la operación." : mensaje.Trim());
    }
}
