using System.Data;
using System.Data.Common;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.BancosProcesos;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.CxpProcesos;

/// <summary>
/// Escrituras de CxP sobre los procedimientos legacy. Los procedimientos manejan su propia transacción
/// (BEGIN/COMMIT/ROLLBACK), por eso se ejecutan sin transacción .NET envolvente. Las cancelaciones que no
/// tienen procedimiento en el legacy se hacen con una transacción Dapper y sp_getapplock.
/// </summary>
public sealed class CxpProcesses(ISqlConnectionFactory connectionFactory, TimeProvider? timeProvider = null) : ICxpProcesses
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    private DateTime Hoy => _time.GetLocalNow().DateTime;

    public async Task<Result<CxpProcesosContexto>> GetContextAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CAST(codsuc AS varchar(10)) AS Codigo, RTRIM(dessuc) AS Descripcion FROM dbo.view_invdbfsucursal WHERE nulo = 0 ORDER BY codsuc;
            SELECT codmon AS Codigo, RTRIM(desmon) AS Descripcion, RTRIM(abrmon) AS Abreviatura, CAST(tasmon AS decimal(18, 4)) AS Tasa
              FROM dbo.invdbfmonedas WHERE nulo = 0 ORDER BY codmon;
            SELECT CAST(codgas AS varchar(10)) AS Codigo, RTRIM(desgas) AS Descripcion FROM dbo.cxpdbfgastos WHERE nulo = 0 ORDER BY codgas;
            SELECT CAST(codcon AS varchar(10)) AS Codigo, RTRIM(descon) AS Descripcion FROM dbo.cxpdbfconceptos WHERE nulo = 0 ORDER BY codcon;
            SELECT CAST(codtip AS varchar(10)) AS Codigo, RTRIM(destip) AS Descripcion FROM dbo.ncfdbftiposretencion WHERE nulo = 0 ORDER BY codtip;
            SELECT RTRIM(codtip) AS Codigo, RTRIM(destip) AS Descripcion FROM dbo.condbftipos WHERE nulo = 0 ORDER BY codtip;
            SELECT c.codcue AS Codigo, RTRIM(c.numcue) AS Numero, RTRIM(b.desban) AS Banco, RTRIM(c.descue) AS Descripcion,
                   RTRIM(ISNULL(c.cuecon, '')) AS CuentaContable, CAST(c.ultche AS decimal(18, 0)) AS UltimoCheque
              FROM dbo.bandbfcuentas AS c
              INNER JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE c.nulo = 0
             ORDER BY c.orden, c.codcue;
            SELECT codtip AS Codigo, RTRIM(destip) AS Descripcion, funtip AS Funcion, RTRIM(abrtip) AS Abreviatura,
                   RTRIM(ISNULL(tipent, '')) AS TipoEntrada, RTRIM(ISNULL(cuecon, '')) AS CuentaContable
              FROM dbo.bandbftipos WHERE nulo = 0 ORDER BY codtip;
            """;

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: cancellationToken));
            var sucursales = (await grid.ReadAsync<CxpCatalogoItem>()).AsList();
            var monedas = (await grid.ReadAsync<CxpMonedaItem>()).AsList();
            var gastos = (await grid.ReadAsync<CxpCatalogoItem>()).AsList();
            var conceptos = (await grid.ReadAsync<CxpCatalogoItem>()).AsList();
            var retenciones = (await grid.ReadAsync<CxpCatalogoItem>()).AsList();
            var tiposEntrada = (await grid.ReadAsync<CxpCatalogoItem>()).AsList();
            var cuentas = (await grid.ReadAsync<CxpCuentaBancoItem>()).AsList();
            var tipos = (await grid.ReadAsync<CxpTipoMovimientoItem>()).AsList();
            return Result<CxpProcesosContexto>.Success(new CxpProcesosContexto(
                sucursales, monedas, gastos, conceptos, retenciones, tiposEntrada, cuentas, tipos));
        });
    }

    public async Task<Result<IReadOnlyList<CxpCuentaContableItem>>> SearchAccountsAsync(string? search, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (40) RTRIM(codcue) AS Codigo, RTRIM(descue) AS Descripcion
              FROM dbo.condbfcatalogo
             WHERE nulo = 0 AND tipcue = 2
               AND (@Search IS NULL OR codcue LIKE @Search + '%' OR descue LIKE '%' + @Search + '%')
             ORDER BY codcue;
            """;
        var normalized = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalized?.Length > 60) return Result<IReadOnlyList<CxpCuentaContableItem>>.Failure(CxpProcesosRules.Invalido("La búsqueda es demasiado larga."));
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var rows = await connection.QueryAsync<CxpCuentaContableItem>(new CommandDefinition(sql, new { Search = normalized }, cancellationToken: cancellationToken));
            return Result<IReadOnlyList<CxpCuentaContableItem>>.Success(rows.AsList());
        });
    }

    public async Task<Result<CxpSuplidorResumen>> GetSupplierAsync(int supplierId, int currency, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT s.codsup AS Codigo, RTRIM(s.nomsup) AS Nombre, RTRIM(ISNULL(s.rncsup, '')) AS Rnc, RTRIM(ISNULL(s.dirsup, '')) AS Direccion,
                   RTRIM(ISNULL(s.telsup, '')) AS Telefono, RTRIM(ISNULL(s.cuecon, '')) AS CuentaContable, RTRIM(ISNULL(s.cuegas, '')) AS CuentaGasto,
                   ISNULL(s.codgas, 0) AS Gasto,
                   CAST(ISNULL((SELECT SUM(r.balreg) FROM dbo.cxpdbfregistros AS r WHERE r.codsup = s.codsup AND r.nulo = 0 AND r.moneda = @Moneda), 0) AS decimal(18, 2)) AS Balance,
                   CAST(ISNULL((SELECT SUM(e.balreg) FROM dbo.cxpdbfegresos AS e WHERE e.codsup = s.codsup AND e.nulo = 0 AND e.tipreg = 1 AND e.balreg > 0 AND e.moneda = @Moneda), 0) AS decimal(18, 2)) AS BalanceAdelantos
              FROM dbo.cxpdbfsuplidor AS s
             WHERE s.codsup = @Codsup;
            """;
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var row = await connection.QuerySingleOrDefaultAsync<CxpSuplidorResumen>(new CommandDefinition(
                sql, new { Codsup = supplierId, Moneda = currency <= 0 ? 1 : currency }, cancellationToken: cancellationToken));
            return row is null
                ? Result<CxpSuplidorResumen>.Failure(Error.NotFound("CxpProcesos.SuplidorNoExiste", "El suplidor no existe."))
                : Result<CxpSuplidorResumen>.Success(row);
        });
    }

    public Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetPendingInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default) =>
        LoadInvoicesAsync(supplierId, currency, soloPendientes: true, cancellationToken);

    public Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetSupplierInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default) =>
        LoadInvoicesAsync(supplierId, currency, soloPendientes: false, cancellationToken);

    private async Task<Result<IReadOnlyList<CxpFacturaPendiente>>> LoadInvoicesAsync(int supplierId, int currency, bool soloPendientes, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (300) RTRIM(numreg) AS Registro, fecreg AS Fecha, fecven AS Vencimiento, RTRIM(ISNULL(refreg, '')) AS Referencia,
                   RTRIM(ISNULL(ncfreg, '')) AS Ncf, CAST(totreg AS decimal(18, 2)) AS Total, CAST(totitb AS decimal(18, 2)) AS Itbis,
                   CAST(balreg AS decimal(18, 2)) AS Balance, ISNULL(moneda, 1) AS Moneda
              FROM dbo.cxpdbfregistros
             WHERE codsup = @Codsup AND nulo = 0 AND ISNULL(moneda, 1) = @Moneda
               AND (@SoloPendientes = 0 OR balreg > 0)
             ORDER BY fecreg, numreg;
            """;
        if (supplierId <= 0) return Result<IReadOnlyList<CxpFacturaPendiente>>.Failure(CxpProcesosRules.Invalido("Seleccione el suplidor."));
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var rows = await connection.QueryAsync<CxpFacturaPendiente>(new CommandDefinition(
                sql, new { Codsup = supplierId, Moneda = currency <= 0 ? 1 : currency, SoloPendientes = soloPendientes ? 1 : 0 }, cancellationToken: cancellationToken));
            return Result<IReadOnlyList<CxpFacturaPendiente>>.Success(rows.AsList());
        });
    }

    public async Task<Result<IReadOnlyList<CxpAdelantoPendiente>>> GetPendingAdvancesAsync(int supplierId, int currency, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT RTRIM(numreg) AS Numero, fecreg AS Fecha, RTRIM(ISNULL(conreg, '')) AS Concepto, CAST(totreg AS decimal(18, 2)) AS Total,
                   CAST(balreg AS decimal(18, 2)) AS Balance, ISNULL(moneda, 1) AS Moneda
              FROM dbo.cxpdbfegresos
             WHERE codsup = @Codsup AND nulo = 0 AND tipreg = 1 AND balreg > 0 AND ISNULL(moneda, 1) = @Moneda
             ORDER BY fecreg, numreg;
            """;
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var rows = await connection.QueryAsync<CxpAdelantoPendiente>(new CommandDefinition(
                sql, new { Codsup = supplierId, Moneda = currency <= 0 ? 1 : currency }, cancellationToken: cancellationToken));
            return Result<IReadOnlyList<CxpAdelantoPendiente>>.Success(rows.AsList());
        });
    }

    public async Task<Result<CxpRegistroDetalle>> GetRecordAsync(string number, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT RTRIM(r.numreg) AS Numero, r.fecreg AS Fecha, r.fecven AS Vencimiento, RTRIM(ISNULL(r.refreg, '')) AS Referencia,
                   r.codsup AS Suplidor, RTRIM(ISNULL(s.nomsup, '')) AS NombreSuplidor, r.codgas AS TipoGasto, r.codcon AS Concepto,
                   RTRIM(ISNULL(r.ncfreg, '')) AS Ncf, CAST(CASE WHEN r.ncfinf = 1 THEN 1 ELSE 0 END AS bit) AS NcfInformal,
                   ISNULL(r.sucursal, 1) AS Sucursal, ISNULL(r.moneda, 1) AS Moneda, CAST(ISNULL(r.tasa, 1) AS decimal(18, 2)) AS Tasa,
                   CAST(r.totreg AS decimal(18, 2)) AS Total, CAST(r.totitb AS decimal(18, 2)) AS Itbis, CAST(r.balreg AS decimal(18, 2)) AS Balance,
                   CAST(ISNULL(r.totretisr, 0) AS decimal(18, 2)) AS RetencionIsr, CAST(ISNULL(r.totretitb, 0) AS decimal(18, 2)) AS RetencionItbis,
                   ISNULL(r.codtipret, 0) AS TipoRetencion, CAST(CASE WHEN r.itbiscosto = 1 THEN 1 ELSE 0 END AS bit) AS ItbisAlCosto,
                   CAST(CASE WHEN r.itbis_proporcionalidad = 1 THEN 1 ELSE 0 END AS bit) AS ItbisProporcionalidad,
                   RTRIM(ISNULL(r.notre1, '')) AS Nota1, RTRIM(ISNULL(r.notre2, '')) AS Nota2, RTRIM(ISNULL(r.notre3, '')) AS Nota3,
                   r.nulo AS Nulo, RTRIM(ISNULL(r.codtra, '')) AS NumeroEntrada,
                   CAST(CASE WHEN r.balreg <> r.totreg THEN 1 ELSE 0 END AS bit) AS TieneAplicaciones,
                   ISNULL(r.servicio_gravado, 0) AS Gravado, ISNULL(r.servicio_exento, 0) AS Exento, ISNULL(r.servicio_isc, 0) AS Isc,
                   ISNULL(r.servicio_otros, 0) AS Otros, ISNULL(r.servicio_propina, 0) AS Propina, ISNULL(r.servicio_itbis, 0) AS Itbis,
                   ISNULL(r.bienes_gravado, 0) AS Gravado, ISNULL(r.bienes_exento, 0) AS Exento, ISNULL(r.bienes_isc, 0) AS Isc,
                   ISNULL(r.bienes_otros, 0) AS Otros, ISNULL(r.bienes_propina, 0) AS Propina, ISNULL(r.bienes_itbis, 0) AS Itbis
              FROM dbo.cxpdbfregistros AS r
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = r.codsup
             WHERE r.numreg = @Numero;
            """;
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var rows = await connection.QueryAsync<RegistroRow, MontosFiscalesInput, MontosFiscalesInput, CxpRegistroDetalle>(
                new CommandDefinition(sql, new { Numero = number.Trim() }, cancellationToken: cancellationToken),
                (row, servicios, bienes) => row.ToDetalle(servicios, bienes),
                splitOn: "Gravado,Gravado");
            var detalle = rows.FirstOrDefault();
            return detalle is null
                ? Result<CxpRegistroDetalle>.Failure(Error.NotFound("CxpProcesos.RegistroNoExiste", "El registro de factura no existe."))
                : Result<CxpRegistroDetalle>.Success(detalle);
        });
    }

    public Task<Result<DocumentoGuardado>> CreateRecordAsync(RegistroFacturaInput input, int user, CancellationToken cancellationToken = default) =>
        SaveRecordAsync(string.Empty, input, user, cancellationToken);

    public Task<Result<DocumentoGuardado>> UpdateRecordAsync(string number, RegistroFacturaInput input, int user, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(number)
            ? Task.FromResult(Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El número de registro a modificar no es válido.")))
            : SaveRecordAsync(number.Trim(), input, user, cancellationToken);

    private async Task<Result<DocumentoGuardado>> SaveRecordAsync(string number, RegistroFacturaInput input, int user, CancellationToken cancellationToken)
    {
        var error = ValidarUsuario(user) ?? CxpProcesosRules.ValidarRegistro(input, Hoy);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var proceso = number.Length == 0 ? "INSERTAR" : "MODIFICAR";

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var suplidor = await connection.QuerySingleOrDefaultAsync<SupplierRow>(new CommandDefinition(
                "SELECT RTRIM(nomsup) AS Nombre, nulo AS Nulo FROM dbo.cxpdbfsuplidor WHERE codsup = @Codsup;",
                new { Codsup = input.Suplidor }, cancellationToken: cancellationToken));
            if (suplidor is null || suplidor.Nulo != 0)
                return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El suplidor no existe o está inactivo."));

            if (proceso == "MODIFICAR")
            {
                var actual = await connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
                    "SELECT nulo FROM dbo.cxpdbfregistros WHERE numreg = @Numero;", new { Numero = number }, cancellationToken: cancellationToken));
                if (actual is null) return Result<DocumentoGuardado>.Failure(Error.NotFound("CxpProcesos.RegistroNoExiste", "El registro de factura no existe."));
                if (actual != 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.RegistroCancelado", "El registro está cancelado y no puede modificarse."));
            }

            if (!input.NcfInformal && !input.NcfPagoExterior)
            {
                // Mejora web documentada: evita registrar dos veces el mismo comprobante del suplidor.
                var duplicado = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                    """
                    SELECT COUNT(1) FROM dbo.cxpdbfregistros
                     WHERE codsup = @Codsup AND nulo = 0 AND RTRIM(ncfreg) = @Ncf AND numreg <> @Numero;
                    """,
                    new { Codsup = input.Suplidor, Ncf = input.Ncf.Trim().ToUpperInvariant(), Numero = number },
                    cancellationToken: cancellationToken));
                if (duplicado > 0)
                    return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.NcfDuplicado", "Ya existe un registro activo con ese NCF para el suplidor."));
            }

            var detalle = CxpProcesosXml.Registro(input, number, proceso, suplidor.Nombre, user);
            var contabilidad = CxpProcesosXml.Contabilidad(input.Asiento, user);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", Xml(detalle), DbType.Xml);
            parameters.Add("Contabilidad_xml", Xml(contabilidad), DbType.Xml);
            var outcome = await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_registros_facturas", parameters, cancellationToken);
            return ToResult(outcome);
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelRecordAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var registro = await connection.QuerySingleOrDefaultAsync<CancelableRow>(new CommandDefinition(
                """
                SELECT nulo AS Nulo, CAST(totreg AS decimal(18, 2)) AS Total, CAST(balreg AS decimal(18, 2)) AS Balance,
                       fecreg AS Fecha, ISNULL(sucursal, 1) AS Sucursal,
                       dbo.fun_gen_obtener_estatus_periodo_contable(fecreg) AS Periodo
                  FROM dbo.cxpdbfregistros WHERE numreg = @Numero;
                """,
                new { Numero = number.Trim() }, cancellationToken: cancellationToken));
            var previa = ValidarCancelable(registro, "registro de factura");
            if (previa is not null) return Result<DocumentoGuardado>.Failure(previa);
            if (registro!.Balance != registro.Total)
                return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.RegistroConAplicaciones", "Esta factura tiene pagos o notas aplicadas; no puede cancelarse."));

            // pa_cxp_registros_cancelacion se llama tal cual (paridad). Defecto heredado documentado en la spec:
            // lee fecha/codtra/balance de cxcdbfregistros (CxC) en vez de cxpdbfregistros.
            var parameters = new DynamicParameters();
            parameters.Add("Numreg", number.Trim(), DbType.String, size: 10);
            parameters.Add("Notcan", CxpProcesosXml.Cut(input.Motivo, 100), DbType.String, size: 100);
            parameters.Add("Feccan", (input.Fecha ?? Hoy).Date, DbType.Date);
            parameters.Add("Usucan", user, DbType.Int32);
            parameters.Add("Sucursal", registro.Sucursal, DbType.Byte);
            var outcome = await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_registros_cancelacion", parameters, cancellationToken);
            return ToResult(outcome);
        });
    }

    public async Task<Result<PagedResult<CxpPagoResumen>>> GetPaymentsAsync(CxpPagoFiltro filter, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(filter.Page, 1);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        const string where = """
            WHERE (@Search IS NULL OR p.numpag LIKE '%' + @Search + '%' OR s.nomsup LIKE '%' + @Search + '%' OR CAST(p.numche AS varchar(20)) LIKE @Search + '%')
              AND (@Suplidor IS NULL OR p.codsup = @Suplidor)
              AND (@Desde IS NULL OR p.fecpag >= @Desde)
              AND (@Hasta IS NULL OR p.fecpag < DATEADD(day, 1, @Hasta))
              AND (@IncluirNulos = 1 OR p.nulo = 0)
            """;
        var sql = $"""
            SELECT RTRIM(p.numpag) AS Numero, p.fecpag AS Fecha, p.codsup AS Suplidor, RTRIM(ISNULL(s.nomsup, '')) AS NombreSuplidor,
                   CAST(p.totpag AS decimal(18, 2)) AS Total, CAST(ISNULL(p.totdes, 0) AS decimal(18, 2)) AS Descuento,
                   CAST(ISNULL(p.totretisr, 0) AS decimal(18, 2)) AS RetencionIsr, CAST(ISNULL(p.totretitb, 0) AS decimal(18, 2)) AS RetencionItbis,
                   CAST(ISNULL(p.totefe, 0) AS decimal(18, 2)) AS Efectivo, CAST(ISNULL(p.totche, 0) AS decimal(18, 2)) AS Cheque,
                   CAST(ISNULL(p.tottra, 0) AS decimal(18, 2)) AS Transferencia, CAST(ISNULL(p.tottar, 0) AS decimal(18, 2)) AS Tarjeta,
                   CAST(ISNULL(p.numche, 0) AS decimal(18, 0)) AS NumeroCheque, ISNULL(p.numreg, 0) AS RegistroBanco,
                   RTRIM(ISNULL(p.codtra, '')) AS NumeroEntrada, RTRIM(ISNULL(m.abrmon, '')) AS Moneda, p.nulo AS Nulo
              FROM dbo.cxpdbfpagos AS p
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
              LEFT JOIN dbo.invdbfmonedas AS m ON m.codmon = p.moneda
            {where}
             ORDER BY p.fecpag DESC, p.numpag DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1) FROM dbo.cxpdbfpagos AS p LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
            {where};
            """;
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
            {
                Search = search,
                filter.Suplidor,
                Desde = filter.Desde?.Date,
                Hasta = filter.Hasta?.Date,
                IncluirNulos = filter.IncluirNulos ? 1 : 0,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken));
            var items = (await grid.ReadAsync<CxpPagoResumen>()).AsList();
            var total = await grid.ReadSingleAsync<int>();
            return Result<PagedResult<CxpPagoResumen>>.Success(new PagedResult<CxpPagoResumen>(
                items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize)));
        });
    }

    public async Task<Result<CxpPagoDetalle>> GetPaymentAsync(string number, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT RTRIM(p.numpag) AS Numero, p.fecpag AS Fecha, p.codsup AS Suplidor, RTRIM(ISNULL(s.nomsup, '')) AS NombreSuplidor,
                   CAST(p.totpag AS decimal(18, 2)) AS Total, CAST(ISNULL(p.totdes, 0) AS decimal(18, 2)) AS Descuento,
                   CAST(ISNULL(p.totretisr, 0) AS decimal(18, 2)) AS RetencionIsr, CAST(ISNULL(p.totretitb, 0) AS decimal(18, 2)) AS RetencionItbis,
                   CAST(ISNULL(p.totefe, 0) AS decimal(18, 2)) AS Efectivo, CAST(ISNULL(p.totche, 0) AS decimal(18, 2)) AS Cheque,
                   CAST(ISNULL(p.tottra, 0) AS decimal(18, 2)) AS Transferencia, CAST(ISNULL(p.tottar, 0) AS decimal(18, 2)) AS Tarjeta,
                   CAST(ISNULL(p.numche, 0) AS decimal(18, 0)) AS NumeroCheque, ISNULL(p.numreg, 0) AS RegistroBanco,
                   RTRIM(ISNULL(p.codtra, '')) AS NumeroEntrada, RTRIM(ISNULL(m.abrmon, '')) AS Moneda, p.nulo AS Nulo,
                   RTRIM(ISNULL(p.notpag, '')) AS Nota, RTRIM(ISNULL(c.numcue, '')) AS Cuenta, RTRIM(ISNULL(b.desban, '')) AS Banco
              FROM dbo.cxpdbfpagos AS p
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
              LEFT JOIN dbo.invdbfmonedas AS m ON m.codmon = p.moneda
              LEFT JOIN dbo.bandbfregistros AS br ON br.numreg = p.numreg AND p.numreg > 0
              LEFT JOIN dbo.bandbfcuentas AS c ON c.codcue = br.codcue
              LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE p.numpag = @Numero;

            SELECT RTRIM(d.numreg) AS Registro, r.fecreg AS Fecha, RTRIM(ISNULL(r.refreg, '')) AS Referencia, RTRIM(ISNULL(r.ncfreg, '')) AS Ncf,
                   CAST(ISNULL(r.totreg, 0) AS decimal(18, 2)) AS TotalFactura, CAST(d.monpag AS decimal(18, 2)) AS Monto,
                   CAST(ISNULL(d.mondes, 0) AS decimal(18, 2)) AS Descuento, CAST(ISNULL(d.monretitb, 0) AS decimal(18, 2)) AS RetencionItbis,
                   CAST(ISNULL(d.monretisr, 0) AS decimal(18, 2)) AS RetencionIsr
              FROM dbo.cxpdbfdetpagos AS d
              LEFT JOIN dbo.cxpdbfregistros AS r ON r.numreg = d.numreg
             WHERE d.numpag = @Numero
             ORDER BY d.numreg;
            """;
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Numero = number.Trim() }, cancellationToken: cancellationToken));
            var header = (await grid.ReadAsync<PagoRow>()).FirstOrDefault();
            var lineas = (await grid.ReadAsync<CxpPagoDetalleLinea>()).AsList();
            return header is null
                ? Result<CxpPagoDetalle>.Failure(Error.NotFound("CxpProcesos.PagoNoExiste", "El pago no existe."))
                : Result<CxpPagoDetalle>.Success(new CxpPagoDetalle(header.ToResumen(), header.Nota, header.Cuenta, header.Banco, lineas));
        });
    }

    public async Task<Result<DocumentoGuardado>> CreatePaymentAsync(PagoFacturasInput input, int user, CancellationToken cancellationToken = default)
    {
        var usuario = ValidarUsuario(user);
        if (usuario is not null) return Result<DocumentoGuardado>.Failure(usuario);

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var lockResource = $"DukeERP:cxp:pago:{input.Suplidor}";
            await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
            try
            {
                var balances = await PendingBalancesAsync(connection, input.Suplidor, input.Moneda, cancellationToken);
                var error = CxpProcesosRules.ValidarPago(input, balances, Hoy);
                if (error is not null) return Result<DocumentoGuardado>.Failure(error);
                var nombre = await SupplierNameAsync(connection, input.Suplidor, cancellationToken);
                if (nombre is null) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El suplidor no existe o está inactivo."));
                var solicitud = await ValidarSolicitudAsync(connection, input.NumeroSolicitud, input.Suplidor, cancellationToken);
                if (solicitud is not null) return Result<DocumentoGuardado>.Failure(solicitud);

                var montoBanco = input.Cheque + input.Transferencia;
                var detalle = CxpProcesosXml.Pago(input, nombre, user);
                var banco = CxpProcesosXml.BancoDocumento(input.Banco, input.Fecha, montoBanco, input.Suplidor, input.Sucursal, input.Tasa, user, input.NumeroSolicitud);
                var contabilidad = CxpProcesosXml.Contabilidad(input.Asiento, user);
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", Xml(detalle), DbType.Xml);
                parameters.Add("Banco_xml", Xml(banco), DbType.Xml);
                parameters.Add("Contabilidad_xml", Xml(contabilidad), DbType.Xml);
                var outcome = await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_pagos", parameters, cancellationToken);
                var result = ToResult(outcome);
                if (!result.IsSuccess || input.Banco is null || input.Cheque <= 0) return result;

                var advertencia = await GuardarConceptosChequeAsync(connection, result.Value!.RegistroBanco, input.Banco.Concepto, input.NumeroSolicitud, input.Fecha, cancellationToken);
                return Result<DocumentoGuardado>.Success(result.Value! with { Advertencia = advertencia });
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
            }
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelPaymentAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var numero = number.Trim();
        var fecha = (input.Fecha ?? Hoy).Date;

        // Sin procedimiento legacy de cancelación de pagos CxP. Evidencia (gendbfauditoria_cancelacion,
        // pagos I000002104 e I000002123): nulo = 1, se restituyen los balances de las facturas y se audita
        // con módulo 3 «PAGOS DE FACTURAS»; el cheque y su entrada contable se cancelan desde Bancos (425).
        return await InTransactionAsync($"DukeERP:cxp:pago:{numero}", async (connection, transaction) =>
        {
            var pago = await connection.QuerySingleOrDefaultAsync<CancelableRow>(new CommandDefinition(
                """
                SELECT nulo AS Nulo, CAST(totpag AS decimal(18, 2)) AS Total, CAST(0 AS decimal(18, 2)) AS Balance, fecpag AS Fecha,
                       ISNULL(sucursal, 1) AS Sucursal, codsup AS Suplidor, ISNULL(moneda, 1) AS Moneda,
                       dbo.fun_gen_obtener_estatus_periodo_contable(fecpag) AS Periodo
                  FROM dbo.cxpdbfpagos WITH (UPDLOCK, ROWLOCK) WHERE numpag = @Numero;
                """, new { Numero = numero }, transaction, cancellationToken: cancellationToken));
            var previa = ValidarCancelable(pago, "pago");
            if (previa is not null) return Result<DocumentoGuardado>.Failure(previa);

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.cxpdbfpagos SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numpag = @Numero;
                UPDATE r SET r.balreg = r.balreg + d.monpag
                  FROM dbo.cxpdbfregistros AS r
                  INNER JOIN dbo.cxpdbfdetpagos AS d ON d.numreg = r.numreg
                 WHERE d.numpag = @Numero;
                """,
                new { Numero = numero, Fecha = fecha, Motivo = CxpProcesosXml.Cut(input.Motivo, 100), Usuario = user },
                transaction, cancellationToken: cancellationToken));
            await ActualizarBalanceSuplidorAsync(connection, transaction, pago!.Suplidor, pago.Moneda, cancellationToken);
            await AuditarAsync(connection, transaction, user, 3, "PAGOS DE FACTURAS", input.Motivo, numero, cancellationToken);
            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(numero));
        }, cancellationToken);
    }

    public async Task<Result<DocumentoGuardado>> CreateAdvanceAsync(PagoAdelantadoInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = ValidarUsuario(user) ?? CxpProcesosRules.ValidarPagoAdelantado(input, Hoy);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var nombre = await SupplierNameAsync(connection, input.Suplidor, cancellationToken);
            if (nombre is null) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El suplidor no existe o está inactivo."));
            var detalle = CxpProcesosXml.PagoAdelantado(input, nombre, user);
            var banco = CxpProcesosXml.BancoDocumento(input.Banco, input.Fecha, input.Cheque + input.Transferencia, input.Suplidor, input.Sucursal, input.Tasa, user, string.Empty);
            var contabilidad = CxpProcesosXml.Contabilidad(input.Asiento, user);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", Xml(detalle), DbType.Xml);
            parameters.Add("Banco_xml", Xml(banco), DbType.Xml);
            parameters.Add("Contabilidad_xml", Xml(contabilidad), DbType.Xml);
            var result = ToResult(await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_pagos_adelantados", parameters, cancellationToken));
            if (!result.IsSuccess || input.Banco is null || input.Cheque <= 0) return result;

            var registro = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                "SELECT numregban FROM dbo.cxpdbfegresos WHERE numreg = @Numero;", new { Numero = result.Value!.Numero }, cancellationToken: cancellationToken));
            var advertencia = await GuardarConceptosChequeAsync(connection, registro, input.Banco.Concepto, string.Empty, input.Fecha, cancellationToken);
            return Result<DocumentoGuardado>.Success(result.Value! with { RegistroBanco = registro, Advertencia = advertencia });
        });
    }

    public async Task<Result<DocumentoGuardado>> ApplyAdvancesAsync(AplicacionAdelantosInput input, int user, CancellationToken cancellationToken = default)
    {
        var usuario = ValidarUsuario(user);
        if (usuario is not null) return Result<DocumentoGuardado>.Failure(usuario);

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var lockResource = $"DukeERP:cxp:pago:{input.Suplidor}";
            await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
            try
            {
                var facturas = await PendingBalancesAsync(connection, input.Suplidor, input.Moneda, cancellationToken);
                var adelantos = (await connection.QueryAsync<(string Numero, decimal Balance)>(new CommandDefinition(
                    """
                    SELECT RTRIM(numreg), CAST(balreg AS decimal(18, 2)) FROM dbo.cxpdbfegresos
                     WHERE codsup = @Codsup AND nulo = 0 AND tipreg = 1 AND balreg > 0 AND ISNULL(moneda, 1) = @Moneda;
                    """, new { Codsup = input.Suplidor, Moneda = input.Moneda }, cancellationToken: cancellationToken)))
                    .ToDictionary(row => row.Numero, row => row.Balance, StringComparer.OrdinalIgnoreCase);
                var error = CxpProcesosRules.ValidarAplicacion(input, facturas, adelantos, Hoy);
                if (error is not null) return Result<DocumentoGuardado>.Failure(error);
                var nombre = await SupplierNameAsync(connection, input.Suplidor, cancellationToken);
                if (nombre is null) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El suplidor no existe o está inactivo."));
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", Xml(CxpProcesosXml.AplicacionAdelantos(input, nombre, user)), DbType.Xml);
                parameters.Add("Contabilidad_xml", Xml(CxpProcesosXml.Contabilidad(input.Asiento, user)), DbType.Xml);
                return ToResult(await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_aplicar_depositos", parameters, cancellationToken));
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
            }
        });
    }

    public async Task<Result<DocumentoGuardado>> CreateNoteAsync(NotaDebCreInput input, int user, CancellationToken cancellationToken = default)
    {
        var usuario = ValidarUsuario(user);
        if (usuario is not null) return Result<DocumentoGuardado>.Failure(usuario);

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var lockResource = $"DukeERP:cxp:pago:{input.Suplidor}";
            await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
            try
            {
                var balances = (await connection.QueryAsync<(string Numero, decimal Balance)>(new CommandDefinition(
                    """
                    SELECT RTRIM(numreg), CAST(balreg AS decimal(18, 2)) FROM dbo.cxpdbfregistros
                     WHERE codsup = @Codsup AND nulo = 0 AND ISNULL(moneda, 1) = @Moneda;
                    """, new { Codsup = input.Suplidor, Moneda = input.Moneda }, cancellationToken: cancellationToken)))
                    .ToDictionary(row => row.Numero, row => row.Balance, StringComparer.OrdinalIgnoreCase);
                var error = CxpProcesosRules.ValidarNota(input, balances, Hoy);
                if (error is not null) return Result<DocumentoGuardado>.Failure(error);
                var nombre = await SupplierNameAsync(connection, input.Suplidor, cancellationToken);
                if (nombre is null) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El suplidor no existe o está inactivo."));

                // pa_cxp_debcre se llama tal cual. Defecto heredado: con moneda 1 sobrescribe cxpdbfsuplidor.balsup
                // con ±Totreg (parte de @balsup = 0) en vez de recalcularlo.
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", Xml(CxpProcesosXml.Nota(input, nombre, user)), DbType.Xml);
                parameters.Add("Contabilidad_xml", Xml(CxpProcesosXml.Contabilidad(input.Asiento, user)), DbType.Xml);
                return ToResult(await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_debcre", parameters, cancellationToken));
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
            }
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelNoteAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var numero = number.Trim();

        // Sin procedimiento CxP: se replica pa_cxc_debcre_cancelacion (nulo = 1, cancela la entrada contable,
        // revierte el efecto sobre balreg y audita).
        return await InTransactionAsync($"DukeERP:cxp:nota:{numero}", async (connection, transaction) =>
        {
            var nota = await connection.QuerySingleOrDefaultAsync<CancelableRow>(new CommandDefinition(
                """
                SELECT nulo AS Nulo, CAST(totreg AS decimal(18, 2)) AS Total, CAST(0 AS decimal(18, 2)) AS Balance, fecreg AS Fecha,
                       ISNULL(sucursal, 1) AS Sucursal, codsup AS Suplidor, ISNULL(moneda, 1) AS Moneda, tipreg AS Tipo,
                       RTRIM(ISNULL(codtra, '')) AS NumeroEntrada,
                       dbo.fun_gen_obtener_estatus_periodo_contable(fecreg) AS Periodo
                  FROM dbo.cxpdbfdebcre WITH (UPDLOCK, ROWLOCK) WHERE numreg = @Numero;
                """, new { Numero = numero }, transaction, cancellationToken: cancellationToken));
            var previa = ValidarCancelable(nota, "nota de débito/crédito");
            if (previa is not null) return Result<DocumentoGuardado>.Failure(previa);

            if (nota!.Tipo == 2)
            {
                var negativos = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                    """
                    SELECT COUNT(1) FROM dbo.cxpdbfregistros AS r INNER JOIN dbo.cxpdbfdetdebcre AS d ON d.numfac = r.numreg
                     WHERE d.numreg = @Numero AND r.balreg - d.monreg < 0;
                    """, new { Numero = numero }, transaction, cancellationToken: cancellationToken));
                if (negativos > 0)
                    return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.NotaAplicada", "Las facturas de esta nota de crédito ya fueron pagadas; no puede cancelarse."));
            }

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.cxpdbfdebcre SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Numero;
                UPDATE r SET r.balreg = CASE WHEN @Tipo = 1 THEN r.balreg + d.monreg ELSE r.balreg - d.monreg END
                  FROM dbo.cxpdbfregistros AS r
                  INNER JOIN dbo.cxpdbfdetdebcre AS d ON d.numfac = r.numreg
                 WHERE d.numreg = @Numero;
                IF @Entrada <> ''
                    UPDATE dbo.condbfregistros SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Entrada;
                """,
                new { Numero = numero, Fecha = (input.Fecha ?? Hoy).Date, Motivo = CxpProcesosXml.Cut(input.Motivo, 100), Usuario = user, nota.Tipo, Entrada = nota.NumeroEntrada },
                transaction, cancellationToken: cancellationToken));
            await ActualizarBalanceSuplidorAsync(connection, transaction, nota.Suplidor, nota.Moneda, cancellationToken);
            await AuditarAsync(connection, transaction, user, 3, "DEBITO/CREDITO CXP", input.Motivo, numero, cancellationToken);
            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(numero));
        }, cancellationToken);
    }

    public Task<Result<DocumentoGuardado>> CreateExpenseAsync(EgresoInput input, int user, CancellationToken cancellationToken = default) =>
        SaveExpenseAsync(string.Empty, input, user, cancellationToken);

    public Task<Result<DocumentoGuardado>> UpdateExpenseAsync(string number, EgresoInput input, int user, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(number)
            ? Task.FromResult(Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El número del egreso a modificar no es válido.")))
            : SaveExpenseAsync(number.Trim(), input, user, cancellationToken);

    private async Task<Result<DocumentoGuardado>> SaveExpenseAsync(string number, EgresoInput input, int user, CancellationToken cancellationToken)
    {
        var error = ValidarUsuario(user) ?? CxpProcesosRules.ValidarEgreso(input, Hoy);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var proceso = number.Length == 0 ? "INSERTAR" : "MODIFICAR";

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var numeroEntrada = string.Empty;
            if (proceso == "MODIFICAR")
            {
                var actual = await connection.QuerySingleOrDefaultAsync<EstadoRow>(new CommandDefinition(
                    "SELECT nulo AS Nulo, ISNULL(tipreg, 0) AS Tipo, RTRIM(ISNULL(codtra, '')) AS Entrada FROM dbo.cxpdbfegresos WHERE numreg = @Numero;",
                    new { Numero = number }, cancellationToken: cancellationToken));
                if (actual is null) return Result<DocumentoGuardado>.Failure(Error.NotFound("CxpProcesos.EgresoNoExiste", "El egreso no existe."));
                if (actual.Nulo != 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.EgresoCancelado", "El egreso está cancelado."));
                if (actual.Tipo != 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.EgresoEsAdelanto", "Los pagos adelantados no se modifican desde recibos de egreso."));
                numeroEntrada = actual.Entrada;
            }

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", Xml(CxpProcesosXml.Egreso(input, proceso, numeroEntrada, user)), DbType.Xml);
            parameters.Add("Contabilidad_xml", Xml(CxpProcesosXml.Contabilidad(input.Asiento, user, numeroEntrada.Length > 0 ? "MODIFICAR" : "INSERTAR", numeroEntrada)), DbType.Xml);
            parameters.Add("Numero_egreso", number, DbType.String, ParameterDirection.InputOutput, size: 10);
            return ToResult(await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_cxp_egresos", parameters, cancellationToken));
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelExpenseAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var numero = number.Trim();

        return await InTransactionAsync($"DukeERP:cxp:egreso:{numero}", async (connection, transaction) =>
        {
            var egreso = await connection.QuerySingleOrDefaultAsync<CancelableRow>(new CommandDefinition(
                """
                SELECT nulo AS Nulo, CAST(totreg AS decimal(18, 2)) AS Total, CAST(ISNULL(balreg, 0) AS decimal(18, 2)) AS Balance, fecreg AS Fecha,
                       ISNULL(sucursal, 1) AS Sucursal, ISNULL(codsup, 0) AS Suplidor, ISNULL(moneda, 1) AS Moneda, ISNULL(tipreg, 0) AS Tipo,
                       RTRIM(ISNULL(codtra, '')) AS NumeroEntrada,
                       dbo.fun_gen_obtener_estatus_periodo_contable(fecreg) AS Periodo
                  FROM dbo.cxpdbfegresos WITH (UPDLOCK, ROWLOCK) WHERE numreg = @Numero;
                """, new { Numero = numero }, transaction, cancellationToken: cancellationToken));
            var previa = ValidarCancelable(egreso, "egreso");
            if (previa is not null) return Result<DocumentoGuardado>.Failure(previa);
            if (egreso!.Tipo == 1 && egreso.Balance != egreso.Total)
                return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.AdelantoAplicado", "El pago adelantado ya fue aplicado a facturas; no puede cancelarse."));

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.cxpdbfegresos SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Numero;
                IF @Entrada <> ''
                    UPDATE dbo.condbfregistros SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Entrada;
                """,
                new { Numero = numero, Fecha = (input.Fecha ?? Hoy).Date, Motivo = CxpProcesosXml.Cut(input.Motivo, 100), Usuario = user, Entrada = egreso.NumeroEntrada },
                transaction, cancellationToken: cancellationToken));
            await AuditarAsync(connection, transaction, user, 3, egreso.Tipo == 1 ? "PAGOS ADELANTADOS" : "RECIBOS DE EGRESOS", input.Motivo, numero, cancellationToken);
            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(numero));
        }, cancellationToken);
    }

    public Task<Result<DocumentoGuardado>> CreateCheckRequestAsync(SolicitudChequeInput input, int user, CancellationToken cancellationToken = default) =>
        SaveCheckRequestAsync(string.Empty, input, user, cancellationToken);

    public Task<Result<DocumentoGuardado>> UpdateCheckRequestAsync(string number, SolicitudChequeInput input, int user, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(number)
            ? Task.FromResult(Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El número de solicitud no es válido.")))
            : SaveCheckRequestAsync(number.Trim(), input, user, cancellationToken);

    private async Task<Result<DocumentoGuardado>> SaveCheckRequestAsync(string number, SolicitudChequeInput input, int user, CancellationToken cancellationToken)
    {
        var usuario = ValidarUsuario(user);
        if (usuario is not null) return Result<DocumentoGuardado>.Failure(usuario);
        var proceso = number.Length == 0 ? "INSERTAR" : "MODIFICAR";

        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var balances = input.Suplidor > 0
                ? await PendingBalancesAsync(connection, input.Suplidor, 1, cancellationToken)
                : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            var error = CxpProcesosRules.ValidarSolicitud(input, balances, Hoy);
            if (error is not null) return Result<DocumentoGuardado>.Failure(error);

            var numeroEntrada = string.Empty;
            var procedimiento = input.Facturas.Count > 0 ? "dbo.pa_ban_solicitud_cheques_cxp" : "dbo.pa_ban_solicitud_cheques_egresos";
            if (proceso == "MODIFICAR")
            {
                var actual = await connection.QuerySingleOrDefaultAsync<EstadoRow>(new CommandDefinition(
                    "SELECT nulo AS Nulo, ISNULL(tipsol, 1) AS Tipo, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque, RTRIM(ISNULL(codtra, '')) AS Entrada FROM dbo.bandbfsolicitud WHERE numsol = @Numero;",
                    new { Numero = number }, cancellationToken: cancellationToken));
                if (actual is null) return Result<DocumentoGuardado>.Failure(Error.NotFound("CxpProcesos.SolicitudNoExiste", "La solicitud de cheque no existe."));
                if (actual.Nulo != 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.SolicitudCancelada", "La solicitud está cancelada."));
                if (actual.Cheque > 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.SolicitudProcesada", "La solicitud ya tiene cheque emitido."));
                numeroEntrada = actual.Entrada;
            }

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", Xml(CxpProcesosXml.Solicitud(input, number, proceso, numeroEntrada, user)), DbType.Xml);
            parameters.Add("Contabilidad_xml", Xml(CxpProcesosXml.Contabilidad(input.Asiento, user)), DbType.Xml);
            return ToResult(await LegacyProcedure.ExecuteAsync(connection, procedimiento, parameters, cancellationToken));
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelCheckRequestAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var numero = number.Trim();

        // Sin procedimiento legacy: se anula la solicitud no utilizada y su pre-codificación (bandbfcodificar).
        return await InTransactionAsync($"DukeERP:ban:solicitud:{numero}", async (connection, transaction) =>
        {
            var solicitud = await connection.QuerySingleOrDefaultAsync<EstadoRow>(new CommandDefinition(
                "SELECT nulo AS Nulo, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque, RTRIM(ISNULL(codtra, '')) AS Entrada FROM dbo.bandbfsolicitud WITH (UPDLOCK, ROWLOCK) WHERE numsol = @Numero;",
                new { Numero = numero }, transaction, cancellationToken: cancellationToken));
            if (solicitud is null) return Result<DocumentoGuardado>.Failure(Error.NotFound("CxpProcesos.SolicitudNoExiste", "La solicitud de cheque no existe."));
            if (solicitud.Nulo != 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.SolicitudCancelada", "La solicitud ya está cancelada."));
            if (solicitud.Cheque > 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("CxpProcesos.SolicitudProcesada", "La solicitud ya tiene cheque emitido; cancele primero el cheque."));

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.bandbfsolicitud SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numsol = @Numero;
                IF @Entrada <> ''
                    UPDATE dbo.bandbfcodificar SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Entrada;
                """,
                new { Numero = numero, Fecha = (input.Fecha ?? Hoy).Date, Motivo = CxpProcesosXml.Cut(input.Motivo, 100), Usuario = user, solicitud.Entrada },
                transaction, cancellationToken: cancellationToken));
            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(numero));
        }, cancellationToken);
    }

    private static Error? ValidarUsuario(int user) =>
        user <= 0 ? Error.Unauthorized("CxpProcesos.Usuario", "No se pudo identificar al usuario.") : null;

    private static Error? ValidarCancelable(CancelableRow? row, string documento)
    {
        if (row is null) return Error.NotFound("CxpProcesos.DocumentoNoExiste", $"El {documento} no existe.");
        if (row.Nulo != 0) return Error.Conflict("CxpProcesos.DocumentoCancelado", $"El {documento} ya está cancelado.");
        if (row.Periodo == 1) return Error.Conflict("CxpProcesos.PeriodoCerrado", "El periodo contable está cerrado, no se puede cancelar.");
        if (row.Periodo == -1) return Error.Conflict("CxpProcesos.PeriodoNoExiste", "El periodo contable del documento no existe.");
        return null;
    }

    private static async Task<IReadOnlyDictionary<string, decimal>> PendingBalancesAsync(DbConnection connection, int supplier, int currency, CancellationToken cancellationToken)
    {
        var rows = await connection.QueryAsync<(string Numero, decimal Balance)>(new CommandDefinition(
            """
            SELECT RTRIM(numreg), CAST(balreg AS decimal(18, 2)) FROM dbo.cxpdbfregistros
             WHERE codsup = @Codsup AND nulo = 0 AND balreg > 0 AND ISNULL(moneda, 1) = @Moneda;
            """, new { Codsup = supplier, Moneda = currency <= 0 ? 1 : currency }, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.Numero, row => row.Balance, StringComparer.OrdinalIgnoreCase);
    }

    private static Task<string?> SupplierNameAsync(DbConnection connection, int supplier, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT RTRIM(nomsup) FROM dbo.cxpdbfsuplidor WHERE codsup = @Codsup AND nulo = 0;",
            new { Codsup = supplier }, cancellationToken: cancellationToken));

    private static async Task<Error?> ValidarSolicitudAsync(DbConnection connection, string numero, int supplier, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(numero)) return null;
        var solicitud = await connection.QuerySingleOrDefaultAsync<EstadoRow>(new CommandDefinition(
            "SELECT nulo AS Nulo, ISNULL(codsup, 0) AS Suplidor, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque FROM dbo.bandbfsolicitud WHERE numsol = @Numero;",
            new { Numero = numero.Trim() }, cancellationToken: cancellationToken));
        if (solicitud is null) return CxpProcesosRules.Invalido("La solicitud de cheque no existe.");
        if (solicitud.Nulo != 0) return CxpProcesosRules.Invalido("La solicitud de cheque está cancelada.");
        if (solicitud.Cheque > 0) return CxpProcesosRules.Invalido("La solicitud de cheque ya fue procesada.");
        if (solicitud.Suplidor != supplier) return CxpProcesosRules.Invalido("La solicitud de cheque pertenece a otro suplidor.");
        return null;
    }

    /// <summary>
    /// bandbfchequesConceptos guarda las líneas de concepto que se imprimen en el cheque (2,290 filas, una por
    /// cheque emitido). El legacy las escribe desde el cliente; no hay procedimiento. Se insertan después del
    /// procedimiento en su propia transacción con bloqueo; si fallan, el cheque queda y se devuelve advertencia.
    /// </summary>
    internal static async Task<string?> GuardarConceptosChequeAsync(
        DbConnection connection,
        int? registroBanco,
        string concepto,
        string numeroSolicitud,
        DateTime fecha,
        CancellationToken cancellationToken)
    {
        if (registroBanco is null or <= 0) return null;
        var lineas = BancoConceptos.Partir(concepto);
        if (lineas.Count == 0) return null;
        try
        {
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:bandbfchequesConceptos:write", cancellationToken);
            await BancoConceptos.InsertarAsync(connection, transaction, registroBanco.Value, lineas, numeroSolicitud, fecha, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        catch (DbException)
        {
            return "El cheque se registró, pero no se pudieron guardar sus conceptos de impresión.";
        }
    }

    private static async Task ActualizarBalanceSuplidorAsync(DbConnection connection, DbTransaction transaction, int supplier, int currency, CancellationToken cancellationToken)
    {
        if (currency != 1 || supplier <= 0) return;
        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE dbo.cxpdbfsuplidor
               SET balsup = ISNULL((SELECT SUM(balreg) FROM dbo.cxpdbfregistros WHERE codsup = @Codsup AND moneda = 1), 0)
             WHERE codsup = @Codsup;
            """, new { Codsup = supplier }, transaction, cancellationToken: cancellationToken));
    }

    internal static Task AuditarAsync(DbConnection connection, DbTransaction transaction, int user, int module, string process, string note, string document, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("idRegistro", 0, DbType.Int32, ParameterDirection.InputOutput);
        parameters.Add("Idusuario", user, DbType.Int32);
        parameters.Add("Idmodulo", module, DbType.Byte);
        parameters.Add("Proceso", process, DbType.String, size: 50);
        parameters.Add("Funcion", "CANCELACION", DbType.String, size: 50);
        parameters.Add("Nota", CxpProcesosXml.Cut(note, 100), DbType.String, size: 100);
        parameters.Add("documento", CxpProcesosXml.Cut(document, 10), DbType.String, size: 10);
        parameters.Add("Codigo", 0, DbType.Int32);
        return connection.ExecuteAsync(new CommandDefinition(
            "dbo.pa_gen_auditoria_cancelacion", parameters, transaction, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
    }

    private async Task<Result<DocumentoGuardado>> InTransactionAsync(
        string lockResource,
        Func<DbConnection, DbTransaction, Task<Result<DocumentoGuardado>>> work,
        CancellationToken cancellationToken)
    {
        return await Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            await SqlApplicationLock.AcquireAsync(connection, transaction, lockResource, cancellationToken);
            var result = await work(connection, transaction);
            if (result.IsSuccess) await transaction.CommitAsync(cancellationToken);
            else await transaction.RollbackAsync(cancellationToken);
            return result;
        });
    }

    internal static async Task<Result<T>> Guard<T>(Func<Task<Result<T>>> action)
    {
        try
        {
            return await action();
        }
        catch (TimeoutException)
        {
            return Result<T>.Failure(Error.Conflict("CxpProcesos.Ocupado", "Otro usuario está procesando este documento. Intente de nuevo."));
        }
        catch (DbException exception) when (exception is not { InnerException: OperationCanceledException })
        {
            return Result<T>.Failure(Error.Failure("CxpProcesos.Sql", LegacyProcedure.NormalizarMensaje(exception.Message)));
        }
    }

    internal static Result<DocumentoGuardado> ToResult(LegacyProcedureOutcome outcome) =>
        outcome.Success
            ? Result<DocumentoGuardado>.Success(new DocumentoGuardado(
                outcome.Retorno,
                NullIfEmpty(LegacyProcedure.Text(outcome.LastRow, "Numero_Entrada")),
                LegacyProcedure.Entero(outcome.LastRow, "Registro_banco")))
            : Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido(outcome.ErrorMessage ?? "El procedimiento no confirmó la operación."));

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    internal static string Xml(XElement element) => element.ToString(SaveOptions.DisableFormatting);

    private sealed class EstadoRow
    {
        public int Nulo { get; init; }
        public int Tipo { get; init; }
        public int Suplidor { get; init; }
        public decimal Cheque { get; init; }
        public string Entrada { get; init; } = string.Empty;
    }

    private sealed class SupplierRow
    {
        public string Nombre { get; init; } = string.Empty;
        public int Nulo { get; init; }
    }

    private sealed class CancelableRow
    {
        public int Nulo { get; init; }
        public decimal Total { get; init; }
        public decimal Balance { get; init; }
        public DateTime Fecha { get; init; }
        public int Sucursal { get; init; }
        public int Suplidor { get; init; }
        public int Moneda { get; init; }
        public int Tipo { get; init; }
        public string NumeroEntrada { get; init; } = string.Empty;
        public short Periodo { get; init; }
    }

    private sealed class PagoRow
    {
        public string Numero { get; init; } = string.Empty;
        public DateTime Fecha { get; init; }
        public int Suplidor { get; init; }
        public string NombreSuplidor { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public decimal Descuento { get; init; }
        public decimal RetencionIsr { get; init; }
        public decimal RetencionItbis { get; init; }
        public decimal Efectivo { get; init; }
        public decimal Cheque { get; init; }
        public decimal Transferencia { get; init; }
        public decimal Tarjeta { get; init; }
        public decimal NumeroCheque { get; init; }
        public int RegistroBanco { get; init; }
        public string NumeroEntrada { get; init; } = string.Empty;
        public string Moneda { get; init; } = string.Empty;
        public int Nulo { get; init; }
        public string Nota { get; init; } = string.Empty;
        public string Cuenta { get; init; } = string.Empty;
        public string Banco { get; init; } = string.Empty;

        public CxpPagoResumen ToResumen() => new(
            Numero, Fecha, Suplidor, NombreSuplidor, Total, Descuento, RetencionIsr, RetencionItbis,
            Efectivo, Cheque, Transferencia, Tarjeta, NumeroCheque, RegistroBanco, NumeroEntrada, Moneda, Nulo);
    }

    private sealed class RegistroRow
    {
        public string Numero { get; init; } = string.Empty;
        public DateTime Fecha { get; init; }
        public DateTime? Vencimiento { get; init; }
        public string Referencia { get; init; } = string.Empty;
        public int Suplidor { get; init; }
        public string NombreSuplidor { get; init; } = string.Empty;
        public int TipoGasto { get; init; }
        public int Concepto { get; init; }
        public string Ncf { get; init; } = string.Empty;
        public bool NcfInformal { get; init; }
        public int Sucursal { get; init; }
        public int Moneda { get; init; }
        public decimal Tasa { get; init; }
        public decimal Total { get; init; }
        public decimal Itbis { get; init; }
        public decimal Balance { get; init; }
        public decimal RetencionIsr { get; init; }
        public decimal RetencionItbis { get; init; }
        public int TipoRetencion { get; init; }
        public bool ItbisAlCosto { get; init; }
        public bool ItbisProporcionalidad { get; init; }
        public string Nota1 { get; init; } = string.Empty;
        public string Nota2 { get; init; } = string.Empty;
        public string Nota3 { get; init; } = string.Empty;
        public int Nulo { get; init; }
        public string NumeroEntrada { get; init; } = string.Empty;
        public bool TieneAplicaciones { get; init; }

        public CxpRegistroDetalle ToDetalle(MontosFiscalesInput servicios, MontosFiscalesInput bienes) => new(
            Numero, Fecha, Vencimiento, Referencia, Suplidor, NombreSuplidor, TipoGasto, Concepto, Ncf, NcfInformal,
            Sucursal, Moneda, Tasa, Total, Itbis, Balance, RetencionIsr, RetencionItbis, TipoRetencion,
            ItbisAlCosto, ItbisProporcionalidad, servicios, bienes, Nota1, Nota2, Nota3, Nulo, NumeroEntrada, TieneAplicaciones);
    }
}
