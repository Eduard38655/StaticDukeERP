using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.NCF;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.NCF;

/// <summary>
/// 800 Secuencia NCF sobre dbo.ncfdbfencf_secuencia.
/// Alta: pa_ncf_encf_registro_secuencia tal cual (id = MAX+1 sin bloqueo, secuencia = Inicio-1, sin control de solapes;
/// el bloqueo de aplicación y la guarda de solapes cubren esos defectos desde DukeERP).
/// Modificación: no existe SP; UPDATE de campos administrativos en transacción con bloqueo.
/// </summary>
public sealed class FiscalSequenceStore(ISqlConnectionFactory connectionFactory) : IFiscalSequenceStore
{
    internal const string LockResource = "DukeERP:ncfdbfencf_secuencia:write";

    public async Task<Result<int>> CreateAsync(CreateFiscalSequenceCommand command, Func<IReadOnlyList<FiscalSequenceState>, Result> guard,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(guard);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
        try
        {
            var existing = await ReadAsync(connection, null, command.TipoNcf, command.Serie, null, cancellationToken);
            var allowed = guard(existing);
            if (allowed.IsFailure) return Result<int>.Failure(allowed.Error);
            var xml = BuildXml(command);
            var rows = (await connection.QueryAsync(new CommandDefinition("dbo.pa_ncf_encf_registro_secuencia",
                new { cDetalle_xml = xml.ToString(SaveOptions.DisableFormatting) }, commandType: CommandType.StoredProcedure,
                commandTimeout: 30, cancellationToken: cancellationToken))).Cast<IDictionary<string, object>>().ToArray();
            if (rows.Length == 1 && !rows[0].ContainsKey("cErrorMessage")
                && int.TryParse(Convert.ToString(rows[0]["Retorno"], CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
                && id > 0)
            {
                return Result<int>.Success(id);
            }

            var message = rows.Select(row => row.TryGetValue("cErrorMessage", out var error) ? Convert.ToString(error, CultureInfo.InvariantCulture) : null)
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
            return Result<int>.Failure(Error.Failure("Fiscal.SequenceWriteFailed", message ?? "No se confirmó el registro de la secuencia."));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
        }
    }

    public async Task<Result> UpdateAsync(UpdateFiscalSequenceCommand command, Func<FiscalSequenceState?, IReadOnlyList<FiscalSequenceState>, Result> guard,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(guard);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, LockResource, cancellationToken);
        var current = await ReadAsync(connection, transaction, null, null, command.IdRegistro, cancellationToken);
        var item = current.Count > 0 ? current[0] : null;
        var siblings = item is null ? [] : await ReadAsync(connection, transaction, item.TipoNcf, item.Serie, null, cancellationToken);
        var allowed = guard(item is null ? null : item with { Coincidencias = current.Count }, siblings);
        if (allowed.IsFailure)
        {
            await transaction.RollbackAsync(cancellationToken);
            return allowed;
        }

        const string sql = """
            UPDATE dbo.ncfdbfencf_secuencia
            SET numero_solicitud = @NumeroSolicitud, numero_autorizacion = @NumeroAutorizacion, fin = @Fin,
                ncf_aprobados = @Fin - inicio + 1, fec_ven_ncf = @FechaVencimiento
            WHERE id_registro = @IdRegistro AND nulo = 0 AND secuencia <= @Fin;
            """;
        var affected = await connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            command.NumeroSolicitud, command.NumeroAutorizacion, command.Fin, FechaVencimiento = command.FechaVencimiento.Date, command.IdRegistro
        }, transaction, cancellationToken: cancellationToken));
        if (affected != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result.Failure(Error.Conflict("Fiscal.ChangedDuringWrite", "El rango cambió mientras se guardaba. Vuelva a consultarlo."));
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    internal static XElement BuildXml(CreateFiscalSequenceCommand command) => new("Encabezado",
        new XElement("Fecha_solicitud", command.FechaSolicitud.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        new XElement("Numero_solicitud", command.NumeroSolicitud),
        new XElement("Numero_autorizacion", command.NumeroAutorizacion),
        new XElement("Tipo_ncf", command.TipoNcf),
        new XElement("Serie", command.Serie),
        new XElement("Ncf_aprobados", command.Fin - command.Inicio + 1),
        new XElement("Inicio", command.Inicio),
        new XElement("Fin", command.Fin),
        new XElement("Fecven_ncf", command.FechaVencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        new XElement("Usuario", command.Usuario));

    private static async Task<IReadOnlyList<FiscalSequenceState>> ReadAsync(DbConnection connection, DbTransaction? transaction,
        string? tipo, string? serie, int? id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id_registro AS IdRegistro, RTRIM(Tipo_ncf) AS TipoNcf, RTRIM(Serie) AS Serie, inicio AS Inicio, fin AS Fin,
                secuencia AS Secuencia, nulo AS Nulo, Fecha
            FROM dbo.ncfdbfencf_secuencia
            WHERE (@Id IS NULL OR id_registro = @Id) AND (@Tipo IS NULL OR Tipo_ncf = @Tipo) AND (@Serie IS NULL OR Serie = @Serie);
            """;
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new { Id = id, Tipo = tipo, Serie = serie }, transaction,
            cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(row => new FiscalSequenceState(
            Convert.ToInt32(row["IdRegistro"], CultureInfo.InvariantCulture), Convert.ToString(row["TipoNcf"], CultureInfo.InvariantCulture) ?? "",
            Convert.ToString(row["Serie"], CultureInfo.InvariantCulture) ?? "", Convert.ToInt32(row["Inicio"], CultureInfo.InvariantCulture),
            Convert.ToInt32(row["Fin"], CultureInfo.InvariantCulture), Convert.ToInt32(row["Secuencia"], CultureInfo.InvariantCulture),
            Convert.ToInt32(row["Nulo"], CultureInfo.InvariantCulture), Convert.ToDateTime(row["Fecha"], CultureInfo.InvariantCulture), 1)).ToArray();
    }
}
