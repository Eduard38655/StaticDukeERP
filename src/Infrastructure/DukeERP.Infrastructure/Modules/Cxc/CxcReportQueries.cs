using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Cxc;

/// <summary>
/// Lecturas de los reportes de cuentas por cobrar. El balance a una fecha reutiliza pro_cxc_balance_Fecha; el resto
/// replica las tablas que usan los formatos CXCREP* del legacy, con los maestros de clientes en Duke_Comun.
/// </summary>
public sealed class CxcReportQueries(ISqlConnectionFactory connectionFactory) : ICxcReportQueries
{
    private const int CommandTimeout = 60;

    public async Task<Result<CxcCatalogos>> GetCatalogsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codtip AS Code, RTRIM(destip) AS Description FROM Duke_Comun.dbo.cxcdbftipos WHERE nulo = 0 ORDER BY destip;
            SELECT CodEmp AS Code, RTRIM(nomemp) AS Description FROM dbo.nomdbfempleados
                WHERE nulo = 0 AND (venemp <> 0 OR CodEmp IN (SELECT codven FROM Duke_Comun.dbo.cxcdbfrutas)
                    OR CodEmp IN (SELECT codven FROM Duke_Comun.dbo.cxcdbfclientes)) ORDER BY nomemp;
            SELECT codciu AS Code, RTRIM(desciu) AS Description FROM Duke_Comun.dbo.cxcdbfciudades WHERE nulo = 0 ORDER BY desciu;
            SELECT CodRut AS Code, RTRIM(desrut) AS Description FROM Duke_Comun.dbo.cxcdbfrutas WHERE nulo = 0 ORDER BY desrut;
            SELECT codsec AS Code, RTRIM(dessec) AS Description FROM Duke_Comun.dbo.cxcdbfsectores WHERE nulo = 0 ORDER BY dessec;
            SELECT codmon AS Code, RTRIM(abrmon) AS Description FROM dbo.invdbfmonedas WHERE nulo = 0 ORDER BY codmon;
            SELECT idtipo AS Code, RTRIM(Descripcion) AS Description FROM dbo.cxcdbfingresos_tipos WHERE Nulo = 0 ORDER BY Descripcion;
            SELECT codcue AS Code, RTRIM(numcue) + ' · ' + RTRIM(descue) AS Description FROM dbo.bandbfcuentas WHERE nulo = 0 ORDER BY numcue;
            SELECT CodCon AS Code, RTRIM(descon) AS Description FROM Duke_Comun.dbo.cxcdbfcondiciones WHERE nulo = 0 ORDER BY descon;
            SELECT DISTINCT tipncf AS Code, CONVERT(varchar(12), tipncf) AS Description
                FROM Duke_Comun.dbo.cxcdbfclientes WHERE tipncf > 0 ORDER BY Code;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, commandTimeout: CommandTimeout,
            cancellationToken: cancellationToken));
        var tipos = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var vendedores = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var ciudades = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var rutas = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var sectores = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var monedas = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var tiposIngreso = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var cuentas = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var condiciones = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        var tiposNcf = (await grid.ReadAsync<CxcOpcion>()).ToArray();
        return Result<CxcCatalogos>.Success(new(tipos, vendedores, ciudades, rutas, sectores, monedas, tiposIngreso, cuentas,
            condiciones, tiposNcf));
    }

    public async Task<Result<IReadOnlyList<CxcClienteOpcion>>> SearchCustomersAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        var text = search?.Trim() ?? string.Empty;
        if (text.Length > 60) return Result<IReadOnlyList<CxcClienteOpcion>>.Failure(
            Error.Validation("Cxc.InvalidFilter", "La búsqueda no puede superar 60 caracteres."));
        const string sql = """
            SELECT TOP (30) codcli AS Code, RTRIM(nomcli) AS Name, RTRIM(ISNULL(rnccli, '')) AS Rnc, nulo AS RawStatus
            FROM Duke_Comun.dbo.cxcdbfclientes
            WHERE @Search = '' OR nomcli LIKE @Like ESCAPE '^' OR rnccli LIKE @Like ESCAPE '^'
                OR (@Code IS NOT NULL AND codcli = @Code)
            ORDER BY CASE WHEN codcli = @Code THEN 0 ELSE 1 END, nomcli;
            """;
        var escaped = EscapeLike(text);
        int? code = int.TryParse(text, out var parsed) && parsed > 0 ? parsed : null;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcClienteOpcion>(new CommandDefinition(sql,
            new { Search = text, Like = $"%{escaped}%", Code = code }, commandTimeout: CommandTimeout,
            cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcClienteOpcion>>.Success(rows.ToArray());
    }

    public async Task<Result<CxcClienteOpcion>> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (1) codcli AS Code, RTRIM(nomcli) AS Name, RTRIM(ISNULL(rnccli, '')) AS Rnc, nulo AS RawStatus
            FROM Duke_Comun.dbo.cxcdbfclientes WHERE codcli = @CustomerId;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<CxcClienteOpcion>(new CommandDefinition(sql,
            new { CustomerId = customerId }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return row is null
            ? Result<CxcClienteOpcion>.Failure(Error.NotFound("Cxc.CustomerNotFound", "El cliente seleccionado no existe."))
            : Result<CxcClienteOpcion>.Success(row);
    }

    public async Task<Result<IReadOnlyList<CxcBalanceRow>>> GetBalanceAsync(CxcBalanceFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var parameters = new DynamicParameters();
        parameters.Add("AlaFecha", filter.AsOf.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("CodigoCliente", filter.CustomerId, DbType.Int32);
        parameters.Add("TipoCliente", filter.CustomerTypeId, DbType.Int32);
        parameters.Add("CodigoVendedor", filter.SellerId, DbType.Int32);
        parameters.Add("CodigoCiudad", filter.CityId, DbType.Int32);
        parameters.Add("CodigoRuta", filter.RouteId, DbType.Int32);
        parameters.Add("CodigoSector", filter.SectorId, DbType.Int32);
        parameters.Add("Moneda", filter.Currency, DbType.Int32);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<BalanceRecord>(new CommandDefinition("dbo.pro_cxc_balance_Fecha", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcBalanceRow>>.Success(rows.Select(row => new CxcBalanceRow(
            Trim(row.NumReg), row.FecReg, row.FecVen, Trim(row.RefReg), Trim(row.NcfReg), row.TipReg ?? 0, row.Dias ?? 0,
            row.BalReg ?? 0, row.TotReg ?? 0, row.PagFut ?? 0, row.CodCli, Trim(row.NomCli), Trim(row.TelCli), Trim(row.CelCli),
            Trim(row.DirCli), Trim(row.RncCli), row.CueInc ?? 0, Trim(row.NumPag), row.FecPag, row.MonPag ?? 0,
            Trim(row.NomEmp), Trim(row.DesRut), Trim(row.AbrMon), row.CodVen ?? 0, row.CodRut ?? 0)).ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcMovementRow>>> GetMovementsAsync(CxcMovementsFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Débitos y créditos con las mismas fuentes y montos que pro_cxc_balance_Fecha, para que el balance cuadre con él.
        const string sql = """
            SELECT RTRIM(r.numreg) AS Document, r.fecreg AS Date, 1 AS Kind, r.tipreg AS RecordType,
                RTRIM(ISNULL(r.refreg, '')) AS Reference, r.totreg AS Debit, CAST(0 AS numeric(18, 2)) AS Credit,
                r.balreg AS Pending, ISNULL(r.pagfut, 0) AS FutureCheck,
                CAST(0 AS numeric(18, 2)) AS Cash, CAST(0 AS numeric(18, 2)) AS [Check],
                CAST(0 AS numeric(18, 2)) AS Card, CAST(0 AS numeric(18, 2)) AS Transfer
            FROM dbo.cxcdbfregistros r
            WHERE r.codcli = @CustomerId AND r.moneda = @Currency AND r.nulo = 0 AND r.fecreg < @Until
            UNION ALL
            SELECT RTRIM(c.numcob), c.feccob, 2, NULL, RTRIM(ISNULL(c.refcob, '')), 0, d.Monto, 0, 0,
                ISNULL(c.totefe, 0), ISNULL(c.totche, 0), ISNULL(c.tottar, 0), ISNULL(c.tottra, 0)
            FROM dbo.cxcdbfcobros c
            INNER JOIN (SELECT numcob, SUM(moncob) AS Monto FROM dbo.cxcdbfdetcobros GROUP BY numcob) d ON d.numcob = c.numcob
            WHERE c.codcli = @CustomerId AND c.moneda = @Currency AND c.nulo = 0 AND c.feccob < @Until
            UNION ALL
            SELECT RTRIM(n.numreg), n.fecreg, CASE WHEN n.TipReg = 2 THEN 4 ELSE 3 END, NULL, RTRIM(ISNULL(n.refreg, '')),
                CASE WHEN n.TipReg = 2 THEN 0 ELSE d.Monto END, CASE WHEN n.TipReg = 2 THEN d.Monto ELSE 0 END, 0, 0, 0, 0, 0, 0
            FROM dbo.cxcdbfdebcre n
            INNER JOIN (SELECT numreg, SUM(monreg) AS Monto FROM dbo.cxcdbfdetdebcre GROUP BY numreg) d ON d.numreg = n.numreg
            WHERE n.codcli = @CustomerId AND n.moneda = @Currency AND n.nulo = 0 AND n.fecreg < @Until
            UNION ALL
            SELECT RTRIM(c.numcob), c.feccob, 5, NULL, RTRIM(ISNULL(c.refcob, '')), 0, d.Monto, 0, 0, 0, 0, 0, 0
            FROM dbo.cxcdbfcobros_depositos c
            INNER JOIN (SELECT numcob, SUM(monto) AS Monto FROM dbo.cxcdbfcobrosadelantos GROUP BY numcob) d ON d.numcob = c.numcob
            WHERE c.codcli = @CustomerId AND c.moneda = @Currency AND c.nulo = 0 AND c.feccob < @Until;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcMovementRow>(new CommandDefinition(sql, new
        {
            filter.CustomerId,
            filter.Currency,
            Until = filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue)
        }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcMovementRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcInvoiceRecordRow>>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(r.numreg) AS Document, r.fecreg AS Date, RTRIM(ISNULL(r.refreg, '')) AS Reference,
                RTRIM(ISNULL(r.ncfreg, '')) AS Ncf, r.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName,
                ISNULL(r.tipreg, 0) AS RecordType, ISNULL(r.monexc, 0) AS Exempt,
                r.totreg - r.totitb - ISNULL(r.monexc, 0) AS Taxed, r.totitb AS Itbis, r.totreg AS Total,
                r.balreg AS Balance, r.nulo AS RawStatus, RTRIM(ISNULL(e.nomemp, '')) AS SellerName,
                RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, r.fecven AS DueDate
            FROM dbo.cxcdbfregistros r
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = r.codcli
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = r.codven
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = r.moneda
            WHERE r.fecreg >= @From AND r.fecreg < @Until AND r.tipreg IN @Types
                AND (@Status = 'all' OR (@Status = 'active' AND r.nulo = 0) OR (@Status = 'cancelled' AND r.nulo <> 0))
                AND (@Ncf = 'all' OR (@Ncf = 'with' AND RTRIM(ISNULL(r.ncfreg, '')) <> '')
                    OR (@Ncf = 'without' AND RTRIM(ISNULL(r.ncfreg, '')) = ''))
                AND (@AmountOperator = 'all' OR (@AmountOperator = 'greater' AND r.totreg > @Amount)
                    OR (@AmountOperator = 'less' AND r.totreg < @Amount) OR (@AmountOperator = 'equal' AND r.totreg = @Amount))
                AND (@SellerId IS NULL OR r.codven = @SellerId)
                AND {CustomerConditions("r", "c")}
            ORDER BY {filter.OrderBy switch
            {
                "document" => "r.numreg",
                "customer" => "c.nomcli, r.fecreg, r.numreg",
                _ => "r.fecreg, r.numreg"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Types", RecordTypes(filter.IncludeCxcRecords, filter.IncludeSales, filter.IncludeReturnedChecks));
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        parameters.Add("Ncf", filter.Ncf, DbType.AnsiString);
        parameters.Add("AmountOperator", filter.AmountOperator, DbType.AnsiString);
        parameters.Add("Amount", filter.Amount ?? 0, DbType.Decimal);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcInvoiceRecordRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcInvoiceRecordRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcCollectionRow>>> GetCollectionsAsync(CxcCollectionsFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(b.numcob) AS Document, b.feccob AS Date, RTRIM(ISNULL(b.refcob, '')) AS Reference,
                b.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, b.codven AS SellerId,
                RTRIM(ISNULL(e.nomemp, '')) AS SellerName, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation,
                b.totcob + b.totdes + ISNULL(b.totcar, 0) AS Subtotal, b.totdes AS Discount,
                ISNULL(b.totretisr, 0) AS IsrRetention, ISNULL(b.totretitb, 0) AS ItbisRetention, b.totcob AS Net,
                b.totefe AS Cash, b.totche AS [Check], b.tottar AS Card, b.tottra AS Transfer,
                ISNULL(b.chedev, 0) AS ReturnedCheck, b.nulo AS RawStatus,
                RTRIM(ISNULL(b.notPag, '')) AS PaymentNote, ISNULL(b.totcar, 0) AS Charge
            FROM dbo.cxcdbfcobros b
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = b.codcli
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = b.codven
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = b.moneda
            WHERE b.feccob >= @From AND b.feccob < @Until
                AND (@Status = 'all' OR (@Status = 'active' AND b.nulo = 0) OR (@Status = 'cancelled' AND b.nulo <> 0))
                AND (@ReturnedCheck = 'all' OR (@ReturnedCheck = 'yes' AND ISNULL(b.chedev, 0) <> 0)
                    OR (@ReturnedCheck = 'no' AND ISNULL(b.chedev, 0) = 0))
                AND (@AnyMethod = 0 OR (@OnlyCash = 1 AND b.totefe <> 0) OR (@OnlyChecks = 1 AND b.totche <> 0)
                    OR (@OnlyTransfers = 1 AND b.tottra <> 0) OR (@OnlyCards = 1 AND b.tottar <> 0))
                AND (@SellerId IS NULL OR b.codven = @SellerId)
                AND {CustomerConditions("b", "c")}
            ORDER BY {filter.OrderBy switch
            {
                "document" => "b.numcob",
                "customer" => "c.nomcli, b.feccob, b.numcob",
                _ => "b.feccob, b.numcob"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        parameters.Add("ReturnedCheck", filter.ReturnedCheck, DbType.AnsiString);
        parameters.Add("AnyMethod", filter.OnlyCash || filter.OnlyChecks || filter.OnlyTransfers || filter.OnlyCards);
        parameters.Add("OnlyCash", filter.OnlyCash);
        parameters.Add("OnlyChecks", filter.OnlyChecks);
        parameters.Add("OnlyTransfers", filter.OnlyTransfers);
        parameters.Add("OnlyCards", filter.OnlyCards);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcCollectionRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcCollectionRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcNoteRow>>> GetNotesAsync(CxcNotesFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Columnas de CXCREPDEBCRE001; «Días» es fecreg - FecFac (fecha de la factura afectada).
        // Crédito por devolución: tipcre = 0, que es lo que inserta pa_Inv_devoluciones_ventas; las notas manuales llevan 1.
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(n.numreg) AS Document, n.fecreg AS Date, RTRIM(ISNULL(n.numfac, '')) AS InvoiceNumber,
                f.fecreg AS InvoiceDate, ISNULL(DATEDIFF(day, f.fecreg, n.fecreg), 0) AS Days, n.codcli AS CustomerId,
                RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, RTRIM(ISNULL(c.rnccli, '')) AS Rnc,
                RTRIM(ISNULL(n.ncfreg, '')) AS Ncf, RTRIM(ISNULL(n.ncffac, '')) AS ModifiedNcf, ISNULL(n.conreg, '') AS Concept,
                ISNULL(n.totgra, 0) AS Taxed, ISNULL(n.totexe, 0) AS Exempt, n.totitb AS Itbis, n.totreg AS Total,
                CAST(CASE WHEN ISNULL(n.tipcre, 0) = 0 THEN 1 ELSE 0 END AS bit) AS IsReturn, n.nulo AS RawStatus,
                RTRIM(ISNULL(e.nomemp, '')) AS SellerName, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfdebcre n
            LEFT JOIN dbo.cxcdbfregistros f ON f.numreg = n.numfac
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = n.codcli
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = n.codven
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = n.moneda
            WHERE n.fecreg >= @From AND n.fecreg < @Until AND n.TipReg = @NoteType
                AND (@IncludeReturns = 1 OR ISNULL(n.tipcre, 0) <> 0)
                AND (@Days = 'all' OR (@Days = 'upTo30' AND DATEDIFF(day, f.fecreg, n.fecreg) <= 30)
                    OR (@Days = 'over30' AND DATEDIFF(day, f.fecreg, n.fecreg) > 30))
                AND (@Ncf = 'all' OR (@Ncf = 'with' AND RTRIM(ISNULL(n.ncfreg, '')) <> '')
                    OR (@Ncf = 'without' AND RTRIM(ISNULL(n.ncfreg, '')) = ''))
                AND (@Status = 'all' OR (@Status = 'active' AND n.nulo = 0) OR (@Status = 'cancelled' AND n.nulo <> 0))
                AND (@SellerId IS NULL OR n.codven = @SellerId)
                AND {CustomerConditions("n", "c")}
            ORDER BY {filter.OrderBy switch
            {
                "document" => "n.numreg",
                "customer" => "c.nomcli, n.fecreg, n.numreg",
                _ => "n.fecreg, n.numreg"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("NoteType", filter.NoteType == "debit" ? 1 : 2, DbType.Int32);
        parameters.Add("IncludeReturns", filter.IncludeReturns);
        parameters.Add("Days", filter.Days, DbType.AnsiString);
        parameters.Add("Ncf", filter.Ncf, DbType.AnsiString);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcNoteRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcNoteRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcOtherIncomeRow>>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Otros ingresos no exigen cliente: «A nombre de» es texto libre (cxcdbfingresos.nomcli).
        // cxcdbfingresos también guarda los cobros por adelantado (secuencia 37); se excluyen por la letra de esa secuencia.
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(i.numreg) AS Document, i.fecreg AS Date, RTRIM(ISNULL(i.refreg, '')) AS Reference,
                RTRIM(i.nomcli) AS Name, i.conreg AS Concept, ISNULL(i.idtipo, 0) AS TypeId,
                RTRIM(ISNULL(t.Descripcion, '')) AS TypeDescription, ISNULL(i.totefe, 0) AS Cash, ISNULL(i.totche, 0) AS [Check],
                ISNULL(i.tottar, 0) AS Card, ISNULL(i.tottra, 0) AS Transfer, i.totreg AS Total, i.nulo AS RawStatus,
                RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfingresos i
            LEFT JOIN dbo.cxcdbfingresos_tipos t ON t.idtipo = i.idtipo
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = i.moneda
            WHERE i.fecreg >= @From AND i.fecreg < @Until AND i.moneda = @Currency
                AND (@Status = 'all' OR (@Status = 'active' AND i.nulo = 0) OR (@Status = 'cancelled' AND i.nulo <> 0))
                AND (@IncomeTypeId IS NULL OR i.idtipo = @IncomeTypeId)
                AND (@Name = '' OR i.nomcli LIKE @Like ESCAPE '^')
                AND NOT EXISTS (SELECT 1 FROM dbo.Invdbfsecuencias s WHERE s.numero = 37 AND i.numreg LIKE RTRIM(s.Letra) + '%')
            ORDER BY {filter.OrderBy switch
            {
                "document" => "i.numreg",
                "name" => "i.nomcli, i.fecreg, i.numreg",
                _ => "i.fecreg, i.numreg"
            }};
            """;
        var name = filter.Name?.Trim() ?? string.Empty;
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Currency", filter.Currency, DbType.Int32);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        parameters.Add("IncomeTypeId", filter.IncomeTypeId, DbType.Int32);
        parameters.Add("Name", name);
        parameters.Add("Like", $"%{EscapeLike(name)}%");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcOtherIncomeRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcOtherIncomeRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcReturnedCheckRow>>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Misma fuente que view_cxc_cheques_Devueltos (tipreg = 5), con LEFT JOIN para no perder cheques sin banco o cuenta.
        // totreg = totche (monto del cheque) + totcar (cargo por devolución).
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(r.numreg) AS Document, r.fecreg AS Date, RTRIM(ISNULL(r.refreg, '')) AS CheckNumber,
                r.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, RTRIM(ISNULL(b.desban, '')) AS BankName,
                RTRIM(ISNULL(q.numcue, '')) AS AccountNumber, ISNULL(r.notre1, '') AS Concept, ISNULL(r.totche, 0) AS CheckAmount,
                ISNULL(r.totcar, 0) AS Charge, r.totreg AS Total, r.balreg AS Balance, r.nulo AS RawStatus,
                RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfregistros r
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = r.codcli
            LEFT JOIN dbo.bandbfbancos b ON b.codban = r.codban
            LEFT JOIN dbo.bandbfcuentas q ON q.codcue = r.codcue
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = r.moneda
            WHERE r.tipreg = 5 AND (@From IS NULL OR r.fecreg >= @From) AND r.fecreg < @Until
                AND (@Status = 'all' OR (@Status = 'active' AND r.nulo = 0) OR (@Status = 'cancelled' AND r.nulo <> 0))
                AND (@SellerId IS NULL OR r.codven = @SellerId)
                AND {CustomerConditions("r", "c")}
            ORDER BY {filter.OrderBy switch
            {
                "document" => "r.numreg",
                "customer" => "c.nomcli, r.fecreg, r.numreg",
                _ => "r.fecreg, r.numreg"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From?.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcReturnedCheckRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcReturnedCheckRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcAdvanceRow>>> GetAdvancesAsync(CxcAdvancesFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // pa_cxc_cobros_adelantado guarda el recibo en cxcdbfingresos con la secuencia 37 («COBROS POR ADELANTADO»).
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(i.numreg) AS Document, i.fecreg AS Date, RTRIM(ISNULL(i.refreg, '')) AS Reference,
                i.codcli AS CustomerId, RTRIM(i.nomcli) AS Name, i.conreg AS Concept, ISNULL(i.totefe, 0) AS Cash,
                ISNULL(i.totche, 0) AS [Check], ISNULL(i.tottar, 0) AS Card, ISNULL(i.tottra, 0) AS Transfer, i.totreg AS Total,
                i.balreg AS Balance, i.nulo AS RawStatus, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfingresos i
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = i.moneda
            WHERE EXISTS (SELECT 1 FROM dbo.Invdbfsecuencias s WHERE s.numero = 37 AND i.numreg LIKE RTRIM(s.Letra) + '%') AND i.fecreg >= @From AND i.fecreg < @Until AND i.moneda = @Currency
                AND (@CustomerId IS NULL OR i.codcli = @CustomerId)
                AND (@Status = 'all' OR (@Status = 'active' AND i.nulo = 0) OR (@Status = 'cancelled' AND i.nulo <> 0))
                AND (@OnlyWithBalance = 0 OR (i.nulo = 0 AND i.balreg <> 0))
            ORDER BY {filter.OrderBy switch
            {
                "document" => "i.numreg",
                "customer" => "i.nomcli, i.fecreg, i.numreg",
                _ => "i.fecreg, i.numreg"
            }};
            """;
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Currency", filter.Currency, DbType.Int32);
        parameters.Add("CustomerId", filter.CustomerId, DbType.Int32);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        parameters.Add("OnlyWithBalance", filter.OnlyWithBalance);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcAdvanceRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcAdvanceRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcAdvanceApplicationRow>>> GetAdvanceApplicationsAsync(IReadOnlyList<string> advances,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(advances);
        // pa_cxc_aplicar_depositos: cada detalle lleva en Refcob el anticipo que rebaja y en Numfac la factura cobrada.
        const string sql = """
            SELECT RTRIM(d.refcob) AS AdvanceDocument, RTRIM(c.numcob) AS Document, c.feccob AS Date,
                RTRIM(d.numfac) AS InvoiceNumber, d.monto AS Amount
            FROM dbo.cxcdbfcobros_depositos c
            INNER JOIN dbo.cxcdbfcobrosadelantos d ON d.numcob = c.numcob
            WHERE c.nulo = 0 AND d.nulo = 0 AND RTRIM(d.refcob) IN @Advances;
            """;
        var applications = new List<CxcAdvanceApplicationRow>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        foreach (var chunk in advances.Distinct(StringComparer.Ordinal).Chunk(1000))
        {
            applications.AddRange(await connection.QueryAsync<CxcAdvanceApplicationRow>(new CommandDefinition(sql,
                new { Advances = chunk }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken)));
        }
        return Result<IReadOnlyList<CxcAdvanceApplicationRow>>.Success(applications);
    }

    public async Task<Result<IReadOnlyList<CxcDepositRow>>> GetDepositsAsync(CxcDepositsFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Encabezados de pa_cxc_depositos_por_cobros (CXCREPCOBROSDEPOSITOS001): cuenta propia, banco, cantidad y montos.
        var sql = $"""
            SELECT TOP (@Limit) d.numreg AS Number, d.fecreg AS Date, RTRIM(ISNULL(q.numcue, '')) AS AccountNumber,
                RTRIM(ISNULL(b.desban, '')) AS BankName, d.canreg AS Count, d.totefe AS Cash, d.totche AS [Check],
                d.totreg AS Total, d.nulo AS RawStatus, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfdepositos_cobros d
            LEFT JOIN dbo.bandbfcuentas q ON q.codcue = d.codcue
            LEFT JOIN dbo.bandbfbancos b ON b.codban = q.codban
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = d.moneda
            WHERE d.fecreg >= @From AND d.fecreg < @Until
                AND (@AccountId IS NULL OR d.codcue = @AccountId)
                AND (@Currency = 0 OR d.moneda = @Currency)
                AND (@Status = 'all' OR (@Status = 'active' AND d.nulo = 0) OR (@Status = 'cancelled' AND d.nulo <> 0))
            ORDER BY {(filter.OrderBy == "document" ? "d.numreg" : "d.fecreg, d.numreg")};
            """;
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("AccountId", filter.AccountId, DbType.Int32);
        parameters.Add("Currency", filter.Currency, DbType.Int32);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcDepositRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcDepositRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcFutureCheckRow>>> GetFutureChecksAsync(CxcFutureChecksFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Misma fuente que view_cxc_chequesFuturos con LEFT JOIN. estcob queda vacío al registrar el cheque y
        // pa_cxc_cobros le asigna el número del cobro cuando se cobra.
        var dateColumn = filter.DateField == "deposit" ? "f.fecDep" : "f.feccob";
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(f.numcob) AS Document, f.feccob AS Date, f.fecDep AS DepositDate, f.codcli AS CustomerId,
                RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, ISNULL(CONVERT(varchar(20), CAST(f.NumChe AS bigint)), '') AS CheckNumber,
                RTRIM(ISNULL(b.desban, '')) AS BankName, RTRIM(ISNULL(f.estcob, '')) AS CashedBy, f.totcob AS Total,
                f.nulo AS RawStatus, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfchequesfuturos f
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = f.codcli
            LEFT JOIN dbo.bandbfbancos b ON b.codban = f.codBan
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = f.Moneda
            WHERE {dateColumn} >= @From AND {dateColumn} < @Until
                AND (@State = 'all' OR (@State = 'pending' AND RTRIM(ISNULL(f.estcob, '')) = '')
                    OR (@State = 'cashed' AND RTRIM(ISNULL(f.estcob, '')) <> ''))
                AND (@Status = 'all' OR (@Status = 'active' AND f.nulo = 0) OR (@Status = 'cancelled' AND f.nulo <> 0))
                AND (@SellerId IS NULL OR f.codven = @SellerId)
                AND {CustomerConditions("f", "c").Replace("f.moneda = @Currency", "ISNULL(f.Moneda, 1) = @Currency", StringComparison.Ordinal)}
            ORDER BY {filter.OrderBy switch
            {
                "date" => "f.feccob, f.numcob",
                "customer" => "c.nomcli, f.fecDep, f.numcob",
                _ => "f.fecDep, f.numcob"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("State", filter.State, DbType.AnsiString);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcFutureCheckRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcFutureCheckRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcCustomerDirectoryRow>>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // VIEW_Cxc_Reporte_Clientes usa el vendedor del maestro; LEFT JOIN conserva clientes con catálogos incompletos.
        var groupColumn = filter.GroupBy switch
        {
            "city" => "ci.desciu,",
            "type" => "t.destip,",
            "seller" => "e.nomemp,",
            "route" => "ru.desrut,",
            "priceLevel" => "ISNULL(c.tippre, 0),",
            _ => string.Empty
        };
        var sql = $"""
            SELECT TOP (@Limit) c.codcli AS CustomerId, RTRIM(c.nomcli) AS Name, RTRIM(c.rnccli) AS Rnc,
                RTRIM(c.dircli) AS Address, RTRIM(c.telcli) AS Phone, RTRIM(c.celcli) AS Cellphone,
                RTRIM(c.emacli) AS Email, RTRIM(ISNULL(t.destip, '')) AS CustomerType,
                RTRIM(ISNULL(ci.desciu, '')) AS City, RTRIM(ISNULL(ru.desrut, '')) AS Route,
                RTRIM(ISNULL(se.dessec, '')) AS Sector, RTRIM(ISNULL(co.descon, '')) AS Condition,
                RTRIM(ISNULL(e.nomemp, '')) AS SellerName, c.limcre AS CreditLimit, c.fecing AS JoinedDate,
                ISNULL(c.tippre, 0) AS PriceLevel, c.tipncf AS NcfTypeId, c.noitbi AS NoItbis,
                c.cueinc AS Uncollectible, c.nulo AS RawStatus, v.LastInvoiceDate
            FROM Duke_Comun.dbo.cxcdbfclientes c
            LEFT JOIN Duke_Comun.dbo.cxcdbftipos t ON t.codtip = c.codtip
            LEFT JOIN Duke_Comun.dbo.cxcdbfciudades ci ON ci.codciu = c.codciu
            LEFT JOIN Duke_Comun.dbo.cxcdbfrutas ru ON ru.CodRut = c.codrut
            LEFT JOIN Duke_Comun.dbo.cxcdbfsectores se ON se.codsec = c.codsec
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones co ON co.CodCon = c.codcon
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = c.codven
            LEFT JOIN (SELECT codcli, MAX(fecfac) AS LastInvoiceDate FROM dbo.invdbfventas WHERE nulo = 0 GROUP BY codcli) v
                ON v.codcli = c.codcli
            WHERE {CustomerConditions("c", "c", includeCurrency: false)}
                AND (@SellerId IS NULL OR c.codven = @SellerId)
                AND (@CodeFrom IS NULL OR c.codcli >= @CodeFrom) AND (@CodeTo IS NULL OR c.codcli <= @CodeTo)
                AND (@JoinedFrom IS NULL OR c.fecing >= @JoinedFrom) AND (@JoinedUntil IS NULL OR c.fecing < @JoinedUntil)
                AND (@Name = '' OR c.nomcli LIKE @Like ESCAPE '^')
                AND (@ConditionId IS NULL OR c.codcon = @ConditionId) AND (@NcfTypeId IS NULL OR c.tipncf = @NcfTypeId)
                AND (@Status = 'all' OR (@Status = 'active' AND c.nulo = 0) OR (@Status = 'cancelled' AND c.nulo <> 0))
                AND (@Itbis = 'all' OR (@Itbis = 'yes' AND c.noitbi = 0) OR (@Itbis = 'no' AND c.noitbi <> 0))
                AND (@Movement = 'all' OR (@Movement = 'with' AND EXISTS
                    (SELECT 1 FROM dbo.cxcdbfregistros r WHERE r.codcli = c.codcli AND r.nulo = 0))
                    OR (@Movement = 'without' AND NOT EXISTS
                    (SELECT 1 FROM dbo.cxcdbfregistros r WHERE r.codcli = c.codcli AND r.nulo = 0)))
            ORDER BY {groupColumn} {(filter.OrderBy == "code" ? "c.codcli" : "c.nomcli, c.codcli")};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("CodeFrom", filter.CodeFrom, DbType.Int32);
        parameters.Add("CodeTo", filter.CodeTo, DbType.Int32);
        parameters.Add("JoinedFrom", filter.JoinedFrom?.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("JoinedUntil", filter.JoinedTo?.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("ConditionId", filter.ConditionId, DbType.Int32);
        parameters.Add("NcfTypeId", filter.NcfTypeId, DbType.Int32);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        parameters.Add("Itbis", filter.Itbis, DbType.AnsiString);
        parameters.Add("Movement", filter.Movement, DbType.AnsiString);
        var name = filter.Name?.Trim() ?? string.Empty;
        parameters.Add("Name", name);
        parameters.Add("Like", $"%{EscapeLike(name)}%");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcCustomerDirectoryRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcCustomerDirectoryRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcPaymentAgreementRow>>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // CXCREPNOTAS002/003: notas de Duke_Comun; estacu se expone sin inventar Abierto/Cerrado.
        var sql = $"""
            SELECT TOP (@Limit) n.numero AS Number, n.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName,
                n.fecreg AS Date, RTRIM(n.nota) AS Note, n.tanda AS Shift, n.monto AS Amount,
                n.nulo AS RawStatus, n.estacu AS RawSituation
            FROM Duke_Comun.dbo.cxcdbfnotas n
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = n.codcli
            WHERE n.fecreg >= @From AND n.fecreg < @Until
                AND (@CustomerId IS NULL OR n.codcli = @CustomerId)
                AND (@Name = '' OR c.nomcli LIKE @Like ESCAPE '^')
                AND (@Status = 'all' OR (@Status = 'active' AND n.nulo = 0) OR (@Status = 'cancelled' AND n.nulo <> 0))
            ORDER BY {(filter.OrderBy == "customer" ? "c.nomcli, n.fecreg, n.numero" : "n.fecreg, n.numero")};
            """;
        var name = filter.Name?.Trim() ?? string.Empty;
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("CustomerId", filter.CustomerId, DbType.Int32);
        parameters.Add("Name", name);
        parameters.Add("Like", $"%{EscapeLike(name)}%");
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcPaymentAgreementRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcPaymentAgreementRow>>.Success(rows.ToArray());
    }

    // El documento conserva el código de cliente; la clasificación (tipo, ciudad, ruta, sector, incobrable) vive en Duke_Comun.
    private static string CustomerConditions(string document, string customer, bool includeCurrency = true) => $"""
        (@CustomerId IS NULL OR {document}.codcli = @CustomerId)
                AND (@CustomerTypeId IS NULL OR {customer}.codtip = @CustomerTypeId)
                AND (@CityId IS NULL OR {customer}.codciu = @CityId)
                AND (@RouteId IS NULL OR {customer}.codrut = @RouteId)
                AND (@SectorId IS NULL OR {customer}.codsec = @SectorId)
                AND (@Uncollectible = 'all' OR (@Uncollectible = 'yes' AND {customer}.cueinc <> 0)
                    OR (@Uncollectible = 'no' AND ISNULL({customer}.cueinc, 0) = 0))
                AND {(includeCurrency ? $"{document}.moneda = @Currency" : "1 = 1")}
        """;

    private static DynamicParameters CustomerParameters(CxcFiltroClientes filter, int limit)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("CustomerId", filter.CustomerId, DbType.Int32);
        parameters.Add("CustomerTypeId", filter.CustomerTypeId, DbType.Int32);
        parameters.Add("SellerId", filter.SellerId, DbType.Int32);
        parameters.Add("CityId", filter.CityId, DbType.Int32);
        parameters.Add("RouteId", filter.RouteId, DbType.Int32);
        parameters.Add("SectorId", filter.SectorId, DbType.Int32);
        parameters.Add("Uncollectible", filter.Uncollectible, DbType.AnsiString);
        parameters.Add("Currency", filter.Currency, DbType.Int32);
        return parameters;
    }

    private static int[] RecordTypes(bool cxcRecords, bool sales, bool returnedChecks)
    {
        var types = new List<int>(3);
        if (cxcRecords) types.Add(CxcTiposRegistro.RegistroCxc);
        if (sales) types.Add(CxcTiposRegistro.Venta);
        if (returnedChecks) types.Add(CxcTiposRegistro.ChequeDevuelto);
        return [.. types];
    }

    private static string EscapeLike(string text) => text.Replace("^", "^^", StringComparison.Ordinal)
        .Replace("%", "^%", StringComparison.Ordinal).Replace("_", "^_", StringComparison.Ordinal)
        .Replace("[", "^[", StringComparison.Ordinal);

    private static string Trim(string? value) => value?.Trim() ?? string.Empty;

    private sealed class BalanceRecord
    {
        public string? NumReg { get; init; }
        public decimal? BalReg { get; init; }
        public int CodCli { get; init; }
        public DateTime FecReg { get; init; }
        public string? RefReg { get; init; }
        public string? NcfReg { get; init; }
        public decimal? TotReg { get; init; }
        public DateTime? FecVen { get; init; }
        public decimal? PagFut { get; init; }
        public int? TipReg { get; init; }
        public int? Dias { get; init; }
        public string? NomCli { get; init; }
        public string? CelCli { get; init; }
        public string? TelCli { get; init; }
        public string? DirCli { get; init; }
        public string? RncCli { get; init; }
        public int? CueInc { get; init; }
        public DateTime? FecPag { get; init; }
        public string? NumPag { get; init; }
        public decimal? MonPag { get; init; }
        public string? AbrMon { get; init; }
        public string? NomEmp { get; init; }
        public string? DesRut { get; init; }
        public int? CodVen { get; init; }
        public int? CodRut { get; init; }
    }
}
