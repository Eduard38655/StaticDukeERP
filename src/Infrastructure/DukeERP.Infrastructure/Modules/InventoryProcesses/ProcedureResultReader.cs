using System.Data;
using System.Data.Common;
using Dapper;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>
/// Lee todas las filas de todos los resultados de un procedimiento legacy. Algunos SP (p. ej. pa_inv_registros)
/// devuelven resultados sin columnas (recuentos de INSERT sin NOCOUNT) que Dapper.QueryMultiple no admite.
/// </summary>
internal static class ProcedureResultReader
{
    public static async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> ReadAllAsync(
        DbConnection connection, CommandDefinition command, CancellationToken cancellationToken)
    {
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        await ReadIntoAsync(connection, command, rows, cancellationToken);
        return rows;
    }

    /// <summary>Igual que <see cref="ReadAllAsync"/>, pero conserva en <paramref name="rows"/> lo leído aunque el SP termine en excepción.</summary>
    public static async Task ReadIntoAsync(DbConnection connection, CommandDefinition command,
        List<IReadOnlyDictionary<string, object?>> rows, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rows);
        await using var reader = await connection.ExecuteReaderAsync(command);
        do
        {
            if (reader.FieldCount == 0) continue;
            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, object?>(reader.FieldCount, StringComparer.OrdinalIgnoreCase);
                for (var index = 0; index < reader.FieldCount; index++)
                    row[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
                rows.Add(row);
            }
        }
        while (await reader.NextResultAsync(cancellationToken));
    }

    public static string? Text(IReadOnlyDictionary<string, object?> row, string column) =>
        row.TryGetValue(column, out var value) && value is not null ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) : null;
}
