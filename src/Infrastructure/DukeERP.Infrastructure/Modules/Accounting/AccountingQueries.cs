using Dapper;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Infrastructure.Modules.Accounting;

public sealed class AccountingQueries : IAccountingQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public AccountingQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                RTRIM(codcue) AS Codigo,
                descue AS Descripcion,
                CAST(tipcue AS int) AS Tipo,
                CAST(natcue AS int) AS Naturaleza,
                CAST(grucue AS int) AS Grupo,
                nivcue AS Nivel
            FROM dbo.condbfcatalogo
            WHERE nulo = 0
            ORDER BY codcue;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
        var accounts = await connection.QueryAsync<Account>(command);
        return accounts.AsList();
    }

    public async Task<IReadOnlyList<JournalEntryType>> GetEntryTypesAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codtip AS Codigo,
                destip AS Descripcion
            FROM dbo.condbftipos
            WHERE nulo = 0
            ORDER BY codtip;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
        var entryTypes = await connection.QueryAsync<JournalEntryType>(command);
        return entryTypes.AsList();
    }

    public async Task<IReadOnlyList<AccountingPeriod>> GetPeriodsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                numper AS Anio,
                Ordper AS Mes,
                RTRIM(desper) AS Descripcion,
                fecini AS FechaInicio,
                fecfin AS FechaFin,
                estper AS Estado
            FROM dbo.condbfperiodos
            ORDER BY numper, Ordper;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
        var periods = await connection.QueryAsync<AccountingPeriod>(command);
        return periods.AsList();
    }

    public async Task<IReadOnlyList<JournalEntryWithLines>> GetJournalEntriesWithLinesAsync(
        DateTime desde,
        DateTime hasta,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                RTRIM(numreg) AS Numreg,
                fecreg AS Fecreg,
                RTRIM(refreg) AS Refreg,
                totdeb AS Totdeb,
                totcre AS Totcre,
                conreg AS Conreg,
                nulo AS Nulo,
                RTRIM(codcue) AS Codcue,
                mondeb AS Mondeb,
                moncre AS Moncre,
                orden AS Orden
            FROM dbo.View_Con_Diario
            WHERE fecreg BETWEEN @Desde AND @Hasta
            ORDER BY numreg, orden;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, new { Desde = desde, Hasta = hasta }, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<DiarioRow>(command);

        return rows
            .GroupBy(row => row.Numreg)
            .Select(group =>
            {
                var header = group.First();
                var estado = header.Nulo == 0 ? JournalEntryStatus.Registrado : JournalEntryStatus.Anulado;
                var entry = new JournalEntry(header.Numreg, header.Fecreg, header.Refreg, header.Conreg, header.Totdeb, header.Totcre, estado);
                var lines = group
                    .OrderBy(line => line.Orden)
                    .Select(line => new JournalEntryLine(line.Codcue, line.Mondeb, line.Moncre, line.Orden))
                    .ToList();

                return new JournalEntryWithLines(entry, lines);
            })
            .OrderBy(entryWithLines => entryWithLines.Entry.Numero)
            .ToList();
    }

    public async Task<PeriodLookupStatus> GetPeriodStatusAsync(DateTime fecha, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT dbo.fun_gen_obtener_estatus_periodo_contable(@Fecha);";

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, new { Fecha = fecha.Date }, cancellationToken: cancellationToken);
        var estatus = await connection.ExecuteScalarAsync<short>(command);
        return (PeriodLookupStatus)estatus;
    }

    public async Task<bool> PeriodExistsAsync(int anio, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(1) FROM dbo.condbfperiodos WHERE numper = @Anio;";

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, new { Anio = anio }, cancellationToken: cancellationToken);
        var total = await connection.ExecuteScalarAsync<int>(command);
        return total > 0;
    }

    public async Task<bool> HasFiscalCloseAsync(int anio, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(1) FROM dbo.condbfcierre_fiscal WHERE idperiodo = @Anio AND nulo = 0;";

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, new { Anio = anio }, cancellationToken: cancellationToken);
        var total = await connection.ExecuteScalarAsync<int>(command);
        return total > 0;
    }

    private sealed record DiarioRow(
        string Numreg,
        DateTime Fecreg,
        string Refreg,
        decimal Totdeb,
        decimal Totcre,
        string Conreg,
        int Nulo,
        string Codcue,
        decimal Mondeb,
        decimal Moncre,
        int Orden);
}
