using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;

namespace DukeERP.Infrastructure.Modules.CxpProcesos;

/// <summary>Resultado interpretado de un procedimiento legacy que devuelve «Retorno» / «cErrorMessage».</summary>
public sealed record LegacyProcedureOutcome(bool Success, string Retorno, string? ErrorMessage, IReadOnlyDictionary<string, object?> LastRow);

/// <summary>
/// Ejecuta procedimientos pa_* que pueden emitir varios conjuntos de resultados (los procedimientos
/// anidados como pa_con_registros también hacen SELECT de su «Retorno» o de su error de validación).
/// Se leen todos los conjuntos y se interpreta el último.
/// </summary>
public static class LegacyProcedure
{
    public static async Task<LegacyProcedureOutcome> ExecuteAsync(
        DbConnection connection,
        string procedure,
        DynamicParameters parameters,
        CancellationToken cancellationToken,
        DbTransaction? transaction = null)
    {
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        using (var grid = await connection.QueryMultipleAsync(new CommandDefinition(
                   procedure,
                   parameters,
                   transaction,
                   commandTimeout: 120,
                   commandType: CommandType.StoredProcedure,
                   cancellationToken: cancellationToken)))
        {
            while (!grid.IsConsumed)
            {
                foreach (var row in await grid.ReadAsync())
                {
                    if (row is IDictionary<string, object?> values)
                    {
                        rows.Add(new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase));
                    }
                }
            }
        }

        return Interpret(rows);
    }

    /// <summary>
    /// Éxito cuando la última fila trae un «Retorno» no vacío distinto de 0/-1 y sin «cErrorMessage».
    /// El mensaje de error es el primero no vacío encontrado (los procs anidados lo emiten antes).
    /// </summary>
    public static LegacyProcedureOutcome Interpret(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows)
    {
        var errorMessage = rows
            .Select(row => Text(row, "cErrorMessage"))
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));
        var last = rows.Count > 0 ? rows[^1] : new Dictionary<string, object?>();
        var retorno = Text(last, "Retorno");
        var success = string.IsNullOrWhiteSpace(errorMessage)
            && !string.IsNullOrWhiteSpace(retorno)
            && retorno is not "0" and not "-1";
        return new LegacyProcedureOutcome(
            success,
            retorno,
            success ? null : NormalizarMensaje(errorMessage ?? "El procedimiento no confirmó la operación."),
            last);
    }

    public static string Text(IReadOnlyDictionary<string, object?> row, string column)
    {
        if (!row.TryGetValue(column, out var value) || value is null || value is DBNull) return string.Empty;
        return value switch
        {
            decimal number => number.ToString("0.##", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture).Trim(),
            _ => value.ToString()?.Trim() ?? string.Empty,
        };
    }

    public static int? Entero(IReadOnlyDictionary<string, object?> row, string column) =>
        int.TryParse(Text(row, column), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>
    /// Los procedimientos fueron escritos con code page OEM (´ = ¢, ó = ¢, á = « », etc.); se limpian los
    /// prefijos «Error:» repetidos para presentar un mensaje legible.
    /// </summary>
    public static string NormalizarMensaje(string message)
    {
        var texto = message
            .Replace("¢", "ó", StringComparison.Ordinal)
            .Replace("£", "ú", StringComparison.Ordinal)
            .Replace(" v lid", " válid", StringComparison.Ordinal)
            .Replace(" est  ", " está ", StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
        return string.Join(" ", texto.Split("Error:", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();
    }
}
