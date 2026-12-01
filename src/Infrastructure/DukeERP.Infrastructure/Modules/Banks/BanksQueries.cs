using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Banks;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Entities;
using System.Globalization;

namespace DukeERP.Infrastructure.Modules.Banks;

public sealed class BanksQueries : IBanksQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public BanksQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<BanksDto>> GetBanksAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        return await QueryPageAsync<BanksDto>(
            "bandbfbancos", "codban", "codban, desban, CAST(rncban AS varchar(30)) AS rncban, nulo",
            "desban", search, page, pageSize, cancellationToken);
    }

    public async Task<BanksDto?> GetBankByIdAsync(int bankId, CancellationToken cancellationToken = default)
    {
        return await QueryByIdAsync<BanksDto>(
            "bandbfbancos", "codban", "codban, desban, CAST(rncban AS varchar(30)) AS rncban, nulo",
            bankId, cancellationToken);
    }

    public async Task<PagedResult<BankAccountsGroup>> GetAccountsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var normalizedSearch =
            string.IsNullOrWhiteSpace(search)
                ? null
                : search.Trim();

        var offset = (page - 1) * pageSize;

        const string sql = """
        SELECT
            b.codban AS Codban,
            b.desban AS Desban,
            CAST(b.rncban AS varchar(30)) AS Rncban,
            b.nulo AS Nulo,
            COUNT(*) OVER() AS TotalItems
        INTO #BankPage
        FROM dbo.bandbfbancos b
        WHERE b.nulo = 0
          AND
          (
              @Search IS NULL
              OR LTRIM(RTRIM(b.desban))
                    LIKE '%' + @Search + '%'
              OR CAST(b.codban AS varchar(20))
                    LIKE '%' + @Search + '%'
              OR EXISTS
              (
                  SELECT 1
                  FROM dbo.bandbfcuentas c
                  WHERE c.codban = b.codban
                    AND c.nulo = 0
                    AND
                    (
                        LTRIM(RTRIM(c.descue))
                            LIKE '%' + @Search + '%'
                        OR LTRIM(RTRIM(c.numcue))
                            LIKE '%' + @Search + '%'
                        OR CAST(c.codcue AS varchar(20))
                            LIKE '%' + @Search + '%'
                    )
              )
          )
        ORDER BY b.desban, b.codban
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;


        SELECT
            Codban,
            Desban,
            Rncban,
            Nulo,
            TotalItems
        FROM #BankPage
        ORDER BY Desban, Codban;


        SELECT
            c.codcue AS Codcue,
            c.numcue AS Numcue,
            c.codban AS Codban,
            c.descue AS Descue,
            c.dircue AS Dircue,
            c.telcue AS Telcue,
            c.gercue AS Gercue,
            c.ultche AS Ultche,
            c.balini AS Balini,
            c.fecini AS Fecini,
            c.forche AS Forche,
            c.tipcue AS Tipcue,
            c.nulo AS Nulo,
            c.cuecon AS Cuecon,
            c.codtar AS Codtar,
            c.Cuenta AS Cuenta,
            c.orden AS Orden,
            c.fornom AS Fornom,
            c.cuepri AS Cuepri
        FROM dbo.bandbfcuentas c
        INNER JOIN #BankPage bp
            ON bp.Codban = c.codban
        WHERE c.nulo = 0
        ORDER BY c.codban, c.descue, c.codcue;


        SELECT DISTINCT
            t.codtip AS Codtip,
            t.destip AS Destip,
            t.funtip AS Funtip,
            t.abrtip AS Abrtip,
            t.ncftip AS Ncftip,
            t.ultsec AS Ultsec,
            t.vertip AS Vertip,
            t.nulo AS Nulo,
            t.cuecon AS Cuecon,
            t.tipent AS Tipent,
            t.capint AS Capint,
            t.suplidor_tarjeta AS SuplidorTarjeta,
            c.codban AS Codban
        FROM dbo.bandbftipos t
        INNER JOIN dbo.bandbfcuentas c
            ON c.tipcue = t.codtip
        INNER JOIN #BankPage bp
            ON bp.Codban = c.codban
        WHERE t.nulo = 0
          AND c.nulo = 0;


        SELECT
            m.codmon AS codmon,
            m.desmon AS desmon,
            m.abrmon AS abrmon,
            m.tasmon AS tasmon,
            TRY_CAST(m.codigo_iso AS int) AS codigoIso,
            m.nulo AS nulo
        FROM dbo.invdbfmonedas m
        WHERE m.nulo = 0
        ORDER BY m.desmon;


        SELECT
            c.codban AS IdBanco,

            SUM(c.balini) AS SaldoAcumuladoCuenta,

            SUM(c.balini) AS SaldoAcumuladoBanco,

            SUM(
                CASE
                    WHEN c.balini > 0
                        THEN c.balini
                    ELSE 0
                END
            ) AS TotalCredito,

            SUM(
                CASE
                    WHEN c.balini < 0
                        THEN ABS(c.balini)
                    ELSE 0
                END
            ) AS TotalDebito

        FROM dbo.bandbfcuentas c
        INNER JOIN #BankPage bp
            ON bp.Codban = c.codban
        WHERE c.nulo <1
        GROUP BY c.codban;
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = normalizedSearch,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var banks =
            (await multi.ReadAsync<BanksPageRow>())
            .AsList();

        var accounts =
            (await multi.ReadAsync<BankAccount>())
            .AsList();

        var types =
            (await multi.ReadAsync<BankTypeRow>())
            .AsList();

        var currencies =
            (await multi.ReadAsync<TypeCurrency>())
            .AsList();

        var balances =
            (await multi.ReadAsync<BankBalance>())
            .AsList();

        var totalItems =
            banks.Count == 0
                ? 0
                : banks[0].TotalItems;

        var totalPages =
            totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems / (double)pageSize);

        var result = banks
            .Select(bank =>
            {
                var bankAccounts = accounts
                    .Where(account =>
                        account.Codban == bank.Codban)
                    .ToList();

                var bankTypes = types
                    .Where(type =>
                        type.Codban == bank.Codban)
                    .Select(type => new TypesBanks
                    {
                        Codtip = type.Codtip,
                        Destip = type.Destip,
                        Funtip = type.Funtip,
                        Abrtip = type.Abrtip,
                        Ncftip = type.Ncftip,
                        Ultsec = type.Ultsec,
                        Vertip = type.Vertip,
                        Nulo = type.Nulo,
                        Cuecon = type.Cuecon,
                        Tipent = type.Tipent,
                        Capint = type.Capint,
                        SuplidorTarjeta =
                            type.SuplidorTarjeta
                    })
                    .ToList();

                var saldoTotal =
                    bankAccounts.Sum(
                        account => account.Balini);

                var bankBalance = new BankBalance
                {
                    IdBanco = bank.Codban,

                    SaldoAcumuladoCuenta =
                        saldoTotal,

                    SaldoAcumuladoBanco =
                        saldoTotal,

                    TotalCredito =
                        bankAccounts
                            .Where(account =>
                                account.Balini > 0)
                            .Sum(account =>
                                account.Balini),

                    TotalDebito =
                        bankAccounts
                            .Where(account =>
                                account.Balini < 0)
                            .Sum(account =>
                                Math.Abs(account.Balini))
                };

                var banco = new BanksDto
                {
                    codban = bank.Codban,
                    desban = bank.Desban ?? string.Empty,
                    rncban = bank.Rncban ?? string.Empty,
                    nulo = bank.Nulo
                };

                var bankCurrencies =
                    currencies.ToList();

                return new BankAccountsGroup(
                    new List<BanksDto>
                    {
                    banco
                    },
                    bankAccounts,
                    bankTypes,
                    bankCurrencies,
                    bankBalance
                );
            })
            .ToList();

        return new PagedResult<BankAccountsGroup>(
            result,
            page,
            pageSize,
            totalItems,
            totalPages);
    }
    public async Task<BankAccount?> GetAccountByIdAsync(int accountId, CancellationToken cancellationToken = default)
    {
        return await QueryByIdAsync<BankAccount>(
            "bandbfcuentas", "codcue",
            "codcue, numcue, codban, descue, dircue, telcue, gercue, ultche, balini, fecini, forche, tipcue, nulo, cuecon, codtar, cuenta, orden, fornom, cuepri",
            accountId, cancellationToken);
    }

    public async Task<PagedResult<TypesBanks>> GetAccountTypesAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var offset = (page - 1) * pageSize;

        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.bandbftipos
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR LTRIM(RTRIM(destip)) LIKE '%' + @Search + '%'
                   OR CAST(codtip AS varchar(20)) LIKE '%' + @Search + '%');
            """;

        const string sql = """
            SELECT
                codtip AS Codtip,
                destip AS Destip,
                funtip AS Funtip,
                abrtip AS Abrtip,
                ncftip AS Ncftip,
                ultsec AS Ultsec,
                vertip AS Vertip,
                nulo AS Nulo,
                cuecon AS Cuecon,
                tipent AS Tipent,
                capint AS Capint,
                suplidor_tarjeta AS SuplidorTarjeta
            FROM dbo.bandbftipos
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR LTRIM(RTRIM(destip)) LIKE '%' + @Search + '%'
                   OR CAST(codtip AS varchar(20)) LIKE '%' + @Search + '%')
            ORDER BY codtip
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var parameters = new { Search = normalizedSearch, Offset = offset, PageSize = pageSize };
        var totalItems = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var items = (await connection.QueryAsync<TypesBanks>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<TypesBanks>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<TypesBanks?> GetAccountTypeByIdAsync(int typeId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codtip AS Codtip,
                destip AS Destip,
                funtip AS Funtip,
                abrtip AS Abrtip,
                ncftip AS Ncftip,
                ultsec AS Ultsec,
                vertip AS Vertip,
                nulo AS Nulo,
                cuecon AS Cuecon,
                tipent AS Tipent,
                capint AS Capint,
                suplidor_tarjeta AS SuplidorTarjeta
            FROM dbo.bandbftipos
            WHERE codtip = @TypeId AND nulo = 0;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<TypesBanks>(
            new CommandDefinition(sql, new { TypeId = typeId }, cancellationToken: cancellationToken));
    }

    public async Task<PagedResult<BankRegister>> GetRegistersAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        const string sql = """
            SELECT
                r.numreg AS Numreg, r.fecreg AS Fecreg, r.numche AS Numche,
                r.codcue AS Codcue, c.numcue AS Numcue, c.descue AS Descue,
                b.desban AS Banco, r.codtip AS Codtip, r.totdeb AS Totdeb,
                r.totcre AS Totcre, r.impche AS Impche, r.notre1 AS Notre1,
                r.notre2 AS Notre2, r.notre3 AS Notre3, r.nulo AS Nulo,
                r.codtra AS Codtra, r.ncfreg AS Ncfreg, r.feccan AS Feccan,
                r.notcan AS Notcan, r.usucan AS Usucan, r.estreg AS Estreg,
                r.marcar AS Marcar, r.regini AS Regini, r.proceso AS Proceso,
                r.codusu AS Codusu, r.ncfmod AS Ncfmod, r.totcap AS Totcap,
                r.totint AS Totint, r.cheend AS Cheend, r.totretisr AS Totretisr,
                r.totretitb AS Totretitb, r.sucursal AS Sucursal,
                r.tipent AS Tipent, r.desreg AS Desreg, r.tasa AS Tasa,
                r.totcom AS Totcom, r.codsup AS Codsup,
                r.fecha_registro AS FechaRegistro, COUNT(*) OVER() AS TotalItems
            FROM dbo.bandbfregistros r
            LEFT JOIN dbo.bandbfcuentas c ON c.codcue = r.codcue
            LEFT JOIN dbo.bandbfbancos b ON b.codban = c.codban
            WHERE r.nulo = 0
              AND (@Search IS NULL OR r.desreg LIKE '%' + @Search + '%'
                   OR r.codtra LIKE '%' + @Search + '%'
                   OR r.ncfreg LIKE '%' + @Search + '%'
                   OR c.numcue LIKE '%' + @Search + '%'
                   OR CAST(r.numreg AS varchar(20)) LIKE '%' + @Search + '%')
            ORDER BY r.numreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<BankRegister>(new CommandDefinition(sql, new { Search = normalizedSearch, Offset = offset, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        var totalItems = rows.Count == 0 ? 0 : await connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM dbo.bandbfregistros r LEFT JOIN dbo.bandbfcuentas c ON c.codcue = r.codcue WHERE r.nulo = 0 AND (@Search IS NULL OR r.desreg LIKE '%' + @Search + '%' OR r.codtra LIKE '%' + @Search + '%' OR r.ncfreg LIKE '%' + @Search + '%' OR c.numcue LIKE '%' + @Search + '%' OR CAST(r.numreg AS varchar(20)) LIKE '%' + @Search + '%');", new { Search = normalizedSearch }, cancellationToken: cancellationToken));
        return new PagedResult<BankRegister>(rows, page, pageSize, totalItems, totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize));
    }

    public async Task<BankRegister?> GetRegisterByIdAsync(int registerId, CancellationToken cancellationToken = default)
    {
        return await QueryByIdAsync<BankRegister>(
            "bandbfregistros", "numreg",
            "numreg, fecreg, numche, codcue, codtip, totdeb, totcre, impche, notre1, notre2, notre3, nulo, codtra, ncfreg, feccan, notcan, usucan, estreg, marcar, regini, proceso, codusu, ncfmod, totcap, totint, cheend, totretisr, totretitb, sucursal, tipent, desreg, tasa, totcom, codsup, fecha_registro AS FechaRegistro",
            registerId, cancellationToken);
    }

    public async Task<PagedResult<TypeCurrency>> GetCurrenciesAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        return await QueryPageAsync<TypeCurrency>(
            "invdbfmonedas", "codmon", "codmon, desmon, abrmon AS Abrmon, tasmon, TRY_CAST(codigo_iso AS int) AS CodigoIso, nulo",
            "desmon", search, page, pageSize, cancellationToken);
    }

    public async Task<TypeCurrency?> GetCurrencyByIdAsync(int currencyId, CancellationToken cancellationToken = default)
    {
        return await QueryByIdAsync<TypeCurrency>(
            "invdbfmonedas", "codmon", "codmon, desmon, abrmon AS Abrmon, tasmon, TRY_CAST(codigo_iso AS int) AS CodigoIso, nulo",
            currencyId, cancellationToken);
    }

    public async Task<PagedResult<TypeCards>> GetCardsAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        return await QueryPageAsync<TypeCards>(
            "bandbftarjetas", "codtar", "codtar, destar, nulo", "destar", search, page, pageSize, cancellationToken);
    }

    public async Task<TypeCards?> GetCardByIdAsync(int cardId, CancellationToken cancellationToken = default)
    {
        return await QueryByIdAsync<TypeCards>(
            "bandbftarjetas", "codtar", "codtar, destar, nulo", cardId, cancellationToken);
    }

    private async Task<PagedResult<T>> QueryPageAsync<T>(
        string table, string idColumn, string columns, string searchColumn,
        string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var sql = $"SELECT {columns} FROM dbo.{table} WHERE nulo = 0 AND (@Search IS NULL OR {searchColumn} LIKE '%' + @Search + '%' OR CAST({idColumn} AS varchar(20)) LIKE '%' + @Search + '%') ORDER BY {idColumn} OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY; SELECT COUNT(*) FROM dbo.{table} WHERE nulo = 0 AND (@Search IS NULL OR {searchColumn} LIKE '%' + @Search + '%' OR CAST({idColumn} AS varchar(20)) LIKE '%' + @Search + '%');";

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Search = normalizedSearch, Offset = offset, PageSize = pageSize }, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<T>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        return new PagedResult<T>(items, page, pageSize, totalItems, totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize));
    }

    private async Task<T?> QueryByIdAsync<T>(string table, string idColumn, string columns, int id, CancellationToken cancellationToken)
    {
        var sql = $"SELECT {columns} FROM dbo.{table} WHERE {idColumn} = @Id AND nulo = 0;";
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }


    #region Pagination of the Banks Module
    public async Task<PagedResult<BankResult>> GetAllBanksAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var searchValue = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        var offset = (page - 1) * pageSize;

        const string sql = """
            -- ==========================================
            -- RS 1: BANCOS
            -- ==========================================
            SELECT
                codban AS Codban,
                desban AS Desban,
                CAST(rncban AS varchar(30)) AS Rncbban,
                nulo AS Nulo
            FROM dbo.bandbfbancos
            WHERE nulo = 0
              AND (@Search IS NULL OR @Search = '' OR desban LIKE '%' + @Search + '%')
            ORDER BY codban
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;


            -- ==========================================
            -- RS 2: TOTAL
            -- ==========================================
            SELECT COUNT(*)
            FROM dbo.bandbfbancos
            WHERE nulo = 0
              AND (@Search IS NULL OR @Search = '' OR desban LIKE '%' + @Search + '%');


            -- ==========================================
            -- RS 3: CUENTAS
            -- ==========================================
            SELECT
                codcue AS Codcue,
                numcue AS Numcue,
                codban AS Codban,
                descue AS Descue,
                dircue AS Dircue,
                telcue AS Telcue,
                gercue AS Gercue,
                ultche AS Ultche,
                balini AS Balini,
                fecini AS Fecini,
                forche AS Forche,
                tipcue AS Tipcue,
                nulo AS Nulo,
                cuecon AS Cuecon,
                codtar AS Codtar,
                Cuenta AS Cuenta,
                orden AS Orden,
                fornom AS Fornom,
                cuepri AS Cuepri
            FROM dbo.bandbfcuentas
            WHERE nulo = 0
            ORDER BY codcue;


            -- ==========================================
            -- RS 4: TIPOS
            -- ==========================================
            SELECT
                codtip AS Codtip,
                destip AS Destip,
                funtip AS Funtip,
                abrtip AS Abrtip,
                ncftip AS Ncftip,
                ultsec AS Ultsec,
                vertip AS Vertip,
                nulo AS Nulo,
                cuecon AS Cuecon,
                tipent AS Tipent,
                capint AS Capint,
                suplidor_tarjeta AS SuplidorTarjeta
            FROM dbo.bandbftipos
            WHERE nulo = 0
            ORDER BY codtip;


            -- ==========================================
            -- RS 5: REGISTROS
            -- ==========================================
            SELECT
                numreg AS Numreg,
                fecreg AS Fecreg,
                numche AS Numche,
                codcue AS Codcue,
                codtip AS Codtip,
                totdeb AS Totdeb,
                totcre AS Totcre,
                impche AS Impche,
                notre1 AS Notre1,
                notre2 AS Notre2,
                notre3 AS Notre3,
                nulo AS Nulo,
                codtra AS Codtra,
                ncfreg AS Ncfreg,
                feccan AS Feccan,
                notcan AS Notcan,
                usucan AS Usucan,
                estreg AS Estreg,
                marcar AS Marcar,
                regini AS Regini,
                proceso AS Proceso,
                codusu AS Codusu,
                ncfmod AS Ncfmod,
                totcap AS Totcap,
                totint AS Totint,
                cheend AS Cheend,
                totretisr AS Totretisr,
                totretitb AS Totretitb,
                sucursal AS Sucursal,
                tipent AS Tipent,
                desreg AS Desreg,
                tasa AS Tasa,
                totcom AS Totcom,
                codsup AS Codsup,
                fecha_registro AS FechaRegistro
            FROM dbo.bandbfregistros
            WHERE nulo = 0
            ORDER BY numreg;


            -- ==========================================
            -- RS 6: BALANCES (Saldo total por cuenta)
            -- ==========================================
            SELECT
                ba.codban AS Codban,
                ba.desban AS Banco,
                cu.codcue AS Codcue,
                cu.numcue AS Numcue,
                cu.descue AS DescripcionCuenta,
                ti.codtip AS Codtip,
                ti.destip AS DescripcionTipo,
                ISNULL(SUM(r.totdeb - r.totcre), 0) AS BalanceTotal
            FROM dbo.bandbfbancos ba
            INNER JOIN dbo.bandbfcuentas cu
                ON cu.codban = ba.codban
            INNER JOIN dbo.bandbftipos ti
                ON cu.tipcue = ti.codtip
            LEFT JOIN dbo.bandbfregistros r
                ON r.codcue = cu.codcue
                AND r.codtip = ti.codtip
                AND r.nulo = 0
            WHERE ba.nulo = 0
              AND cu.nulo = 0
              AND ti.nulo = 0
            GROUP BY
                ba.codban,
                ba.desban,
                cu.codcue,
                cu.numcue,
                cu.descue,
                ti.codtip,
                ti.destip
            ORDER BY
                ba.codban,
                cu.codcue,
                ti.codtip;


            -- ==========================================
            -- RS 7: SALDOS ACUMULADOS (IdBanco, TotalDebito, TotalCredito, SaldoAcumuladoCuenta, SaldoAcumuladoBanco)
            -- ==========================================
            SELECT
                b.codban                                    AS IdBanco,
                c.codcue                                    AS IdCuenta,
                r.numreg                                    AS NumeroRegistro,
                r.fecreg                                    AS FechaRegistro,

                -- Totales acumulados por CUENTA
                SUM(ISNULL(r.totdeb, 0))
                    OVER (PARTITION BY c.codcue
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)  AS TotalDebitoCuenta,

                SUM(ISNULL(r.totcre, 0))
                    OVER (PARTITION BY c.codcue
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)  AS TotalCreditoCuenta,

                (c.balini + SUM(ISNULL(r.totdeb, 0) - ISNULL(r.totcre, 0))
                    OVER (PARTITION BY c.codcue
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)
                )                                                            AS SaldoAcumuladoCuenta,

                -- Totales acumulados por BANCO
                SUM(ISNULL(r.totdeb, 0))
                    OVER (PARTITION BY b.codban
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)  AS TotalDebitoBanco,

                SUM(ISNULL(r.totcre, 0))
                    OVER (PARTITION BY b.codban
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)  AS TotalCreditoBanco,

                SUM(ISNULL(r.totdeb, 0) - ISNULL(r.totcre, 0))
                    OVER (PARTITION BY b.codban
                          ORDER BY r.fecreg, r.numreg
                          ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW)  AS SaldoAcumuladoBanco

            FROM dbo.bandbfregistros r
            INNER JOIN dbo.bandbfcuentas c ON r.codcue = c.codcue
            INNER JOIN dbo.bandbfbancos  b ON c.codban = b.codban
            WHERE r.nulo = 0
              AND c.nulo = 0
              AND b.nulo = 0
            ORDER BY b.codban, c.codcue, r.fecreg, r.numreg;
            """;

        try
        {
            await using var connection =
                await _sqlConnectionFactory.OpenConnectionAsync(
                    cancellationToken);

            using var multi =
                await connection.QueryMultipleAsync(
                    new CommandDefinition(
                        sql,
                        new
                        {
                            Search = searchValue,
                            Offset = offset,
                            PageSize = pageSize
                        },
                        cancellationToken: cancellationToken));

            var banks =
                (await multi.ReadAsync<BanksDto>())
                .AsList();

            var totalItems =
                await multi.ReadSingleAsync<int>();

            var accounts =
                (await multi.ReadAsync<BankAccount>())
                .AsList();

            var types =
                (await multi.ReadAsync<TypesBanks>())
                .AsList();

            var registers =
                (await multi.ReadAsync<BankRegister>())
                .AsList();

            var balances =
                (await multi.ReadAsync<BankBalance>())
                .AsList();

            var totalPages =
                totalItems == 0
                    ? 0
                    : (int)Math.Ceiling(
                        totalItems / (double)pageSize);


            var items = banks
                .Select(bank =>
                    new BankResult(
                        balances,
                        banks,
                        registers,
                        types,
                        accounts,
                        new List<TypeCurrency>()))
                .ToList();

            return new PagedResult<BankResult>(
                items,
                page,
                pageSize,
                totalItems,
                totalPages);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine("========== ERROR BANKS ==========");
            Console.WriteLine($"Tipo: {ex.GetType().FullName}");
            Console.WriteLine($"Mensaje: {ex.Message}");
            Console.WriteLine($"StackTrace: {ex.StackTrace}");

            if (ex.InnerException is not null)
            {
                Console.WriteLine(
                    $"InnerException: {ex.InnerException.Message}");
            }

            Console.WriteLine("=================================");

            throw;
        }
    }
    #endregion


    #region  Modulo Banks


    #region Update Bank

    public async Task<(string Message, bool Success)> UpdateBank(int bankId, BanksDto banks, CancellationToken cancellationToken = default)
    {


        const string sql = "update bandbfbancos set desban=@desban,rncban=@rncban,nulo=@nulo where codban=@BankId";



        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql, new
            {
                BankId = bankId,
                banks.desban,
                banks.rncban,
                banks.nulo
            }, cancellationToken: cancellationToken));





        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }

        return ("Actualizado correctamente", true);

    }
    #endregion

    #region Eliminar Bank
    public async Task<(string Message, bool Success)> DeleteBank(int bankId, CancellationToken cancellationToken = default)
    {
        const string sql = "update bandbfbancos set nulo=3 where codban=@codban";
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new { Codban = bankId }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }

        return ("Eliminado correctamente", true);

    }
    #endregion


    #region Insert Bank

    public async Task<(string Message, bool Success)> InsertBank(BanksDto banks, CancellationToken cancellationToken = default)
    {

        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRANSACTION;

                DECLARE @codban int;
             
                IF EXISTS (
                    SELECT 1
                    FROM dbo.bandbfbancos
                    WHERE LTRIM(RTRIM(desban)) = LTRIM(RTRIM(@desban))
                      AND LTRIM(RTRIM(rncban)) = LTRIM(RTRIM(@rncban))
                )
                BEGIN
                    SELECT
                        CAST(0 AS bit) AS Success,
                        'El banco ya existe.' AS Message;

                    RETURN;
                END;

                -- Obtener próximo código
                SELECT @codban = ISNULL(MAX(codban), 0) + 1
                FROM dbo.bandbfbancos WITH (UPDLOCK, HOLDLOCK);

                -- Insertar banco
                INSERT INTO dbo.bandbfbancos
                (
                    desban,
                    rncban,
                    nulo,
                    codban
                )
                VALUES
                (
                    @desban,
                    @rncban,
                    @nulo,
                    @codban
                );

                COMMIT TRANSACTION;

                -- Respuesta exitosa
                SELECT
                    CAST(1 AS bit) AS Success,
                    'Banco creado correctamente.' AS Message;

            END TRY
            BEGIN CATCH
                IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;

                SELECT
                    CAST(0 AS bit) AS Success,
                    'Error al crear el banco: ' + ERROR_MESSAGE() AS Message;

            END CATCH;

            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.QuerySingleAsync<OperationResult>(
            new CommandDefinition(sql, banks, cancellationToken: cancellationToken));

        return (consulta.Message, consulta.Success);

    }

    #endregion

    #endregion



    #region Modulo Accounts

    #region Update Account
    public async Task<(string Message, bool Success)> UpdateAccount(int accountId, BankAccount account, CancellationToken cancellationToken = default)
    {


        const string sql = """
            UPDATE dbo.bandbfcuentas
               SET 
                   numcue = @Numcue,
                   codban = @Codban,
                   descue = @Descue,
                   dircue = @Dircue,
                   telcue = @Telcue,
                   gercue = @Gercue,
                   balini = @Balini,
                   fecini = @Fecini,
                   tipcue = @Tipcue,
                   nulo = @Nulo,
                   cuecon = @Cuecon,
                   codtar = @Codtar,
                   Cuenta = @Cuenta,
                   orden  = @Orden,
                   fornom = @Fornom,
                   cuepri = @Cuepri
               WHERE codcue = @AccountId
                 AND nulo = 0; 
            """;



        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var parameters = new DynamicParameters(account);
        parameters.Add("AccountId", accountId);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));





        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }

        return ("Actualizado correctamente", true);

    }
    #endregion

    #region Eliminar Account

    public async Task<(string Message, bool Success)> DeleteAccount(int accountId, CancellationToken cancellationToken = default)
    {

        const string sql = "update dbo.bandbfcuentas set nulo=3 where codcue=@codcue";


        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new { Codcue = accountId }
            , cancellationToken: cancellationToken));

        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }

        return ("Eliminado correctamente", true);

    }
    #endregion

    #region Insert Account
    public async Task<(string Message, bool Success)> InsertAccount(BankAccount account, CancellationToken cancellationToken = default)
    {

        const string sql = """
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    -- Validar duplicado por número de cuenta (solo activos)
    IF EXISTS (
        SELECT 1
        FROM dbo.bandbfcuentas
        WHERE LTRIM(RTRIM(numcue)) = LTRIM(RTRIM(@Numcue))
          AND nulo = 0
    )
        BEGIN
            ROLLBACK TRANSACTION;
            RETURN;
        END;

    -- Siguiente código
    DECLARE @NewCodcue int;
    SELECT @NewCodcue = ISNULL(MAX(codcue), 0) + 1
    FROM dbo.bandbfcuentas WITH (UPDLOCK, HOLDLOCK);

    INSERT INTO dbo.bandbfcuentas
    (
        codcue,
        numcue,
        codban,
        descue,
        dircue,
        telcue,
        gercue,
        ultche,
        balini,
        fecini,
        forche,
        tipcue,
        nulo,
        cuecon,
        codtar,
        Cuenta,
        orden,
        fornom,
        cuepri
    )
    VALUES
    (
        @NewCodcue,
        @Numcue,
        @Codban,
        @Descue,
        @Dircue,
        @Telcue,
        @Gercue,
        @Ultche,
        @Balini,
        @Fecini,
        @Forche,
        @Tipcue,
        @Nulo,
        @Cuecon,
        @Codtar,
        @Cuenta,
        @Orden,
        @Fornom,
        @Cuepri
    );

    COMMIT TRANSACTION;
    """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql, account, cancellationToken: cancellationToken));


        if (consulta == 0)
        {
            return ("La cuenta ya existe. ", false);
        }

        return ("Insertado correctamente", true);

    }
    #endregion

    #region Modulo Tipos de Cuentas

    #region Actualizar Tipos de Cuentas

    public async Task<(string Message, bool Success)> UpdateTypesAccount(int typesId, TypesBanks types, CancellationToken cancellationToken = default)
    {
        const string sql = "UPDATE dbo.bandbftipos SET destip=@Destip, funtip=@Funtip, abrtip=@Abrtip, ncftip=@Ncftip, ultsec=@Ultsec, vertip=@Vertip, nulo=@Nulo, cuecon=@Cuecon, tipent=@Tipent, capint=@Capint, suplidor_tarjeta=@SuplidorTarjeta WHERE codtip=@TypeId AND nulo <> 3";


        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new
            {
                TypeId = typesId,
                types.Destip,
                types.Funtip,
                types.Abrtip,
                types.Ncftip,
                types.Ultsec,
                types.Vertip,
                types.Nulo,
                types.Cuecon,
                types.Tipent,
                types.Capint,
                types.SuplidorTarjeta
            }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Tipos de cuenta actualizados correctamente", true);
    }
    #endregion

    #region Eliminar Tipos de Cuentas

    public async Task<(string Message, bool Success)> DeleteTypesAccount(int typesId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.bandbftipos SET nulo=3 WHERE codtip=@TypeId AND nulo <> 3
            """;


        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new { TypeId = typesId }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Tipos de cuenta eliminados correctamente", true);
    }
    #endregion

    #region Insertar Tipos de Cuentas

    public async Task<(string Message, bool Success, int? TypeId)> InsertarTypesAccount(TypesBanks types, CancellationToken cancellationToken = default)
    {
           const string sql = """
               SET XACT_ABORT ON;
               BEGIN TRANSACTION;

               DECLARE @NewCodtip int;
               SELECT @NewCodtip = ISNULL(MAX(codtip), 0) + 1
               FROM dbo.bandbftipos WITH (UPDLOCK, HOLDLOCK);

               INSERT INTO dbo.bandbftipos
               (codtip, destip, funtip, abrtip, ncftip, ultsec, vertip, nulo, cuecon, tipent, capint, suplidor_tarjeta)
               VALUES (@NewCodtip, @Destip, @Funtip, @Abrtip, @Ncftip, @Ultsec, @Vertip, @Nulo, @Cuecon, @Tipent, @Capint, @SuplidorTarjeta);

               COMMIT TRANSACTION;
                    SELECT @NewCodtip;
            """;


        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var typeId = await connection.QuerySingleAsync<int>(
            new CommandDefinition(sql,
            types
            , cancellationToken: cancellationToken));
        if (typeId <= 0)
        {
            return ("No se pudo crear el tipo de cuenta.", false, null);
        }
        return ("Tipos de cuenta insertados correctamente", true, typeId);
    }
    #endregion

    #endregion



    #region Modulo Registro

    #region Insertar Registro
    #endregion

    #region Eliminar Registro

    #endregion

    #region Actualizar Registro

    #endregion

    #endregion


    #region Modulo Targeta

    #region Insertar Targeta
    public async Task<(string Message, bool Success)> InsertarTargeta(TypeCards cards, CancellationToken cancellationToken = default)
    {
        const string sql = """
             SET XACT_ABORT ON;
             BEGIN TRANSACTION;

             DECLARE @NewCodtar int;
             SELECT @NewCodtar = ISNULL(MAX(codtar), 0) + 1
             FROM dbo.bandbftarjetas WITH (UPDLOCK, HOLDLOCK);

             insert into dbo.bandbftarjetas (codtar,destar,nulo) values (@NewCodtar,@destar,@nulo);

             COMMIT TRANSACTION;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            cards
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Targeta insertada correctamente", true);

    }
    #endregion

    #region Eliminar Targeta
    public async Task<(string Message, bool Success)> DeleteTargeta(int cardsId, CancellationToken cancellationToken = default)
    {
        const string sql = "UPDATE dbo.bandbftarjetas SET nulo = 3 WHERE codtar = @CardsId";


        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new { Codtar = cardsId }
            , cancellationToken: cancellationToken));

        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Targeta eliminada correctamente", true);
    }

    #endregion


    #region Actualizar Targeta
    public async Task<(string Message, bool Success)> UpdateTargeta(int cardsId, TypeCards cards, CancellationToken cancellationToken = default)
    {
        const string sql = "update bandbftarjetas set destar=@Destar, nulo=@Nulo where codtar=@CardsId";
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new
            {
                CardsId = cardsId,
                cards.destar,
                cards.nulo
            }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Targeta actualizada correctamente", true);
    }
    #endregion

    #endregion



    #region Modulo Monedas

    #region Actualizar Monedas
    public async Task<(string Message, bool Success)> UpdateTypeCurrency(int currencyId, TypeCurrency currency, CancellationToken cancellationToken = default)
    {
        const string sql = "update invdbfmonedas set desmon=@Desmon, abrmon=@Abrmon, tasmon=@Tasmon, codigo_iso=@CodigoIso, nulo=@Nulo where codmon=@CurrencyId";
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            new
            {
                CurrencyId = currencyId,
                currency.desmon,
                currency.abrmon,
                currency.tasmon,
                currency.codigoIso,
                currency.nulo
            }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("Hubo un errror ", false);
        }
        return ("Moneda actualizada correctamente", true);
    }
    #endregion

    #region Eliminar Monedas
    /// <summary>
    /// Anulación lógica (nulo = 3). Nunca la moneda local (1) ni una moneda usada por documentos de CxP, CxC,
    /// ventas o compras: esos documentos guardan el código en su columna moneda.
    /// </summary>
    public async Task<(string Message, bool Success)> DeleteTypeCurrency(int currencyId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE
                WHEN @Codmon = 1 THEN 1
                WHEN EXISTS (SELECT 1 FROM dbo.cxpdbfregistros WHERE moneda = @Codmon)
                  OR EXISTS (SELECT 1 FROM dbo.cxcdbfregistros WHERE moneda = @Codmon)
                  OR EXISTS (SELECT 1 FROM dbo.invdbfventas WHERE moneda = @Codmon)
                  OR EXISTS (SELECT 1 FROM dbo.invdbfcompras WHERE moneda = @Codmon) THEN 2
                ELSE 0 END;
            """;
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var uso = await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Codmon = currencyId },
            cancellationToken: cancellationToken));
        if (uso == 1) return ("La moneda local no se puede eliminar.", false);
        if (uso == 2) return ("La moneda está usada en documentos; márcala como inactiva en lugar de eliminarla.", false);
        var consulta = await connection.ExecuteAsync(
            new CommandDefinition("update dbo.invdbfmonedas set nulo=3 where codmon=@Codmon and nulo<>3",
            new { Codmon = currencyId }
            , cancellationToken: cancellationToken));
        if (consulta == 0)
        {
            return ("No se encontró la moneda.", false);
        }
        return ("Moneda eliminada correctamente", true);
    }
    #endregion

    #region Insertar Monedas
    public async Task<(string Message, bool Success)> InsertTypeCurrency(TypeCurrency currency, CancellationToken cancellationToken = default)
    {

        const string sql = """
             SET XACT_ABORT ON;
             BEGIN TRANSACTION;

             DECLARE @NewCodmon int;
             SELECT @NewCodmon = ISNULL(MAX(codmon), 0) + 1
             FROM dbo.invdbfmonedas WITH (UPDLOCK, HOLDLOCK);

             insert into dbo.invdbfmonedas (codmon,desmon,abrmon,tasmon,codigo_iso,nulo)
             values (@NewCodmon,@desmon,@abrmon,@tasmon,@codigoIso,@nulo);

             COMMIT TRANSACTION;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var consulta = await connection.ExecuteAsync(
            new CommandDefinition(sql,
            currency
            , cancellationToken: cancellationToken));

        if(consulta==0)
        {
            return ("Hubo un errror ", false);
        }

        return ("Moneda insertada correctamente", true);

    } 

    #endregion

    #endregion

    #endregion

    public async Task<BankReconciliationPage> GetReconciliationAsync(
        BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize, offset) = GetPage(filter);
        var sortColumn = GetSortColumn(
            filter,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["date"] = "r.fecreg",
                ["number"] = "r.numreg",
                ["amount"] = "CASE WHEN ABS(r.totdeb) >= ABS(r.totcre) THEN ABS(r.totdeb) ELSE ABS(r.totcre) END"
            },
            "r.fecreg");
        var sortDirection = GetSortDirection(filter.SortDirection);
        var sql = $"""
            SELECT
                COUNT(*) AS TotalItems,
                COALESCE(SUM(r.totdeb), 0) AS TotalDebit,
                COALESCE(SUM(r.totcre), 0) AS TotalCredit,
                COALESCE(SUM(CASE WHEN reconciliacion.Numcon IS NULL THEN 0 ELSE 1 END), 0) AS ReconciledItems
            FROM dbo.bandbfregistros r
            OUTER APPLY (
                SELECT TOP (1) d.numcon AS Numcon
                FROM dbo.bandbfdetconciliacion d
                INNER JOIN dbo.bandbfconciliacion h ON h.numcon = d.numcon
                WHERE d.numreg = r.numreg AND d.nulo = 0 AND h.nulo = 0
            ) reconciliacion
            WHERE r.nulo = 0
              AND (@DateFrom IS NULL OR r.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR r.fecreg < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR r.codcue = @AccountId)
              AND (@Search IS NULL
                   OR CONVERT(varchar(30), r.numreg) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(30), r.numche) LIKE '%' + @Search + '%'
                   OR COALESCE(r.desreg, '') LIKE '%' + @Search + '%'
                   OR r.codtra LIKE '%' + @Search + '%'
                   OR r.notre1 LIKE '%' + @Search + '%'
                   OR r.notre2 LIKE '%' + @Search + '%'
                   OR r.notre3 LIKE '%' + @Search + '%')
              AND (@Status IS NULL
                   OR (@Status = 1 AND reconciliacion.Numcon IS NOT NULL)
                   OR (@Status = 0 AND reconciliacion.Numcon IS NULL))
              AND (
                   (@MinAmount IS NULL OR ABS(r.totdeb) >= @MinAmount)
                   AND (@MaxAmount IS NULL OR ABS(r.totdeb) <= @MaxAmount)
                   OR (@MinAmount IS NULL OR ABS(r.totcre) >= @MinAmount)
                   AND (@MaxAmount IS NULL OR ABS(r.totcre) <= @MaxAmount)
              );

            SELECT
                r.numreg AS Numreg,
                r.fecreg AS Fecreg,
                r.codcue AS Codcue,
                c.numcue AS Numcue,
                c.descue AS Descue,
                r.numche AS Numche,
                r.totdeb AS Totdeb,
                r.totcre AS Totcre,
                reconciliacion.Numcon AS Numcon,
                reconciliacion.Feccon AS Feccon,
                reconciliacion.Estreg AS Estreg,
                COALESCE(r.desreg, r.notre1) AS Desreg,
                r.codtra AS Codtra,
                CAST(CASE WHEN reconciliacion.Numcon IS NULL THEN 0 ELSE 1 END AS bit) AS IsReconciled
            FROM dbo.bandbfregistros r
            LEFT JOIN dbo.bandbfcuentas c ON c.codcue = r.codcue
            OUTER APPLY (
                SELECT TOP (1) d.numcon AS Numcon, h.feccon AS Feccon, d.estreg AS Estreg
                FROM dbo.bandbfdetconciliacion d
                INNER JOIN dbo.bandbfconciliacion h ON h.numcon = d.numcon
                WHERE d.numreg = r.numreg AND d.nulo = 0 AND h.nulo = 0
                ORDER BY h.feccon DESC, d.numcon DESC
            ) reconciliacion
            WHERE r.nulo = 0
              AND (@DateFrom IS NULL OR r.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR r.fecreg < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR r.codcue = @AccountId)
              AND (@Search IS NULL
                   OR CONVERT(varchar(30), r.numreg) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(30), r.numche) LIKE '%' + @Search + '%'
                   OR COALESCE(r.desreg, '') LIKE '%' + @Search + '%'
                   OR r.codtra LIKE '%' + @Search + '%'
                   OR r.notre1 LIKE '%' + @Search + '%'
                   OR r.notre2 LIKE '%' + @Search + '%'
                   OR r.notre3 LIKE '%' + @Search + '%')
              AND (@Status IS NULL
                   OR (@Status = 1 AND reconciliacion.Numcon IS NOT NULL)
                   OR (@Status = 0 AND reconciliacion.Numcon IS NULL))
              AND (
                   (@MinAmount IS NULL OR ABS(r.totdeb) >= @MinAmount)
                   AND (@MaxAmount IS NULL OR ABS(r.totdeb) <= @MaxAmount)
                   OR (@MinAmount IS NULL OR ABS(r.totcre) >= @MinAmount)
                   AND (@MaxAmount IS NULL OR ABS(r.totcre) <= @MaxAmount)
              )
            ORDER BY {sortColumn} {sortDirection}, r.numreg DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            CreateFilterParameters(filter, offset, pageSize),
            cancellationToken: cancellationToken));
        var summary = await multi.ReadSingleAsync<ReconciliationSummaryRow>();
        var items = (await multi.ReadAsync<BankReconciliationMovement>()).AsList();
        var totalPages = summary.TotalItems == 0
            ? 0
            : (int)Math.Ceiling(summary.TotalItems / (double)pageSize);

        return new BankReconciliationPage(
            new PagedResult<BankReconciliationMovement>(items, page, pageSize, summary.TotalItems, totalPages),
            new BankReconciliationTotals(
                summary.TotalItems,
                summary.TotalDebit,
                summary.TotalCredit,
                summary.ReconciledItems,
                summary.TotalItems - summary.ReconciledItems));
    }

    public async Task<BankReconciliationDetails?> GetReconciliationByIdAsync(
        int reconciliationId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                numcon AS Numcon,
                feccon AS Feccon,
                codcue AS Codcue,
                totcon AS Totcon,
                codusu AS Codusu,
                feccan AS Feccan,
                notcan AS Notcan,
                usucan AS Usucan,
                nulo AS Nulo,
                BalAnt AS BalAnt,
                FecAnt AS FecAnt,
                fecha_registro AS FechaRegistro,
                balance_transito AS BalanceTransito,
                balance_libro AS BalanceLibro,
                Sucursal AS Sucursal
            FROM dbo.bandbfconciliacion
            WHERE numcon = @ReconciliationId AND nulo = 0;

            SELECT
                numcon AS Numcon,
                numreg AS Numreg,
                mondeb AS Mondeb,
                moncre AS Moncre,
                estreg AS Estreg,
                codtip AS Codtip,
                desreg AS Desreg,
                numche AS Numche,
                nulo AS Nulo
            FROM dbo.bandbfdetconciliacion
            WHERE numcon = @ReconciliationId AND nulo = 0
            ORDER BY numreg;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { ReconciliationId = reconciliationId },
            cancellationToken: cancellationToken));
        var reconciliation = await multi.ReadSingleOrDefaultAsync<BandbfConciliacionDto>();
        if (reconciliation is null)
        {
            return null;
        }

        var details = (await multi.ReadAsync<BandbfDetConciliacionDto>()).AsList();
        return new BankReconciliationDetails(reconciliation, details);
    }

    public async Task<PagedResult<BandbfCuentasDto>> GetInitialBalancesAsync(
        BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize, offset) = GetPage(filter);
        var sortColumn = GetSortColumn(
            filter,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["account"] = "c.numcue",
                ["date"] = "c.fecini",
                ["amount"] = "c.balini"
            },
            "c.numcue");
        var sortDirection = GetSortDirection(filter.SortDirection);
        var sql = $"""
            SELECT COUNT(*)
            FROM dbo.bandbfcuentas c
            WHERE (@DateFrom IS NULL OR c.fecini >= @DateFrom)
              AND (@DateTo IS NULL OR c.fecini < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR c.codcue = @AccountId)
              AND (@BankId IS NULL OR c.codban = @BankId)
              AND (@Status IS NULL OR c.nulo = @Status)
              AND (@Search IS NULL
                   OR CONVERT(varchar(20), c.codcue) LIKE '%' + @Search + '%'
                   OR LTRIM(RTRIM(c.numcue)) LIKE '%' + @Search + '%'
                   OR LTRIM(RTRIM(c.descue)) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), c.codban) LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR c.balini >= @MinAmount)
              AND (@MaxAmount IS NULL OR c.balini <= @MaxAmount);

            SELECT
                c.codcue AS Codcue,
                c.numcue AS Numcue,
                c.codban AS Codban,
                c.descue AS Descue,
                c.dircue AS Dircue,
                c.telcue AS Telcue,
                c.gercue AS Gercue,
                c.ultche AS Ultche,
                c.balini AS Balini,
                c.fecini AS Fecini,
                c.forche AS Forche,
                c.tipcue AS Tipcue,
                c.nulo AS Nulo,
                c.cuecon AS Cuecon,
                c.codtar AS Codtar,
                c.Cuenta AS Cuenta,
                c.orden AS Orden,
                c.fornom AS Fornom,
                c.cuepri AS Cuepri
            FROM dbo.bandbfcuentas c
            WHERE (@DateFrom IS NULL OR c.fecini >= @DateFrom)
              AND (@DateTo IS NULL OR c.fecini < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR c.codcue = @AccountId)
              AND (@BankId IS NULL OR c.codban = @BankId)
              AND (@Status IS NULL OR c.nulo = @Status)
              AND (@Search IS NULL
                   OR CONVERT(varchar(20), c.codcue) LIKE '%' + @Search + '%'
                   OR LTRIM(RTRIM(c.numcue)) LIKE '%' + @Search + '%'
                   OR LTRIM(RTRIM(c.descue)) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), c.codban) LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR c.balini >= @MinAmount)
              AND (@MaxAmount IS NULL OR c.balini <= @MaxAmount)
            ORDER BY {sortColumn} {sortDirection}, c.codcue
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            CreateFilterParameters(filter, offset, pageSize),
            cancellationToken: cancellationToken));
        var totalItems = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<BandbfCuentasDto>()).AsList();
        return CreatePage(items, page, pageSize, totalItems);
    }

    public async Task<BandbfCuentasDto?> GetInitialBalanceByIdAsync(
        int accountId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codcue AS Codcue,
                numcue AS Numcue,
                codban AS Codban,
                descue AS Descue,
                dircue AS Dircue,
                telcue AS Telcue,
                gercue AS Gercue,
                ultche AS Ultche,
                balini AS Balini,
                fecini AS Fecini,
                forche AS Forche,
                tipcue AS Tipcue,
                nulo AS Nulo,
                cuecon AS Cuecon,
                codtar AS Codtar,
                Cuenta AS Cuenta,
                orden AS Orden,
                fornom AS Fornom,
                cuepri AS Cuepri
            FROM dbo.bandbfcuentas
            WHERE codcue = @AccountId;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<BandbfCuentasDto>(new CommandDefinition(
            sql,
            new { AccountId = accountId },
            cancellationToken: cancellationToken));
    }

    public async Task<PagedResult<CxcDebCreDto>> GetCreditNotesAsync(
        BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize, offset) = GetPage(filter);
        var sortColumn = GetSortColumn(
            filter,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["date"] = "n.fecreg",
                ["number"] = "n.numreg",
                ["amount"] = "n.totreg"
            },
            "n.fecreg");
        var sortDirection = GetSortDirection(filter.SortDirection);
        var sql = $"""
            SELECT COUNT(*)
            FROM dbo.cxcdbfdebcre n
            WHERE (LEFT(LTRIM(RTRIM(n.ncfreg)), 3) IN ('B04', 'E34'))
              AND (@DateFrom IS NULL OR n.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR n.fecreg < DATEADD(day, 1, @DateTo))
              AND (@CustomerId IS NULL OR n.codcli = @CustomerId)
              AND (@Status IS NULL OR n.nulo = @Status)
              AND (@Search IS NULL
                   OR n.numreg LIKE '%' + @Search + '%'
                   OR n.numfac LIKE '%' + @Search + '%'
                   OR n.ncfreg LIKE '%' + @Search + '%'
                   OR n.ncffac LIKE '%' + @Search + '%'
                   OR n.refreg LIKE '%' + @Search + '%'
                   OR n.conreg LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), n.codcli) LIKE '%' + @Search + '%'
                   OR COALESCE(n.Rnccli, '') LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR n.totreg >= @MinAmount)
              AND (@MaxAmount IS NULL OR n.totreg <= @MaxAmount);

            SELECT
                n.numreg AS Numreg,
                n.fecreg AS Fecreg,
                n.numfac AS Numfac,
                n.codcli AS Codcli,
                n.TipReg AS TipReg,
                n.horreg AS Horreg,
                n.refreg AS Refreg,
                n.conreg AS Conreg,
                n.totitb AS Totitb,
                n.totreg AS Totreg,
                n.ncfreg AS Ncfreg,
                n.ncffac AS Ncffac,
                n.codven AS Codven,
                n.codusu AS Codusu,
                n.codtra AS Codtra,
                n.balcli AS Balcli,
                n.nulo AS Nulo,
                n.feccan AS Feccan,
                n.notcan AS Notcan,
                n.usucan AS Usucan,
                n.tipcre AS Tipcre,
                n.totgra AS Totgra,
                n.totexe AS Totexe,
                n.Monimp AS Monimp,
                n.tipdoc AS Tipdoc,
                n.moneda AS Moneda,
                n.fecha_registro AS FechaRegistro,
                n.Tasa AS Tasa,
                n.Rnccli AS Rnccli,
                n.encf_trackid AS EncfTrackid,
                n.encf_estatus AS EncfEstatus,
                n.encf_codigo_seguridad AS EncfCodigoSeguridad,
                n.encf_fecha_firma AS EncfFechaFirma,
                n.Fec_Ven_Ncf AS FecVenNcf,
                n.sucursal AS Sucursal,
                n.totgraesp AS Totgraesp
            FROM dbo.cxcdbfdebcre n
            WHERE (LEFT(LTRIM(RTRIM(n.ncfreg)), 3) IN ('B04', 'E34'))
              AND (@DateFrom IS NULL OR n.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR n.fecreg < DATEADD(day, 1, @DateTo))
              AND (@CustomerId IS NULL OR n.codcli = @CustomerId)
              AND (@Status IS NULL OR n.nulo = @Status)
              AND (@Search IS NULL
                   OR n.numreg LIKE '%' + @Search + '%'
                   OR n.numfac LIKE '%' + @Search + '%'
                   OR n.ncfreg LIKE '%' + @Search + '%'
                   OR n.ncffac LIKE '%' + @Search + '%'
                   OR n.refreg LIKE '%' + @Search + '%'
                   OR n.conreg LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), n.codcli) LIKE '%' + @Search + '%'
                   OR COALESCE(n.Rnccli, '') LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR n.totreg >= @MinAmount)
              AND (@MaxAmount IS NULL OR n.totreg <= @MaxAmount)
            ORDER BY {sortColumn} {sortDirection}, n.numreg DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            CreateFilterParameters(filter, offset, pageSize),
            cancellationToken: cancellationToken));
        var totalItems = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<CxcDebCreDto>()).AsList();
        return CreatePage(items, page, pageSize, totalItems);
    }

    public async Task<CxcDebCreDto?> GetCreditNoteByIdAsync(
        string noteId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                n.numreg AS Numreg,
                n.fecreg AS Fecreg,
                n.numfac AS Numfac,
                n.codcli AS Codcli,
                n.TipReg AS TipReg,
                n.horreg AS Horreg,
                n.refreg AS Refreg,
                n.conreg AS Conreg,
                n.totitb AS Totitb,
                n.totreg AS Totreg,
                n.ncfreg AS Ncfreg,
                n.ncffac AS Ncffac,
                n.codven AS Codven,
                n.codusu AS Codusu,
                n.codtra AS Codtra,
                n.balcli AS Balcli,
                n.nulo AS Nulo,
                n.feccan AS Feccan,
                n.notcan AS Notcan,
                n.usucan AS Usucan,
                n.tipcre AS Tipcre,
                n.totgra AS Totgra,
                n.totexe AS Totexe,
                n.Monimp AS Monimp,
                n.tipdoc AS Tipdoc,
                n.moneda AS Moneda,
                n.fecha_registro AS FechaRegistro,
                n.Tasa AS Tasa,
                n.Rnccli AS Rnccli,
                n.encf_trackid AS EncfTrackid,
                n.encf_estatus AS EncfEstatus,
                n.encf_codigo_seguridad AS EncfCodigoSeguridad,
                n.encf_fecha_firma AS EncfFechaFirma,
                n.Fec_Ven_Ncf AS FecVenNcf,
                n.sucursal AS Sucursal,
                n.totgraesp AS Totgraesp
            FROM dbo.cxcdbfdebcre n
            WHERE n.numreg = @NoteId
              AND LEFT(LTRIM(RTRIM(n.ncfreg)), 3) IN ('B04', 'E34');
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<CxcDebCreDto>(new CommandDefinition(
            sql,
            new { NoteId = noteId },
            cancellationToken: cancellationToken));
    }

    public async Task<PagedResult<BandbfSolicitudDto>> GetCheckRequestsAsync(
        BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize, offset) = GetPage(filter);
        var sortColumn = GetSortColumn(
            filter,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["date"] = "s.fecsol",
                ["number"] = "s.numsol",
                ["amount"] = "s.totsol"
            },
            "s.fecsol");
        var sortDirection = GetSortDirection(filter.SortDirection);
        var sql = $"""
            SELECT COUNT(*)
            FROM dbo.bandbfsolicitud s
            WHERE (@DateFrom IS NULL OR s.fecsol >= @DateFrom)
              AND (@DateTo IS NULL OR s.fecsol < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR s.codcue = @AccountId)
              AND (@RequesterId IS NULL OR s.codusu = @RequesterId)
              AND (@Status IS NULL OR s.nulo = @Status)
              AND (@Search IS NULL
                   OR s.numsol LIKE '%' + @Search + '%'
                   OR s.Nomben LIKE '%' + @Search + '%'
                   OR s.consol LIKE '%' + @Search + '%'
                   OR s.codtra LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), s.codsup) LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR s.totsol >= @MinAmount)
              AND (@MaxAmount IS NULL OR s.totsol <= @MaxAmount);

            SELECT
                s.numsol AS Numsol,
                s.fecsol AS Fecsol,
                s.codsup AS Codsup,
                s.horsol AS Horsol,
                s.totsol AS Totsol,
                s.codtra AS Codtra,
                s.codusu AS Codusu,
                s.nulo AS Nulo,
                s.codcue AS Codcue,
                s.feccan AS Feccan,
                s.usucan AS Usucan,
                s.notcan AS Notcan,
                s.consol AS Consol,
                s.Nomben AS Nomben,
                s.numche AS Numche,
                s.numreg AS Numreg,
                s.totretisr AS Totretisr,
                s.totretitb AS Totretitb,
                s.tipsol AS Tipsol,
                s.Sucursal AS Sucursal
            FROM dbo.bandbfsolicitud s
            WHERE (@DateFrom IS NULL OR s.fecsol >= @DateFrom)
              AND (@DateTo IS NULL OR s.fecsol < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR s.codcue = @AccountId)
              AND (@RequesterId IS NULL OR s.codusu = @RequesterId)
              AND (@Status IS NULL OR s.nulo = @Status)
              AND (@Search IS NULL
                   OR s.numsol LIKE '%' + @Search + '%'
                   OR s.Nomben LIKE '%' + @Search + '%'
                   OR s.consol LIKE '%' + @Search + '%'
                   OR s.codtra LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(20), s.codsup) LIKE '%' + @Search + '%')
              AND (@MinAmount IS NULL OR s.totsol >= @MinAmount)
              AND (@MaxAmount IS NULL OR s.totsol <= @MaxAmount)
            ORDER BY {sortColumn} {sortDirection}, s.numsol DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            CreateFilterParameters(filter, offset, pageSize),
            cancellationToken: cancellationToken));
        var totalItems = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<BandbfSolicitudDto>()).AsList();
        return CreatePage(items, page, pageSize, totalItems);
    }

    public async Task<BankCheckRequestDetails?> GetCheckRequestDetailsAsync(
        string requestId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                s.numsol AS Numsol,
                s.fecsol AS Fecsol,
                s.codsup AS Codsup,
                s.horsol AS Horsol,
                s.totsol AS Totsol,
                s.codtra AS Codtra,
                s.codusu AS Codusu,
                s.nulo AS Nulo,
                s.codcue AS Codcue,
                s.feccan AS Feccan,
                s.usucan AS Usucan,
                s.notcan AS Notcan,
                s.consol AS Consol,
                s.Nomben AS Nomben,
                s.numche AS Numche,
                s.numreg AS Numreg,
                s.totretisr AS Totretisr,
                s.totretitb AS Totretitb,
                s.tipsol AS Tipsol,
                s.Sucursal AS Sucursal
            FROM dbo.bandbfsolicitud s
            WHERE s.numsol = @RequestId;

            SELECT
                d.numsol AS Numsol,
                d.numreg AS Numreg,
                d.monpag AS Monpag,
                d.refreg AS Refreg,
                d.monretitb AS Monretitb,
                d.mondes AS Mondes,
                d.monretisr AS Monretisr
            FROM dbo.bandbfdetsolicitud d
            WHERE d.numsol = @RequestId
            ORDER BY d.numreg;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { RequestId = requestId.Trim() },
            cancellationToken: cancellationToken));
        var request = await multi.ReadSingleOrDefaultAsync<BandbfSolicitudDto>();
        if (request is null)
        {
            return null;
        }

        var details = (await multi.ReadAsync<BandbfdetsolicitudDto>()).AsList();
        return new BankCheckRequestDetails(request, details);
    }

    public async Task<PagedResult<BankRegister>> GetIssuedChecksAsync(
        BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize, offset) = GetPage(filter);
        var sortColumn = GetSortColumn(
            filter,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["date"] = "r.fecreg",
                ["number"] = "r.numche",
                ["amount"] = "CASE WHEN ABS(r.totdeb) >= ABS(r.totcre) THEN ABS(r.totdeb) ELSE ABS(r.totcre) END"
            },
            "r.fecreg");
        var sortDirection = GetSortDirection(filter.SortDirection);
        var sql = $"""
            SELECT COUNT(*)
            FROM dbo.bandbfregistros r
            WHERE r.numche IS NOT NULL
              AND (@DateFrom IS NULL OR r.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR r.fecreg < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR r.codcue = @AccountId)
              AND (@Status IS NULL OR r.nulo = @Status)
              AND (@Search IS NULL
                   OR CONVERT(varchar(30), r.numche) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(30), r.numreg) LIKE '%' + @Search + '%'
                   OR COALESCE(r.desreg, '') LIKE '%' + @Search + '%'
                   OR r.codtra LIKE '%' + @Search + '%'
                   OR r.notre1 LIKE '%' + @Search + '%'
                   OR r.notre2 LIKE '%' + @Search + '%'
                   OR r.notre3 LIKE '%' + @Search + '%')
              AND (
                   ((@MinAmount IS NULL OR ABS(r.totdeb) >= @MinAmount)
                    AND (@MaxAmount IS NULL OR ABS(r.totdeb) <= @MaxAmount))
                   OR ((@MinAmount IS NULL OR ABS(r.totcre) >= @MinAmount)
                       AND (@MaxAmount IS NULL OR ABS(r.totcre) <= @MaxAmount))
              );

            SELECT
                r.numreg AS Numreg,
                r.fecreg AS Fecreg,
                r.numche AS Numche,
                r.codcue AS Codcue,
                c.numcue AS Numcue,
                c.descue AS Descue,
                b.desban AS Banco,
                r.codtip AS Codtip,
                r.totdeb AS Totdeb,
                r.totcre AS Totcre,
                r.impche AS Impche,
                r.notre1 AS Notre1,
                r.notre2 AS Notre2,
                r.notre3 AS Notre3,
                r.nulo AS Nulo,
                r.codtra AS Codtra,
                r.ncfreg AS Ncfreg,
                r.feccan AS Feccan,
                r.notcan AS Notcan,
                r.usucan AS Usucan,
                r.estreg AS Estreg,
                r.marcar AS Marcar,
                r.regini AS Regini,
                r.proceso AS Proceso,
                r.codusu AS Codusu,
                r.ncfmod AS Ncfmod,
                r.totcap AS Totcap,
                r.totint AS Totint,
                r.cheend AS Cheend,
                r.totretisr AS Totretisr,
                r.totretitb AS Totretitb,
                r.sucursal AS Sucursal,
                r.tipent AS Tipent,
                r.desreg AS Desreg,
                r.tasa AS Tasa,
                r.totcom AS Totcom,
                r.codsup AS Codsup,
                r.fecha_registro AS FechaRegistro
            FROM dbo.bandbfregistros r
            LEFT JOIN dbo.bandbfcuentas c ON c.codcue = r.codcue
            LEFT JOIN dbo.bandbfbancos b ON b.codban = c.codban
            WHERE r.numche IS NOT NULL
              AND (@DateFrom IS NULL OR r.fecreg >= @DateFrom)
              AND (@DateTo IS NULL OR r.fecreg < DATEADD(day, 1, @DateTo))
              AND (@AccountId IS NULL OR r.codcue = @AccountId)
              AND (@Status IS NULL OR r.nulo = @Status)
              AND (@Search IS NULL
                   OR CONVERT(varchar(30), r.numche) LIKE '%' + @Search + '%'
                   OR CONVERT(varchar(30), r.numreg) LIKE '%' + @Search + '%'
                   OR COALESCE(r.desreg, '') LIKE '%' + @Search + '%'
                   OR r.codtra LIKE '%' + @Search + '%'
                   OR r.notre1 LIKE '%' + @Search + '%'
                   OR r.notre2 LIKE '%' + @Search + '%'
                   OR r.notre3 LIKE '%' + @Search + '%')
              AND (
                   ((@MinAmount IS NULL OR ABS(r.totdeb) >= @MinAmount)
                    AND (@MaxAmount IS NULL OR ABS(r.totdeb) <= @MaxAmount))
                   OR ((@MinAmount IS NULL OR ABS(r.totcre) >= @MinAmount)
                       AND (@MaxAmount IS NULL OR ABS(r.totcre) <= @MaxAmount))
              )
            ORDER BY {sortColumn} {sortDirection}, r.numreg DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            CreateFilterParameters(filter, offset, pageSize),
            cancellationToken: cancellationToken));
        var totalItems = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<BankRegister>()).AsList();
        return CreatePage(items, page, pageSize, totalItems);
    }

    private static (int Page, int PageSize, int Offset) GetPage(BankFeatureFilter filter)
    {
        var page = Math.Clamp(filter.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        return (page, pageSize, (page - 1) * pageSize);
    }

    private static object CreateFilterParameters(BankFeatureFilter filter, int offset, int pageSize) => new
    {
        DateFrom = filter.DateFrom?.Date,
        DateTo = filter.DateTo?.Date,
        filter.AccountId,
        filter.BankId,
        filter.CustomerId,
        filter.RequesterId,
        filter.Status,
        Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(),
        filter.MinAmount,
        filter.MaxAmount,
        Offset = offset,
        PageSize = pageSize
    };

    private static string GetSortColumn(
        BankFeatureFilter filter,
        Dictionary<string, string> sortColumns,
        string defaultColumn)
    {
        return filter.SortBy is not null && sortColumns.TryGetValue(filter.SortBy, out var sortColumn)
            ? sortColumn
            : defaultColumn;
    }

    private static string GetSortDirection(string? sortDirection)
    {
        return string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? "ASC"
            : "DESC";
    }

    private static PagedResult<T> CreatePage<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalItems)
    {
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<T>(items, page, pageSize, totalItems, totalPages);
    }

    private sealed class ReconciliationSummaryRow
    {
        public int TotalItems { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public int ReconciledItems { get; set; }
    }
}
