using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace DukeERP.Infrastructure.Modules.Accounting;

/// <summary>
/// 633 Pase a contabilidad. Lee los agregados del día por clase (documentos activos con <c>codtra</c> vacío),
/// la configuración <c>invdbfcuentas</c> y el estado de las cuentas; el posteo llama <c>pa_con_registros</c> tal cual
/// y enlaza los documentos escribiendo el número del asiento en <c>codtra</c>, como hacía el pase legacy.
/// </summary>
public sealed partial class AccountingPostingStore(ISqlConnectionFactory connectionFactory, ILogger<AccountingPostingStore>? logger = null)
    : IAccountingPostingStore
{
    /// <summary>Mismo recurso que 626/632: serializa todas las escrituras de condbfregistros hechas por DukeERP.</summary>
    internal const string LockResource = "DukeERP:condbfregistros:write";

    private const string HintToken = "{hint}";

    /// <summary>Documentos de la clase pendientes de pase: activos, sin enlace contable, fecha civil del día.</summary>
    private static readonly Dictionary<string, string> PendingFilter = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["VE"] = "FROM dbo.invdbfventas {hint} WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecfac >= @From AND fecfac < @ToExclusive",
        ["CP"] = "FROM dbo.invdbfcompras {hint} WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecfac >= @From AND fecfac < @ToExclusive",
        ["IG"] = "FROM dbo.cxcdbfcobros {hint} WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND feccob >= @From AND feccob < @ToExclusive",
        ["DV"] = "FROM dbo.invdbfdevventas {hint} WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecdev >= @From AND fecdev < @ToExclusive",
    };

    /// <summary>Columnas = AmountKey de AccountingPostingRules; «Unsupported» cuenta documentos fuera de la regla confirmada.</summary>
    private static readonly Dictionary<string, string> Aggregates = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["VE"] = """
            SELECT COUNT(*) AS Documents,
                SUM(CASE WHEN ISNULL(moneda, 1) <> 1 OR ISNULL(totfac, 0) <> ISNULL(subtot, 0) - ISNULL(totdes, 0) + ISNULL(totitb, 0) THEN 1 ELSE 0 END) AS Unsupported,
                SUM(CASE WHEN tipfac = 0 THEN ISNULL(totfac, 0) ELSE 0 END) AS CajaContado,
                SUM(CASE WHEN tipfac = 0 THEN ISNULL(totdes, 0) ELSE 0 END) AS DescuentoContado,
                SUM(CASE WHEN tipfac <> 0 THEN ISNULL(totdes, 0) ELSE 0 END) AS DescuentoCredito,
                SUM(CASE WHEN tipfac <> 0 THEN ISNULL(totfac, 0) ELSE 0 END) AS CxcCredito,
                SUM(CASE WHEN tipfac <> 0 THEN ISNULL(subtot, 0) ELSE 0 END) AS VentasCredito,
                SUM(ISNULL(totitb, 0)) AS Itbis,
                SUM(CASE WHEN tipfac = 0 THEN ISNULL(subtot, 0) ELSE 0 END) AS VentasContado
            """,
        ["CP"] = """
            SELECT COUNT(*) AS Documents,
                SUM(CASE WHEN ISNULL(moneda, 1) <> 1 OR ISNULL(tipfac, 0) = 0
                    OR ISNULL(totfac, 0) <> ISNULL(subtot, 0) - ISNULL(totdes, 0) + ISNULL(totitb, 0) + ISNULL(totfle, 0)
                    OR ISNULL(Totalisrretenido, 0) <> 0 OR ISNULL(Totalitbisretenido, 0) <> 0 OR ISNULL(TotalRecargo, 0) <> 0 THEN 1 ELSE 0 END) AS Unsupported,
                SUM(ISNULL(subtot, 0)) AS Compras,
                SUM(ISNULL(totitb, 0)) AS Itbis,
                SUM(ISNULL(totfle, 0)) AS Flete,
                SUM(ISNULL(totdes, 0)) AS Descuento,
                SUM(ISNULL(totfac, 0)) AS CuentasPorPagar
            """,
        ["IG"] = """
            SELECT COUNT(*) AS Documents,
                SUM(CASE WHEN ISNULL(moneda, 1) <> 1 OR ISNULL(totdes, 0) < 0 OR ISNULL(totcob, 0) - ISNULL(totdes, 0) < 0 THEN 1 ELSE 0 END) AS Unsupported,
                SUM(ISNULL(totcob, 0) - ISNULL(totdes, 0)) AS Caja,
                SUM(ISNULL(totdes, 0)) AS Descuento,
                SUM(ISNULL(totcob, 0)) AS CuentasPorCobrar
            """,
        ["DV"] = """
            SELECT COUNT(*) AS Documents,
                SUM(CASE WHEN ISNULL(Moneda, 1) <> 1 OR tipdev IS NULL OR tipdev NOT IN (1, 2, 3) OR ISNULL(totitb, 0) > ISNULL(totdev, 0) THEN 1 ELSE 0 END) AS Unsupported,
                SUM(ISNULL(totdev, 0) - ISNULL(totitb, 0)) AS Devolucion,
                SUM(ISNULL(totitb, 0)) AS Itbis,
                SUM(CASE WHEN tipdev = 1 THEN ISNULL(totdev, 0) ELSE 0 END) AS Voucher,
                SUM(CASE WHEN tipdev = 2 THEN ISNULL(totdev, 0) ELSE 0 END) AS Caja,
                SUM(CASE WHEN tipdev = 3 THEN ISNULL(totdev, 0) ELSE 0 END) AS CuentasPorCobrar
            """,
    };

    private static readonly Dictionary<string, string> LinkTable = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["VE"] = "dbo.invdbfventas", ["CP"] = "dbo.invdbfcompras", ["IG"] = "dbo.cxcdbfcobros", ["DV"] = "dbo.invdbfdevventas",
    };

    private const string ConfigSql = """
        SELECT numero AS Number, MAX(ISNULL(descri, '')) AS Description, MAX(RTRIM(ISNULL(codcue, ''))) AS Account, COUNT(*) AS [Rows]
        FROM dbo.invdbfcuentas WHERE numero IN @Numbers GROUP BY numero ORDER BY numero;
        """;

    private const string AccountsSql = """
        SELECT RTRIM(c.codcue) AS Code, MAX(ISNULL(c.descue, '')) AS Description, CAST(MAX(ISNULL(c.tipcue, 0)) AS int) AS Type,
            CAST(MAX(ISNULL(c.nulo, 0)) AS int) AS Status, COUNT(*) AS Matches
        FROM dbo.condbfcatalogo c
        WHERE RTRIM(c.codcue) IN (SELECT RTRIM(codcue) FROM dbo.invdbfcuentas WHERE numero IN @Numbers AND RTRIM(ISNULL(codcue, '')) <> '')
        GROUP BY RTRIM(c.codcue);
        SELECT COUNT(*) FROM dbo.condbftipos WHERE codtip = @Type AND ISNULL(nulo, 0) = 0;
        """;

    public async Task<IReadOnlyList<PostingAccountConfig>> GetConfigAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<PostingAccountConfig>(new CommandDefinition(ConfigSql,
            new { Numbers = AccountingPostingRules.ConfigNumbers }, cancellationToken: cancellationToken))).ToArray();
    }

    public async Task<PostingDaySnapshot> GetSnapshotAsync(PostingClassRule rule, DateOnly date, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadSnapshotAsync(connection, null, rule, date, locked: false, cancellationToken);
    }

    public async Task<Result<PostingResult>> PostAsync(PostingClassRule rule, DateOnly date, int userCode,
        Func<PostingDaySnapshot, Result<PostingPreview>> plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(plan);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, LockResource, cancellationToken);
            // UPDLOCK+HOLDLOCK: nadie puede añadir, anular ni enlazar documentos de ese día hasta terminar.
            var snapshot = await ReadSnapshotAsync(connection, transaction, rule, date, locked: true, cancellationToken);
            var planned = plan(snapshot);
            if (planned.IsFailure) return await RollbackAsync(transaction, planned.Error, cancellationToken);
            var preview = planned.Value!;

            var (number, diagnostic) = await InsertEntryAsync(connection, transaction, preview, userCode, cancellationToken);
            if (string.IsNullOrWhiteSpace(number))
            {
                if (logger is not null) LogProcedureRejected(logger, rule.Class, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), diagnostic ?? "");
                return await RollbackAsync(transaction, Error.Failure("Accounting.PostingWriteFailed",
                    "pa_con_registros no confirmó el asiento del pase; no se modificó ningún documento."), cancellationToken);
            }

            var verified = await connection.QuerySingleAsync<(int Headers, decimal Debits, decimal Credits, int Lines)>(new CommandDefinition("""
                SELECT COUNT(*), ISNULL(MAX(totdeb), 0), ISNULL(MAX(totcre), 0),
                    (SELECT COUNT(*) FROM dbo.condbfdetregistros WHERE numreg = @Number)
                FROM dbo.condbfregistros WHERE numreg = @Number;
                """, new { Number = number }, transaction, cancellationToken: cancellationToken));
            if (verified.Headers != 1 || verified.Debits != preview.TotalDebits || verified.Credits != preview.TotalCredits
                || verified.Lines != preview.Lines.Count)
            {
                return await RollbackAsync(transaction, Error.Conflict("Accounting.PostingVerificationFailed",
                    $"El asiento {number} no quedó como se planificó (número repetido o renglones distintos); se revirtió."), cancellationToken);
            }

            var linked = await connection.ExecuteAsync(new CommandDefinition(LinkSql(rule.Class),
                Window(date, number), transaction, commandTimeout: 120, cancellationToken: cancellationToken));
            if (linked != preview.Documents)
            {
                return await RollbackAsync(transaction, Error.Conflict("Accounting.PostingChanged",
                    "Los documentos del día cambiaron durante el pase; se revirtió el asiento."), cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return Result<PostingResult>.Success(new PostingResult(number, rule.Class, date, linked, preview.TotalDebits));
        }
        catch
        {
            await SafeRollbackAsync(transaction);
            throw;
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }

    /// <summary>XML de pa_con_registros: Encabezado(Codusu, Retorno, Totdeb, Totcre) y Detalle(Codcue, Mondeb, Moncre, Orden).</summary>
    internal static XElement BuildXml(PostingPreview preview, int userCode)
    {
        ArgumentNullException.ThrowIfNull(preview);
        var header = new XElement("Encabezado",
            new XElement("Codusu", userCode.ToString(CultureInfo.InvariantCulture)),
            new XElement("Retorno", "1"),
            new XElement("Totdeb", preview.TotalDebits.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Totcre", preview.TotalCredits.ToString("0.00", CultureInfo.InvariantCulture)));
        foreach (var line in preview.Lines)
        {
            header.Add(new XElement("Detalle",
                new XElement("Codcue", line.AccountCode),
                new XElement("Mondeb", line.Debit.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Moncre", line.Credit.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Orden", line.Order.ToString(CultureInfo.InvariantCulture))));
        }

        return header;
    }

    /// <summary>Sentencia de enlace (expuesta para pruebas): UPDATE ... SET codtra = @Number con el mismo filtro de pendientes.</summary>
    internal static string LinkSql(string postingClass)
    {
        var filter = PendingFilter[postingClass].Replace(" " + HintToken, "", StringComparison.Ordinal);
        return $"UPDATE {LinkTable[postingClass]} SET codtra = @Number {filter[filter.IndexOf("WHERE", StringComparison.Ordinal)..]}";
    }

    private static async Task<(string? Number, string? Diagnostic)> InsertEntryAsync(DbConnection connection, DbTransaction transaction,
        PostingPreview preview, int userCode, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", BuildXml(preview, userCode).ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("cproceso", "INSERTAR", DbType.String, size: 15);
        parameters.Add("Numero_entrada", "", DbType.String, ParameterDirection.InputOutput, size: 10);
        parameters.Add("Fecha", preview.Date.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Referencia", "", DbType.String, size: 20);
        parameters.Add("Tipo_entrada", preview.EntryType, DbType.String, size: 2);
        parameters.Add("Concepto", preview.Concept, DbType.String, size: 100);
        parameters.Add("numero_ncf", "", DbType.String, size: 19);
        parameters.Add("Concepto2", "", DbType.String, size: 100);
        parameters.Add("Concepto3", "", DbType.String, size: 100);
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        string? failure = null;
        try
        {
            await ProcedureResultReader.ReadIntoAsync(connection, new CommandDefinition("dbo.pa_con_registros", parameters, transaction,
                commandTimeout: 120, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken), rows, cancellationToken);
        }
        catch (DbException exception)
        {
            // El CATCH del SP hace ROLLBACK de toda la transacción externa y SQL Server lo informa como error 266.
            failure = exception.Message;
        }

        var error = rows.Select(row => ProcedureResultReader.Text(row, "cErrorMessage")).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
        var returned = rows.Select(row => ProcedureResultReader.Text(row, "Retorno")?.Trim()).LastOrDefault(text => !string.IsNullOrWhiteSpace(text));
        if (failure is not null || error is not null) return (null, error ?? failure);
        var output = parameters.Get<string?>("Numero_entrada")?.Trim();
        var number = !string.IsNullOrWhiteSpace(returned) ? returned : output;
        return string.IsNullOrWhiteSpace(number) ? (null, "Sin número de entrada.") : (number, null);
    }

    private static async Task<PostingDaySnapshot> ReadSnapshotAsync(DbConnection connection, DbTransaction? transaction,
        PostingClassRule rule, DateOnly date, bool locked, CancellationToken cancellationToken)
    {
        var filter = PendingFilter[rule.Class].Replace(HintToken, locked ? "WITH (UPDLOCK, HOLDLOCK)" : "", StringComparison.Ordinal);
        var sql = Aggregates[rule.Class] + "\n" + filter + ";\n" + ConfigSql + AccountsSql;
        var parameters = new DynamicParameters(Window(date, null));
        parameters.Add("Numbers", AccountingPostingRules.ConfigNumbers);
        parameters.Add("Type", rule.EntryType);
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, parameters, transaction, commandTimeout: 120,
            cancellationToken: cancellationToken));
        var aggregate = (IDictionary<string, object>)await grid.ReadSingleAsync();
        var config = (await grid.ReadAsync<PostingAccountConfig>()).ToArray();
        var accounts = (await grid.ReadAsync<PostingAccountStatus>()).ToArray();
        var entryTypes = await grid.ReadSingleAsync<int>();
        var amounts = rule.Lines.Select(line => line.AmountKey).Distinct(StringComparer.Ordinal)
            .ToDictionary(key => key, key => LedgerSql.Dec(aggregate, key), StringComparer.Ordinal);
        return new PostingDaySnapshot(rule.Class, date, LedgerSql.Int(aggregate, "Documents"), LedgerSql.Int(aggregate, "Unsupported"),
            amounts, config, accounts, entryTypes);
    }

    private static object Window(DateOnly date, string? number) => new
    {
        From = date.ToDateTime(TimeOnly.MinValue),
        ToExclusive = date.AddDays(1).ToDateTime(TimeOnly.MinValue),
        Number = number,
    };

    private static async Task<Result<PostingResult>> RollbackAsync(DbTransaction transaction, Error error, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        await SafeRollbackAsync(transaction);
        return Result<PostingResult>.Failure(error);
    }

    private static async Task SafeRollbackAsync(DbTransaction transaction)
    {
        try
        {
            if (transaction.Connection is not null) await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
            // pa_con_registros ya revirtió la transacción (ROLLBACK en su CATCH).
        }
        catch (DbException)
        {
            // Igual que arriba: no queda transacción activa.
        }
    }

    [LoggerMessage(6331, LogLevel.Warning, "pa_con_registros rechazó el pase {PostingClass} del {Date}: {Diagnostic}")]
    private static partial void LogProcedureRejected(ILogger logger, string postingClass, string date, string diagnostic);
}
