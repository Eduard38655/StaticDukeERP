using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Cxc;

/// <summary>
/// Lecturas de solo lectura para los FRX de cuentas por cobrar de la tercera ola. Los maestros de clientes, rutas y
/// condiciones se califican con Duke_Comun.dbo.; los documentos viven en la base de la empresa.
/// </summary>
public sealed class CxcFrxQueries(ISqlConnectionFactory connectionFactory) : ICxcFrxQueries
{
    private const int CommandTimeout = 90;

    public async Task<Result<CxcEmpresa>> GetCompanyAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (1) RTRIM(ISNULL(nomemp, '')) AS Name, RTRIM(ISNULL(diremp, '')) AS Address,
                RTRIM(ISNULL(telemp, '')) AS Phone, RTRIM(ISNULL(rncemp, '')) AS Rnc
            FROM Duke_Comun.dbo.invdbfempresas WHERE nulo = 0 ORDER BY codemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QueryFirstOrDefaultAsync<CxcEmpresa>(new CommandDefinition(sql,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<CxcEmpresa>.Success(row ?? new CxcEmpresa(string.Empty, string.Empty, string.Empty, string.Empty));
    }

    public async Task<Result<IReadOnlyList<CxcCustomerProfile>>> GetCustomerProfilesAsync(IReadOnlyList<int> customerIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(customerIds);
        // Vendedor de ruta (rut.codven) como en pro_cxc_balance_Fecha y vendedor directo (c.codven) como en los listados
        // de clientes. Balance de la empresa = Σ balreg de sus registros activos (no balcli, que es compartido por empresas).
        const string sql = """
            SELECT c.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS Name, RTRIM(ISNULL(c.refcli, '')) AS Reference,
                RTRIM(ISNULL(c.dircli, '')) AS Address, RTRIM(ISNULL(c.telcli, '')) AS Phone, RTRIM(ISNULL(c.celcli, '')) AS Cellphone,
                RTRIM(ISNULL(c.faxcli, '')) AS Fax, RTRIM(ISNULL(c.rnccli, '')) AS Rnc, RTRIM(ISNULL(c.repcli, '')) AS Representative,
                RTRIM(ISNULL(c.emacli, '')) AS Email, ISNULL(c.limcre, 0) AS CreditLimit, ISNULL(c.candia, 0) AS CustomerConditionDays,
                ISNULL(co.candia, 0) AS ConditionDays, RTRIM(ISNULL(co.descon, '')) AS ConditionName, ISNULL(c.porint, 0) AS InterestRate,
                ISNULL(ru.codven, 0) AS RouteSellerId, RTRIM(ISNULL(rv.nomemp, '')) AS RouteSellerName, ISNULL(c.codrut, 0) AS RouteId,
                RTRIM(ISNULL(ru.desrut, '')) AS RouteName, ISNULL(c.codven, 0) AS SellerId, RTRIM(ISNULL(e.nomemp, '')) AS SellerName,
                ISNULL(c.tipncf, 0) AS NcfTypeId, RTRIM(ISNULL(n.descripcion, '')) AS NcfTypeName,
                ISNULL(b.Balance, 0) AS CompanyBalance, v.LastInvoiceDate, RTRIM(ISNULL(ci.desciu, '')) AS City
            FROM Duke_Comun.dbo.cxcdbfclientes c
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones co ON co.CodCon = c.codcon
            LEFT JOIN Duke_Comun.dbo.cxcdbfciudades ci ON ci.codciu = c.codciu
            LEFT JOIN Duke_Comun.dbo.cxcdbfrutas ru ON ru.CodRut = c.codrut
            LEFT JOIN dbo.nomdbfempleados rv ON rv.CodEmp = ru.codven
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = c.codven
            LEFT JOIN dbo.ncfdbfencf_tipos n ON n.tipo_NCF = c.tipncf
            LEFT JOIN (SELECT r.codcli, SUM(r.balreg) AS Balance FROM dbo.cxcdbfregistros r
                WHERE r.nulo = 0 AND r.codcli IN @Ids GROUP BY r.codcli) b ON b.codcli = c.codcli
            LEFT JOIN (SELECT f.codcli, MAX(f.fecfac) AS LastInvoiceDate FROM dbo.invdbfventas f
                WHERE f.nulo = 0 AND f.codcli IN @Ids GROUP BY f.codcli) v ON v.codcli = c.codcli
            WHERE c.codcli IN @Ids
            ORDER BY c.codcli
            OPTION (HASH JOIN, HASH GROUP);
            """;
        // QA-UI-034 (2026-11-06): antes, la última factura y el balance se calculaban con un OUTER APPLY por cliente.
        // invdbfventas es un heap sin índice por codcli, así que eran un recorrido por cliente: con los 889 clientes
        // «GARCIA», 11 s solo esta parte y 503 a los ~52 s en la plantilla. Ahora se agregan una sola vez y se unen por
        // hash: 0,5 s, con 0 diferencias en las 889 filas (comparado en local con EXCEPT). Sin los hints el optimizador
        // elige bucles y tarda 4 s. ncfdbfencf_tipos tiene tipo_NCF único (10/10), así que el LEFT JOIN equivale al TOP (1).
        var profiles = new List<CxcCustomerProfile>(customerIds.Count);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        foreach (var chunk in customerIds.Distinct().Chunk(1000))
        {
            profiles.AddRange(await connection.QueryAsync<CxcCustomerProfile>(new CommandDefinition(sql, new { Ids = chunk },
                commandTimeout: CommandTimeout, cancellationToken: cancellationToken)));
        }
        return Result<IReadOnlyList<CxcCustomerProfile>>.Success(profiles);
    }

    public async Task<Result<IReadOnlyList<CxcCollectionDetailRow>>> GetCollectionDetailsAsync(CxcCollectionDetailsFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Una fila por factura cobrada (cxcdbfdetcobros); el vendedor es el del cobro, como en CXCREPCOBROS012/014.
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(b.numcob) AS Collection, b.feccob AS CollectionDate, RTRIM(ISNULL(b.refcob, '')) AS Reference,
                b.codcli AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, RTRIM(ISNULL(c.telcli, '')) AS Phone,
                ISNULL(b.codven, 0) AS SellerId, RTRIM(ISNULL(e.nomemp, '')) AS SellerName, RTRIM(d.numreg) AS Invoice,
                RTRIM(ISNULL(r.refreg, '')) AS InvoiceReference, ISNULL(r.fecreg, d.fecreg) AS InvoiceDate,
                ISNULL(d.moncob, 0) AS Amount, ISNULL(d.mondes, 0) AS Discount, ISNULL(d.moncar, 0) AS Charge,
                ISNULL(d.monretisr, 0) AS IsrRetention, ISNULL(d.monretitb, 0) AS ItbisRetention, ISNULL(d.monnet, 0) AS Net,
                ISNULL(d.moncom, 0) AS Commission, b.totcob AS CollectionTotal, b.nulo AS RawStatus,
                RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation
            FROM dbo.cxcdbfcobros b
            INNER JOIN dbo.cxcdbfdetcobros d ON d.numcob = b.numcob
            LEFT JOIN dbo.cxcdbfregistros r ON r.numreg = d.numreg
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = b.codcli
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = b.codven
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = b.moneda
            WHERE b.feccob >= @From AND b.feccob < @Until
                AND (@Status = 'all' OR (@Status = 'active' AND b.nulo = 0) OR (@Status = 'cancelled' AND b.nulo <> 0))
                AND (@SellerId IS NULL OR b.codven = @SellerId)
                AND {CustomerConditions("b", "c")}
            ORDER BY {filter.OrderBy switch
            {
                "document" => "b.numcob, d.numreg",
                "customer" => "c.nomcli, b.feccob, b.numcob, d.numreg",
                "seller" => "e.nomemp, b.codven, b.feccob, b.numcob, d.numreg",
                _ => "b.feccob, b.numcob, d.numreg"
            }};
            """;
        var parameters = CustomerParameters(filter, limit);
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcCollectionDetailRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcCollectionDetailRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcCustomerHistoryRow>>> GetCustomerHistoryAsync(CxcCustomerHistoryFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var sql = filter.Section switch
        {
            // CXCREPHISTORIALCLIENTE004: Documento, Fecha, Tipo, Factura, NCF, Concepto y Monto.
            "notes" => """
                SELECT TOP (@Limit) RTRIM(n.numreg) AS Document, n.fecreg AS Date, RTRIM(ISNULL(n.refreg, '')) AS Reference,
                    RTRIM(ISNULL(n.ncfreg, '')) AS Ncf, ISNULL(n.TipReg, 0) AS Kind, RTRIM(ISNULL(n.numfac, '')) AS Related,
                    ISNULL(n.conreg, '') AS Concept, '' AS Branch, ISNULL(n.totreg, 0) - ISNULL(n.totitb, 0) AS Subtotal,
                    CAST(0 AS numeric(18, 2)) AS Discount, ISNULL(n.totitb, 0) AS Itbis, ISNULL(n.totreg, 0) AS Total, n.nulo AS RawStatus
                FROM dbo.cxcdbfdebcre n
                WHERE n.codcli = @CustomerId AND (@From IS NULL OR n.fecreg >= @From) AND n.fecreg < @Until
                    AND (@Status = 'all' OR (@Status = 'active' AND n.nulo = 0) OR (@Status = 'cancelled' AND n.nulo <> 0))
                ORDER BY n.fecreg, n.numreg;
                """,
            // CXCREPHISTORIALCLIENTE006: Pedido, Fecha, Sucursal, Subtotal, Descuento, Total; estped guarda la factura.
            "orders" => """
                SELECT TOP (@Limit) RTRIM(p.numped) AS Document, p.fecped AS Date, RTRIM(ISNULL(p.refped, '')) AS Reference,
                    '' AS Ncf, ISNULL(p.tipped, 0) AS Kind, RTRIM(ISNULL(p.estped, '')) AS Related, ISNULL(p.comped, '') AS Concept,
                    RTRIM(ISNULL(s.dessuc, '')) AS Branch, ISNULL(p.subtot, 0) AS Subtotal, ISNULL(p.totdes, 0) AS Discount,
                    ISNULL(p.totitb, 0) AS Itbis, ISNULL(p.totped, 0) AS Total, p.nulo AS RawStatus
                FROM dbo.invdbfpedidos p
                LEFT JOIN dbo.invdbfsucursal s ON s.codsuc = p.Sucursal
                WHERE p.codcli = @CustomerId AND (@From IS NULL OR p.fecped >= @From) AND p.fecped < @Until
                    AND (@Status = 'all' OR (@Status = 'active' AND p.nulo = 0) OR (@Status = 'cancelled' AND p.nulo <> 0))
                ORDER BY p.fecped, p.numped;
                """,
            // CXCREPHISTORIALCLIENTE003: Factura, Fecha, Referencia, NCF, Sucursal y Total.
            _ => """
                SELECT TOP (@Limit) RTRIM(f.numfac) AS Document, f.fecfac AS Date, RTRIM(ISNULL(f.reffac, '')) AS Reference,
                    RTRIM(ISNULL(f.ncffac, '')) AS Ncf, ISNULL(f.tipfac, 0) AS Kind, '' AS Related, ISNULL(f.comfac, '') AS Concept,
                    RTRIM(ISNULL(s.dessuc, '')) AS Branch, ISNULL(f.subtot, 0) AS Subtotal, ISNULL(f.totdes, 0) AS Discount,
                    ISNULL(f.totitb, 0) AS Itbis, ISNULL(f.totfac, 0) AS Total, f.nulo AS RawStatus
                FROM dbo.invdbfventas f
                LEFT JOIN dbo.invdbfsucursal s ON s.codsuc = f.sucursal
                WHERE f.codcli = @CustomerId AND (@From IS NULL OR f.fecfac >= @From) AND f.fecfac < @Until
                    AND (@Status = 'all' OR (@Status = 'active' AND f.nulo = 0) OR (@Status = 'cancelled' AND f.nulo <> 0))
                ORDER BY f.fecfac, f.numfac;
                """
        };
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("CustomerId", filter.CustomerId, DbType.Int32);
        parameters.Add("From", filter.From?.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Until", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("Status", filter.Status, DbType.AnsiString);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CxcCustomerHistoryRow>(new CommandDefinition(sql, parameters,
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<IReadOnlyList<CxcCustomerHistoryRow>>.Success(rows.ToArray());
    }

    public async Task<Result<IReadOnlyList<CxcDocumentMovement>>> GetDocumentMovementsAsync(IReadOnlyList<string> invoices,
        DateOnly asOf, int currency, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invoices);
        // Mismas fuentes, filtros y signos que pro_cxc_balance_Fecha, pero sin agrupar: una fila por movimiento.
        // La lista llega como XML (varchar) porque las bases están en nivel de compatibilidad 100 (sin STRING_SPLIT) y una
        // lista IN de parámetros nvarchar contra columnas char impide usar los índices.
        const string sql = """
            WITH Docs AS (SELECT DISTINCT T.c.value('.', 'varchar(20)') AS numreg FROM @Invoices.nodes('/i') AS T(c))
            SELECT RTRIM(d.numreg) AS Invoice, RTRIM(c.numcob) AS Document, c.feccob AS Date, 2 AS Kind, -SUM(d.moncob) AS Amount
            FROM dbo.cxcdbfcobros c INNER JOIN dbo.cxcdbfdetcobros d ON d.numcob = c.numcob
            WHERE c.feccob <= @AsOf AND c.moneda = @Currency AND c.nulo = 0 AND d.numreg IN (SELECT numreg FROM Docs)
            GROUP BY d.numreg, c.numcob, c.feccob
            UNION ALL
            SELECT RTRIM(d.numfac), RTRIM(n.numreg), n.fecreg, CASE WHEN n.TipReg = 2 THEN 4 ELSE 3 END,
                SUM(d.monreg) * CASE WHEN n.TipReg = 2 THEN -1 ELSE 1 END
            FROM dbo.cxcdbfdebcre n INNER JOIN dbo.cxcdbfdetdebcre d ON d.numreg = n.numreg
            WHERE n.fecreg <= @AsOf AND n.moneda = @Currency AND n.nulo = 0 AND d.numfac IN (SELECT numreg FROM Docs)
            GROUP BY d.numfac, n.numreg, n.fecreg, n.TipReg
            UNION ALL
            SELECT RTRIM(d.numfac), RTRIM(c.numcob), c.feccob, 5, -SUM(d.monto)
            FROM dbo.cxcdbfcobros_depositos c INNER JOIN dbo.cxcdbfcobrosadelantos d ON d.numcob = c.numcob
            WHERE c.feccob <= @AsOf AND c.moneda = @Currency AND c.nulo = 0 AND d.numfac IN (SELECT numreg FROM Docs)
            GROUP BY d.numfac, c.numcob, c.feccob;
            """;
        var movements = new List<CxcDocumentMovement>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        foreach (var chunk in invoices.Distinct(StringComparer.Ordinal).Chunk(2000))
        {
            var xml = new System.Xml.Linq.XElement("r", chunk.Select(invoice => new System.Xml.Linq.XElement("i", invoice.Trim())));
            var parameters = new DynamicParameters();
            parameters.Add("Invoices", string.Concat(xml.Elements().Select(element => element.ToString(System.Xml.Linq.SaveOptions.DisableFormatting))), DbType.Xml);
            parameters.Add("AsOf", asOf.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
            parameters.Add("Currency", currency, DbType.Int32);
            movements.AddRange(await connection.QueryAsync<CxcDocumentMovement>(new CommandDefinition(sql, parameters,
                commandTimeout: CommandTimeout, cancellationToken: cancellationToken)));
        }
        return Result<IReadOnlyList<CxcDocumentMovement>>.Success(movements);
    }

    public async Task<Result<CxcSummaryFlows>> GetSummaryFlowsAsync(CxcSummaryFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Universo de documentos de pro_cxc_balance_Fecha: registros con cliente, tipo, ruta, vendedor, moneda y sector válidos.
        // Período = (fecha anterior, fecha final], la misma frontera que comparan los dos balances (fecreg <= @AlaFecha).
        const string sql = """
            WITH Docs AS (
                SELECT cxc.numreg, cxc.tipreg, cxc.totreg, cxc.fecreg, cxc.nulo, cxc.moneda
                FROM dbo.cxcdbfregistros cxc
                INNER JOIN dbo.view_cxcdbfclientes cli ON cxc.codcli = cli.codcli
                INNER JOIN dbo.view_cxcdbftipos tip ON cli.codtip = tip.codtip
                INNER JOIN dbo.view_cxcdbfrutas rut ON cli.codrut = rut.CodRut
                INNER JOIN dbo.nomdbfempleados emp ON rut.codven = emp.CodEmp
                INNER JOIN dbo.invdbfmonedas mon ON cxc.moneda = mon.codmon
                INNER JOIN dbo.view_cxcdbfsectores sec ON sec.codsec = cli.codsec
                WHERE cxc.moneda = @Currency
            )
            SELECT
                ISNULL((SELECT SUM(totreg) FROM Docs WHERE tipreg = 1 AND nulo = 0 AND fecreg > @Opening AND fecreg <= @Closing), 0) AS CxcRecords,
                ISNULL((SELECT SUM(totreg) FROM Docs WHERE tipreg = 2 AND nulo = 0 AND fecreg > @Opening AND fecreg <= @Closing), 0) AS Sales,
                ISNULL((SELECT SUM(totreg) FROM Docs WHERE tipreg = 5 AND nulo = 0 AND fecreg > @Opening AND fecreg <= @Closing), 0) AS ReturnedChecks,
                ISNULL((SELECT SUM(totreg) FROM Docs WHERE tipreg NOT IN (1, 2, 5) AND nulo = 0 AND fecreg > @Opening AND fecreg <= @Closing), 0) AS OtherRecords,
                ISNULL((SELECT SUM(d.monreg) FROM dbo.cxcdbfdebcre n INNER JOIN dbo.cxcdbfdetdebcre d ON d.numreg = n.numreg
                    WHERE n.TipReg <> 2 AND n.nulo = 0 AND n.moneda = @Currency AND n.fecreg > @Opening AND n.fecreg <= @Closing
                        AND d.numfac IN (SELECT numreg FROM Docs)), 0) AS DebitNotes,
                ISNULL((SELECT SUM(d.moncob) FROM dbo.cxcdbfcobros c INNER JOIN dbo.cxcdbfdetcobros d ON d.numcob = c.numcob
                    WHERE c.nulo = 0 AND c.moneda = @Currency AND c.feccob > @Opening AND c.feccob <= @Closing
                        AND d.numreg IN (SELECT numreg FROM Docs)), 0) AS Collections,
                ISNULL((SELECT SUM(d.monreg) FROM dbo.cxcdbfdebcre n INNER JOIN dbo.cxcdbfdetdebcre d ON d.numreg = n.numreg
                    WHERE n.TipReg = 2 AND n.nulo = 0 AND n.moneda = @Currency AND n.fecreg > @Opening AND n.fecreg <= @Closing
                        AND d.numfac IN (SELECT numreg FROM Docs)), 0) AS CreditNotes,
                ISNULL((SELECT SUM(d.monto) FROM dbo.cxcdbfcobros_depositos c INNER JOIN dbo.cxcdbfcobrosadelantos d ON d.numcob = c.numcob
                    WHERE c.nulo = 0 AND c.moneda = @Currency AND c.feccob > @Opening AND c.feccob <= @Closing
                        AND d.numfac IN (SELECT numreg FROM Docs)), 0) AS AppliedAdvances;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var flows = await connection.QuerySingleAsync<CxcSummaryFlows>(new CommandDefinition(sql, new
        {
            Opening = filter.From.AddDays(-1).ToDateTime(TimeOnly.MinValue),
            Closing = filter.To.ToDateTime(TimeOnly.MinValue),
            filter.Currency
        }, commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return Result<CxcSummaryFlows>.Success(flows);
    }

    private static string CustomerConditions(string document, string customer) => $"""
        (@CustomerId IS NULL OR {document}.codcli = @CustomerId)
                AND (@CustomerTypeId IS NULL OR {customer}.codtip = @CustomerTypeId)
                AND (@CityId IS NULL OR {customer}.codciu = @CityId)
                AND (@RouteId IS NULL OR {customer}.codrut = @RouteId)
                AND (@SectorId IS NULL OR {customer}.codsec = @SectorId)
                AND (@Uncollectible = 'all' OR (@Uncollectible = 'yes' AND {customer}.cueinc <> 0)
                    OR (@Uncollectible = 'no' AND ISNULL({customer}.cueinc, 0) = 0))
                AND {document}.moneda = @Currency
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
}
