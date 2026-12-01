using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>
/// Ejecuta un procedimiento legacy existente tal cual, dentro de una transacción con sp_getapplock. Consume todos
/// los resultsets, distingue rechazo de validación (Retorno vacío + cErrorMessage) de fallo técnico (cErrorNumber),
/// verifica la postcondición declarada y solo entonces confirma. Un ROLLBACK interno del SP nunca se atribuye a éxito.
/// </summary>
public sealed class SqlProcedureExecutor(ISqlConnectionFactory connectionFactory) : IProcedureExecutor
{
    private const int TimeoutSeconds = 60;

    public async Task<ProcedureOutcome> ExecuteAsync(ProcedureCall call, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(call);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, call.LockResource, cancellationToken);
            var parameters = new DynamicParameters();
            foreach (var parameter in call.Parameters) Add(parameters, parameter);
            string? number = null;
            string? message = null;
            var technical = false;
            await ProcedureResultReader.ReadIntoAsync(connection, new CommandDefinition(call.Procedure, parameters, transaction,
                commandTimeout: TimeoutSeconds, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken), rows, cancellationToken);
            foreach (var row in rows)
            {
                if (ProcedureResultReader.Text(row, "Retorno") is { } retorno && !string.IsNullOrWhiteSpace(retorno)) number = retorno.Trim();
                if (ProcedureResultReader.Text(row, "cErrorMessage") is { } error && !string.IsNullOrWhiteSpace(error)) message = error.Trim();
                if (ProcedureResultReader.Text(row, "cErrorNumber") is { Length: > 0 }) technical = true;
            }
            if (technical || transaction.Connection is null) return new(null, message, true);
            if (string.IsNullOrWhiteSpace(number) || number is "0" or "-1" || !string.IsNullOrWhiteSpace(message))
                return new(null, message, false);
            if (call.VerificationSql is not null)
            {
                var verification = new DynamicParameters(call.VerificationParameters);
                verification.Add("Number", number, DbType.AnsiString, size: 10);
                var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(call.VerificationSql, verification, transaction,
                    commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
                if (count != 1) return new(number, null, false, Verified: false);
            }
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return new(number, null, false);
        }
        catch (SqlException exception)
        {
            // El mensaje queda solo para diagnóstico: ProcessResults.Interpret no lo expone en fallos técnicos.
            var procedureMessage = rows.Select(row => ProcedureResultReader.Text(row, "cErrorMessage"))
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
            return new(null, procedureMessage is null ? exception.Message : $"{procedureMessage.Trim()} | {exception.Message}", true);
        }
        finally
        {
            if (!committed && transaction.Connection is not null)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (InvalidOperationException) { /* Un ROLLBACK legacy ya terminó la transacción. */ }
                catch (DbException) { /* La sesión fallida se cierra al liberar la conexión. */ }
            }
        }
    }

    internal static void Add(DynamicParameters parameters, ProcedureParameter parameter)
    {
        switch (parameter.Kind)
        {
            case ProcedureParameterKind.Text:
                parameters.Add(parameter.Name, parameter.Value, DbType.AnsiString, size: parameter.Size);
                break;
            case ProcedureParameterKind.Date:
                parameters.Add(parameter.Name, parameter.Value, DbType.Date);
                break;
            case ProcedureParameterKind.Whole:
                parameters.Add(parameter.Name, parameter.Value, DbType.Int32);
                break;
            case ProcedureParameterKind.Tiny:
                parameters.Add(parameter.Name, parameter.Value, DbType.Byte);
                break;
            default:
                parameters.Add(parameter.Name, parameter.Value, DbType.Xml);
                break;
        }
    }
}
