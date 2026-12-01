using System.Data;
using System.Data.Common;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.Cxc;

/// <summary>
/// Lecturas y grabación de los procesos CxC. La escritura siempre pasa por los procedimientos legacy; sólo la
/// anulación de cobros por adelantado (sin procedimiento) se hace con Dapper en transacción y bloqueo de aplicación.
/// </summary>
public sealed class CxcProcessStore(ISqlConnectionFactory connectionFactory) : ICxcProcessStore
{
    private const int CommandTimeout = 60;

    public async Task<Result<CxcProcessCatalogs>> GetCatalogsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CONVERT(varchar(12), codban) AS Code, RTRIM(desban) AS Description FROM dbo.bandbfbancos WHERE nulo = 0 ORDER BY desban;
            SELECT c.codcue AS Code, RTRIM(c.numcue) AS Number, RTRIM(ISNULL(b.desban, '')) AS BankName,
                   RTRIM(ISNULL(c.cuecon, '')) AS LedgerAccount, CONVERT(int, ISNULL(c.tipcue, 1)) AS Currency
            FROM dbo.bandbfcuentas c LEFT JOIN dbo.bandbfbancos b ON b.codban = c.codban WHERE c.nulo = 0 ORDER BY c.numcue;
            IF (SELECT TOP (1) valor1 FROM dbo.invdbfconfiguracion WHERE numero = 95100) = 2
                SELECT RTRIM(tipo_NCF) AS Code, RTRIM(descripcion) AS Description FROM dbo.ncfdbfencf_tipos WHERE UsoVentas = 1 ORDER BY tipo_NCF;
            ELSE
                SELECT RTRIM(tipo_ncf) AS Code, RTRIM(descripcion) AS Description FROM dbo.gendbfncf WHERE UsoVentas = 1 ORDER BY tipo_ncf;
            SELECT CONVERT(varchar(12), idtipo) AS Code, RTRIM(Descripcion) AS Description FROM dbo.cxcdbfingresos_tipos WHERE Nulo = 0 ORDER BY Descripcion;
            SELECT CONVERT(varchar(12), codmon) AS Code, RTRIM(abrmon) AS Description FROM dbo.invdbfmonedas WHERE nulo = 0 ORDER BY codmon;
            SELECT CONVERT(varchar(12), CodEmp) AS Code, RTRIM(nomemp) AS Description FROM dbo.nomdbfempleados
                WHERE nulo = 0 AND (venemp <> 0 OR CodEmp IN (SELECT codven FROM Duke_Comun.dbo.cxcdbfclientes)) ORDER BY nomemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        var banks = (await grid.ReadAsync<CxcOption>()).ToArray();
        var accounts = (await grid.ReadAsync<CxcBankAccountOption>()).ToArray();
        var ncf = (await grid.ReadAsync<CxcOption>()).ToArray();
        var incomeTypes = (await grid.ReadAsync<CxcOption>()).ToArray();
        var currencies = (await grid.ReadAsync<CxcOption>()).ToArray();
        var sellers = (await grid.ReadAsync<CxcOption>()).ToArray();
        return Result<CxcProcessCatalogs>.Success(new(banks, accounts, ncf, incomeTypes, currencies, sellers));
    }

    public async Task<CxcCustomerSnapshot?> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default)
    {
        if (customerId <= 0) return null;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<CxcCustomerSnapshot>(new CommandDefinition("""
            SELECT c.codcli AS Code, RTRIM(ISNULL(c.nomcli, '')) AS Name, RTRIM(ISNULL(c.rnccli, '')) AS Rnc,
                   RTRIM(ISNULL(c.dircli, '')) AS Address, RTRIM(ISNULL(c.telcli, '')) AS Phone, CONVERT(int, ISNULL(c.codven, 0)) AS SellerId,
                   CONVERT(int, ISNULL(c.codcon, 0)) AS ConditionId, CONVERT(int, ISNULL(k.candia, 0)) AS ConditionDays, CONVERT(int, ISNULL(c.nulo, 0)) AS RawStatus
            FROM Duke_Comun.dbo.cxcdbfclientes c
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones k ON k.CodCon = c.codcon
            WHERE c.codcli = @CustomerId;
            """, new { CustomerId = customerId }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<CxcPendingInvoice>> GetPendingInvoicesAsync(int customerId, int? currency,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await PendingAsync(connection, null, customerId, currency, null, cancellationToken);
    }

    public async Task<IReadOnlyList<CxcOpenAdvance>> GetOpenAdvancesAsync(int customerId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await AdvancesAsync(connection, null, customerId, cancellationToken);
    }

    public async Task<CxcBankAccountOption?> GetBankAccountAsync(int accountId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<CxcBankAccountOption>(new CommandDefinition("""
            SELECT c.codcue AS Code, RTRIM(c.numcue) AS Number, RTRIM(ISNULL(b.desban, '')) AS BankName,
                   RTRIM(ISNULL(c.cuecon, '')) AS LedgerAccount, CONVERT(int, ISNULL(c.tipcue, 1)) AS Currency
            FROM dbo.bandbfcuentas c LEFT JOIN dbo.bandbfbancos b ON b.codban = c.codban
            WHERE c.codcue = @AccountId AND c.nulo = 0;
            """, new { AccountId = accountId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> BankExistsAsync(int bankId, CancellationToken cancellationToken = default)
    {
        if (bankId <= 0) return false;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.bandbfbancos WHERE codban = @BankId AND nulo = 0;", new { BankId = bankId },
            cancellationToken: cancellationToken)) > 0;
    }

    public async Task<bool> AccountsAreActiveAsync(IReadOnlyCollection<string> accounts, CancellationToken cancellationToken = default)
    {
        if (accounts.Count == 0) return true;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var active = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(DISTINCT RTRIM(codcue)) FROM dbo.condbfcatalogo WHERE nulo = 0 AND RTRIM(codcue) IN @Accounts;",
            new { Accounts = accounts.ToArray() }, cancellationToken: cancellationToken));
        return active == accounts.Count;
    }

    public async Task<decimal> GetRncThresholdAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            "SELECT TOP (1) valor1 FROM dbo.invdbfconfiguracion WHERE numero = 13053;", cancellationToken: cancellationToken)) ?? 0m;
    }

    public async Task<Result<CxcProcessResult>> CreateAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var (procedure, detail, outputName) = document.Kind switch
        {
            CxcDocumentKinds.Collections => ("dbo.pa_cxc_cobros", CxcProcessXml.Collection(document), (string?)null),
            CxcDocumentKinds.Notes => ("dbo.pa_cxc_debcre", CxcProcessXml.Note(document), null),
            CxcDocumentKinds.InvoiceRecords => ("dbo.pa_cxc_registros_detalles", CxcProcessXml.InvoiceRecord(document), "cNumreg"),
            CxcDocumentKinds.OtherIncome => ("dbo.pa_cxc_otros_ingresos", CxcProcessXml.OtherIncome(document), "cNumcob"),
            CxcDocumentKinds.ReturnedChecks => ("dbo.pa_cxc_cheques_devueltos", CxcProcessXml.ReturnedCheck(document), "cNumreg"),
            CxcDocumentKinds.FutureChecks => ("dbo.pa_cxc_chequesfuturos", CxcProcessXml.FutureCheck(document), null),
            CxcDocumentKinds.Advances => ("dbo.pa_cxc_cobros_adelantado", CxcProcessXml.Advance(document), "cNumcob"),
            _ => throw new ArgumentOutOfRangeException(nameof(document), document.Kind, "Tipo de documento CxC no soportado.")
        };
        var takesAccounting = document.Kind is not (CxcDocumentKinds.Collections or CxcDocumentKinds.FutureChecks);
        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", detail.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        if (takesAccounting)
            parameters.Add("Contabilidad_xml", CxcProcessXml.Accounting(document.Totals.AccountingType, document.Totals.Accounting,
                document.UserId).ToString(SaveOptions.DisableFormatting), DbType.Xml);
        if (outputName is not null) parameters.Add(outputName, string.Empty, DbType.AnsiString, ParameterDirection.InputOutput, 10);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var resource = LockResource(document);
        await SqlApplicationLock.AcquireSessionAsync(connection, resource, cancellationToken);
        try
        {
            var stale = await VerifyBalancesAsync(connection, document, cancellationToken);
            if (stale is not null) return Result<CxcProcessResult>.Failure(stale);
            var outcome = await ExecuteLegacyAsync(connection, null, procedure, parameters, cancellationToken);
            if (!outcome.Success) return Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(outcome.Message));
            var ncf = document.Kind switch
            {
                CxcDocumentKinds.Notes => await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                    "SELECT RTRIM(ncfreg) FROM dbo.cxcdbfdebcre WHERE numreg = @Number;", new { outcome.Number }, cancellationToken: cancellationToken)),
                CxcDocumentKinds.InvoiceRecords => await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                    "SELECT RTRIM(ncfreg) FROM dbo.cxcdbfregistros WHERE numreg = @Number;", new { outcome.Number }, cancellationToken: cancellationToken)),
                _ => null
            };
            return Result<CxcProcessResult>.Success(new(document.Kind, outcome.Number, ncf ?? string.Empty, document.Totals.Total));
        }
        catch (SqlException exception)
        {
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(exception.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, resource, CancellationToken.None);
        }
    }

    public async Task<Result<CxcProcessResult>> ApplyAdvancesAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", CxcProcessXml.AdvanceApplication(document).ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("Contabilidad_xml", CxcProcessXml.Accounting(string.Empty, [], document.UserId).ToString(SaveOptions.DisableFormatting), DbType.Xml);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var resource = LockResource(document);
        await SqlApplicationLock.AcquireSessionAsync(connection, resource, cancellationToken);
        try
        {
            var command = (CxcAdvanceApplicationCommand)document.Command;
            var pending = await PendingAsync(connection, null, document.Customer!.Code, null, null, cancellationToken);
            var advances = await AdvancesAsync(connection, null, document.Customer.Code, cancellationToken);
            var (_, _, error) = CxcProcessCalculator.AdvanceApplication(command, pending, advances);
            if (error is not null) return Result<CxcProcessResult>.Failure(error);
            var outcome = await ExecuteLegacyAsync(connection, null, "dbo.pa_cxc_aplicar_depositos", parameters, cancellationToken);
            return outcome.Success
                ? Result<CxcProcessResult>.Success(new(CxcDocumentKinds.Advances, outcome.Number, string.Empty, document.Totals.Total))
                : Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(outcome.Message));
        }
        catch (SqlException exception)
        {
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(exception.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, resource, CancellationToken.None);
        }
    }

    public async Task<Result<CxcProcessResult>> CancelAsync(CxcCancellation cancellation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var state = await connection.QuerySingleOrDefaultAsync<CancelState>(new CommandDefinition(CancelStateSql(cancellation.Kind),
            new { cancellation.Number }, cancellationToken: cancellationToken));
        if (state is null) return Result<CxcProcessResult>.Failure(CxcProcessErrors.DocumentNotFound(cancellation.Number));
        if (state.Nulo != 0) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("El documento ya está anulado."));
        var guard = cancellation.Kind switch
        {
            // Mejora sobre el legacy: pa_cxc_cheques_devueltos_cancelacion no verifica cobros aplicados al cheque.
            CxcDocumentKinds.ReturnedChecks when state.Balance != state.Total => "El cheque devuelto tiene cobros o notas aplicados; anúlelos primero.",
            CxcDocumentKinds.InvoiceRecords when state.Balance != state.Total => "La factura tiene ingresos o créditos aplicados; no se puede anular.",
            CxcDocumentKinds.FutureChecks when state.Applied.Trim().Length > 0 => $"El cheque futuro ya fue cobrado en {state.Applied.Trim()}.",
            CxcDocumentKinds.Advances when state.Balance != state.Total => "El cobro por adelantado tiene aplicaciones; no se puede anular.",
            _ => null
        };
        if (guard is not null) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel(guard));

        var resource = "DukeERP:Cxc:Cliente:" + state.CustomerId;
        await SqlApplicationLock.AcquireSessionAsync(connection, resource, cancellationToken);
        try
        {
            if (cancellation.Kind == CxcDocumentKinds.Advances)
                return await CancelAdvanceAsync(connection, cancellation, cancellationToken);
            var (procedure, numberParameter) = cancellation.Kind switch
            {
                CxcDocumentKinds.InvoiceRecords => ("dbo.pa_cxc_registros_cancelacion", "Numreg"),
                CxcDocumentKinds.Collections => ("dbo.pa_cxc_cobros_cancelacion", "Numcob"),
                CxcDocumentKinds.Notes => ("dbo.pa_cxc_debcre_cancelacion", "Numreg"),
                CxcDocumentKinds.OtherIncome => ("dbo.pa_cxc_otros_ingresos_cancelacion", "Numreg"),
                CxcDocumentKinds.ReturnedChecks => ("dbo.pa_cxc_cheques_devueltos_cancelacion", "Numreg"),
                // Defecto heredado: este procedimiento llama pa_gen_auditoria_cancelacion con @idingreso (parámetro
                // inexistente) y suma pagfut en vez de restarlo; se invoca tal cual y su error se devuelve al usuario.
                _ => ("dbo.pa_cxc_chequesfuturos_cancelacion", "Numcob")
            };
            var parameters = new DynamicParameters();
            parameters.Add(numberParameter, cancellation.Number, DbType.AnsiString, size: 10);
            parameters.Add("Notcan", cancellation.Reason, DbType.AnsiString, size: 100);
            parameters.Add("Feccan", cancellation.Date.ToDateTime(TimeOnly.MinValue), DbType.Date);
            parameters.Add("Usucan", cancellation.UserId, DbType.Int32);
            parameters.Add("Sucursal", cancellation.Branch, DbType.Byte);
            var outcome = await ExecuteLegacyAsync(connection, null, procedure, parameters, cancellationToken);
            return outcome.Success
                ? Result<CxcProcessResult>.Success(new(cancellation.Kind, cancellation.Number, string.Empty, state.Total))
                : Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(outcome.Message));
        }
        catch (SqlException exception)
        {
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.ProcedureFailed(exception.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, resource, CancellationToken.None);
        }
    }

    public async Task<CxcDocumentDetail?> GetDocumentAsync(string kind, string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await connection.QuerySingleOrDefaultAsync<DetailRow>(new CommandDefinition(CxcProcessSql.Header(kind),
            new { Number = number }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        if (header is null) return null;
        var lines = (await connection.QueryAsync<CxcDocumentLine>(new CommandDefinition(CxcProcessSql.Lines(kind),
            new { Number = number }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken))).ToArray();
        var accounting = string.IsNullOrWhiteSpace(header.AccountingEntry) ? [] : (await connection.QueryAsync<CxcAccountingLine>(
            new CommandDefinition("""
                SELECT RTRIM(d.codcue) AS Account, CONVERT(decimal(18,2), d.mondeb) AS Debit, CONVERT(decimal(18,2), d.moncre) AS Credit, CONVERT(int, d.orden) AS [Order],
                       RTRIM(ISNULL(c.descue, '')) AS Description
                FROM dbo.condbfdetregistros d LEFT JOIN dbo.condbfcatalogo c ON c.codcue = d.codcue
                WHERE d.numreg = @Entry ORDER BY d.orden;
                """, new { Entry = header.AccountingEntry.Trim() }, cancellationToken: cancellationToken))).ToArray();
        return header.ToDetail(kind, lines, accounting);
    }

    private static async Task<Result<CxcProcessResult>> CancelAdvanceAsync(DbConnection connection, CxcCancellation cancellation,
        CancellationToken cancellationToken)
    {
        // Sin procedimiento legacy: se replica la anulación de los demás documentos CxC (estatus, asiento y auditoría).
        var row = await connection.QuerySingleOrDefaultAsync<AdvanceCancelRow>(new CommandDefinition("""
            SELECT i.fecreg AS Date, RTRIM(ISNULL(i.codtra, '')) AS Entry,
                   dbo.fun_gen_obtener_estatus_periodo_contable(i.fecreg) AS Period,
                   ISNULL((SELECT TOP (1) CONVERT(int, Valor) FROM dbo.nomdbfpermisos2 WHERE CodEmp = @UserId AND Numero = 1001), 0) AS PreviousDates,
                   (SELECT COUNT(*) FROM dbo.nomdbfempleados WHERE codemp = @UserId) AS UserExists
            FROM dbo.cxcdbfingresos i WHERE i.numreg = @Number;
            """, new { cancellation.Number, cancellation.UserId }, cancellationToken: cancellationToken));
        if (row is null) return Result<CxcProcessResult>.Failure(CxcProcessErrors.DocumentNotFound(cancellation.Number));
        if (row.UserExists == 0) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("El código del empleado no existe."));
        if (row.Period == 1) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("El periodo contable esta cerrado, no se puede cancelar."));
        if (row.Period == -1) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("El periodo contable no existe."));
        if (row.PreviousDates != 1 && row.Date.Date != DateTime.Today)
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("No tiene permisos para cancelar registros de fechas anteriores."));

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var parameters = new { cancellation.Number, Date = cancellation.Date.ToDateTime(TimeOnly.MinValue), cancellation.Reason, cancellation.UserId };
        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.cxcdbfingresos SET nulo = 1, feccan = @Date, notcan = @Reason, usucan = @UserId, balreg = 0
            WHERE numreg = @Number AND nulo = 0 AND balreg = totreg;
            """, parameters, transaction, cancellationToken: cancellationToken));
        if (updated != 1)
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.CannotCancel("El cobro por adelantado cambió o tiene aplicaciones."));
        if (row.Entry.Length > 0)
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.condbfregistros SET nulo = 1, feccan = @Date, notcan = @Reason, usucan = @UserId WHERE numreg = @Entry;",
                new { parameters.Date, parameters.Reason, parameters.UserId, row.Entry }, transaction, cancellationToken: cancellationToken));
        var audit = new DynamicParameters();
        audit.Add("idRegistro", 0, DbType.Int32, ParameterDirection.InputOutput);
        audit.Add("Idusuario", cancellation.UserId, DbType.Int32);
        audit.Add("Idmodulo", 2, DbType.Int32);
        audit.Add("Proceso", "COBRO POR ADELANTADO", DbType.AnsiString);
        audit.Add("Funcion", "CANCELACION", DbType.AnsiString);
        audit.Add("Nota", cancellation.Reason, DbType.AnsiString);
        audit.Add("documento", cancellation.Number, DbType.AnsiString);
        audit.Add("Codigo", 0, DbType.Int32);
        await connection.ExecuteAsync(new CommandDefinition("dbo.pa_gen_auditoria_cancelacion", audit, transaction,
            commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return Result<CxcProcessResult>.Success(new(CxcDocumentKinds.Advances, cancellation.Number, string.Empty, 0));
    }

    /// <summary>Revalida, ya con el bloqueo del cliente, que los balances no cambiaron desde la validación.</summary>
    private static async Task<DukeERP.Domain.Common.Errors.Error?> VerifyBalancesAsync(DbConnection connection, CxcPreparedDocument document,
        CancellationToken cancellationToken)
    {
        if (document.Customer is null) return null;
        var lines = document.Command switch
        {
            CxcCollectionCommand command => command.Applications.Select(line => (line.InvoiceNumber, line.Amount, false)),
            CxcNoteCommand { Type: 2 } command => command.Applications.Select(line => (line.InvoiceNumber, line.Amount, false)),
            CxcFutureCheckCommand command => command.Applications.Select(line => (line.InvoiceNumber, line.Amount, true)),
            _ => []
        };
        var requested = lines.ToArray();
        if (requested.Length == 0) return null;
        var current = await PendingAsync(connection, null, document.Customer.Code, null,
            requested.Select(line => line.InvoiceNumber.Trim()).ToArray(), cancellationToken);
        foreach (var (number, amount, future) in requested)
        {
            var invoice = current.FirstOrDefault(item => string.Equals(item.Number.Trim(), number.Trim(), StringComparison.OrdinalIgnoreCase));
            if (invoice is null) return CxcProcessErrors.InvoiceNotAvailable(number);
            if (amount > invoice.Balance - (future ? invoice.FutureCheck : 0)) return CxcProcessErrors.ExceedsBalance(number);
        }
        return null;
    }

    private static async Task<IReadOnlyList<CxcPendingInvoice>> PendingAsync(DbConnection connection, DbTransaction? transaction,
        int customerId, int? currency, string[]? numbers, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<CxcPendingInvoice>(new CommandDefinition($"""
            SELECT RTRIM(r.numreg) AS Number, r.fecreg AS Date, r.fecven AS DueDate, RTRIM(ISNULL(r.refreg, '')) AS Reference,
                   RTRIM(ISNULL(r.ncfreg, '')) AS Ncf, CONVERT(int, ISNULL(r.tipreg, 0)) AS RecordType, CONVERT(int, ISNULL(r.moneda, 1)) AS Currency,
                   CONVERT(int, ISNULL(r.codven, 0)) AS SellerId, ISNULL(r.totreg, 0) AS Total, ISNULL(r.totitb, 0) AS Itbis,
                   ISNULL(r.monexc, 0) AS Exempt, ISNULL(r.balreg, 0) AS Balance, ISNULL(r.pagfut, 0) AS FutureCheck
            FROM dbo.cxcdbfregistros r
            WHERE r.codcli = @CustomerId AND r.nulo = 0 AND r.balreg > 0
              AND (@Currency IS NULL OR ISNULL(r.moneda, 1) = @Currency)
              {(numbers is null ? string.Empty : "AND r.numreg IN @Numbers")}
            ORDER BY r.fecreg, r.numreg;
            """, new { CustomerId = customerId, Currency = currency, Numbers = numbers }, transaction,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken))).ToArray();

    private static async Task<IReadOnlyList<CxcOpenAdvance>> AdvancesAsync(DbConnection connection, DbTransaction? transaction,
        int customerId, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<CxcOpenAdvance>(new CommandDefinition("""
            SELECT RTRIM(i.numreg) AS Number, i.fecreg AS Date, RTRIM(ISNULL(i.refreg, '')) AS Reference,
                   RTRIM(ISNULL(i.conreg, '')) AS Concept, CONVERT(int, ISNULL(i.moneda, 1)) AS Currency, CONVERT(decimal(18,2), i.totreg) AS Total, CONVERT(decimal(18,2), i.balreg) AS Balance
            FROM dbo.cxcdbfingresos i
            WHERE i.codcli = @CustomerId AND i.nulo = 0 AND i.balreg > 0
              AND EXISTS (SELECT 1 FROM dbo.Invdbfsecuencias s WHERE s.numero = 37 AND i.numreg LIKE RTRIM(s.Letra) + '%')
            ORDER BY i.fecreg, i.numreg;
            """, new { CustomerId = customerId }, transaction, commandTimeout: CommandTimeout, cancellationToken: cancellationToken))).ToArray();

    /// <summary>
    /// Ejecuta el procedimiento y recorre todos sus conjuntos de resultados: los anidados (secuencias, contabilidad)
    /// pueden devolver filas propias; el resultado del documento es el último con columna <c>Retorno</c>.
    /// </summary>
    internal static async Task<LegacyOutcome> ExecuteLegacyAsync(DbConnection connection, DbTransaction? transaction, string procedure,
        DynamicParameters parameters, CancellationToken cancellationToken)
    {
        string? number = null, message = null;
        await using (var reader = await connection.ExecuteReaderAsync(new CommandDefinition(procedure, parameters, transaction,
            CommandTimeout, CommandType.StoredProcedure, cancellationToken: cancellationToken)))
        {
            do
            {
                var retorno = Ordinal(reader, "Retorno");
                var error = Ordinal(reader, "cErrorMessage");
                while (await reader.ReadAsync(cancellationToken))
                {
                    if (retorno >= 0) number = reader.IsDBNull(retorno) ? string.Empty : Convert.ToString(reader.GetValue(retorno), System.Globalization.CultureInfo.InvariantCulture)?.Trim();
                    if (error >= 0 && !reader.IsDBNull(error)) message = reader.GetString(error).Trim();
                    else if (retorno >= 0) message = null;
                }
            } while (await reader.NextResultAsync(cancellationToken));
        }

        var success = !string.IsNullOrWhiteSpace(number) && number != "0" && string.IsNullOrWhiteSpace(message);
        return new(success, number ?? string.Empty, string.IsNullOrWhiteSpace(message)
            ? "El procedimiento no confirmó la operación." : message!);
    }

    private static int Ordinal(DbDataReader reader, string name)
    {
        for (var index = 0; index < reader.FieldCount; index++)
            if (string.Equals(reader.GetName(index), name, StringComparison.OrdinalIgnoreCase)) return index;
        return -1;
    }

    private static string LockResource(CxcPreparedDocument document) =>
        document.Customer is null ? "DukeERP:Cxc:OtrosIngresos" : "DukeERP:Cxc:Cliente:" + document.Customer.Code;

    private static string CancelStateSql(string kind) => kind switch
    {
        CxcDocumentKinds.InvoiceRecords => "SELECT ISNULL(nulo,0) AS Nulo, totreg AS Total, balreg AS Balance, ISNULL(codcli,0) AS CustomerId, '' AS Applied FROM dbo.cxcdbfregistros WHERE numreg = @Number AND tipreg = 1;",
        CxcDocumentKinds.ReturnedChecks => "SELECT ISNULL(nulo,0) AS Nulo, totreg AS Total, balreg AS Balance, ISNULL(codcli,0) AS CustomerId, '' AS Applied FROM dbo.cxcdbfregistros WHERE numreg = @Number AND tipreg = 5;",
        CxcDocumentKinds.Collections => "SELECT ISNULL(nulo,0) AS Nulo, totcob AS Total, totcob AS Balance, ISNULL(codcli,0) AS CustomerId, '' AS Applied FROM dbo.cxcdbfcobros WHERE numcob = @Number;",
        CxcDocumentKinds.Notes => "SELECT ISNULL(nulo,0) AS Nulo, totreg AS Total, totreg AS Balance, ISNULL(codcli,0) AS CustomerId, '' AS Applied FROM dbo.cxcdbfdebcre WHERE numreg = @Number;",
        CxcDocumentKinds.FutureChecks => "SELECT ISNULL(nulo,0) AS Nulo, totcob AS Total, totcob AS Balance, ISNULL(codcli,0) AS CustomerId, RTRIM(ISNULL(estcob,'')) AS Applied FROM dbo.cxcdbfchequesfuturos WHERE numcob = @Number;",
        CxcDocumentKinds.Advances => $"SELECT ISNULL(nulo,0) AS Nulo, totreg AS Total, balreg AS Balance, ISNULL(codcli,0) AS CustomerId, '' AS Applied FROM dbo.cxcdbfingresos i WHERE numreg = @Number AND {CxcProcessSql.AdvancePredicate};",
        _ => $"SELECT ISNULL(nulo,0) AS Nulo, totreg AS Total, totreg AS Balance, 0 AS CustomerId, '' AS Applied FROM dbo.cxcdbfingresos i WHERE numreg = @Number AND NOT {CxcProcessSql.AdvancePredicate};"
    };

    internal sealed record LegacyOutcome(bool Success, string Number, string Message);

    private sealed record CancelState
    {
        public int Nulo { get; init; }
        public decimal Total { get; init; }
        public decimal Balance { get; init; }
        public int CustomerId { get; init; }
        public string Applied { get; init; } = string.Empty;
    }

    private sealed record AdvanceCancelRow
    {
        public DateTime Date { get; init; }
        public string Entry { get; init; } = string.Empty;
        public int Period { get; init; }
        public int PreviousDates { get; init; }
        public int UserExists { get; init; }
    }
}
