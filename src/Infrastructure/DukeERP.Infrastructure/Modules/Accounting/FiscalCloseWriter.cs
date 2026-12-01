using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Accounting;

public sealed class FiscalCloseWriter : IFiscalCloseWriter
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public FiscalCloseWriter(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<Result<FiscalClose>> ExecuteAsync(
        CreateFiscalCloseCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var parameters = new DynamicParameters();
        parameters.Add("Numero_Periodo", command.Periodo, DbType.Int32);
        parameters.Add("Codusu", command.CodigoUsuario, DbType.Int32);
        parameters.Add("Observaciones", command.Observaciones ?? "", DbType.String, size: 500);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        // 631: el SP no comprueba un cierre previo del período; se serializa con un bloqueo de sesión (el SP abre su
        // propia transacción) y se vuelve a comprobar bajo el bloqueo antes de llamarlo tal cual.
        await SqlApplicationLock.AcquireSessionAsync(connection, JournalEntryEditor.LockResource, cancellationToken);
        List<LegacyProcResult> resultRows;
        try
        {
            var existing = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.condbfcierre_fiscal WHERE idperiodo = @Periodo AND nulo = 0;",
                new { command.Periodo }, cancellationToken: cancellationToken));
            if (existing > 0)
            {
                return Result<FiscalClose>.Failure(Error.Conflict("Accounting.FiscalCloseAlreadyExists",
                    "Ya existe un cierre fiscal registrado para este período."));
            }

            var storedProcedure = new CommandDefinition(
                "dbo.pa_con_cierre_periodo_fiscal",
                parameters,
                commandType: CommandType.StoredProcedure,
                commandTimeout: 300,
                cancellationToken: cancellationToken);
            resultRows = (await connection.QueryAsync<LegacyProcResult>(storedProcedure)).ToList();
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, JournalEntryEditor.LockResource, CancellationToken.None);
        }

        var result = resultRows.FirstOrDefault();
        var numeroEntradaCierre = result?.Retorno?.Trim();

        if (string.IsNullOrWhiteSpace(numeroEntradaCierre))
        {
            var mensaje = string.IsNullOrWhiteSpace(result?.CErrorMessage)
                ? "No se pudo registrar el cierre fiscal."
                : result!.CErrorMessage!;

            return Result<FiscalClose>.Failure(Error.Failure("Accounting.FiscalCloseFailed", mensaje));
        }

        var fiscalClose = await LoadFiscalCloseAsync(connection, numeroEntradaCierre, cancellationToken);
        return fiscalClose is not null
            ? Result<FiscalClose>.Success(fiscalClose)
            : Result<FiscalClose>.Failure(Error.Failure(
                "Accounting.FiscalCloseNotFoundAfterWrite",
                "El cierre fiscal se registró pero no se pudo recuperar su detalle."));
    }

    private static async Task<FiscalClose?> LoadFiscalCloseAsync(
        System.Data.Common.DbConnection connection,
        string codtra,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                idperiodo AS Periodo,
                Totaldebitos AS TotalDebitos,
                Totalcreditos AS TotalCreditos,
                Saldofinal AS SaldoFinal,
                RTRIM(Cuenta_cierre) AS CuentaCierre,
                Observaciones
            FROM dbo.condbfcierre_fiscal
            WHERE codtra = @Codtra;
            """;

        var command = new CommandDefinition(sql, new { Codtra = codtra }, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<FiscalClose>(command);
    }
}
