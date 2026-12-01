using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.CxpProcesos;
using Fila = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace DukeERP.Infrastructure.Modules.CxpReportes;

/// <summary>
/// Reportes de CxP (119, 73, 74, 75, 76, egresos) y Bancos (429, 451, 452). Columnas, agrupaciones y totales
/// según los FRX de C:\Sistema_SPS\Reports\PorPagar y \Bancos; las filas anuladas se muestran pero no suman.
/// </summary>
public sealed partial class CxpBancosReports(ISqlConnectionFactory connectionFactory, TimeProvider? timeProvider = null) : ICxpBancosReports
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    // cxprepsuplidores001: Código, Nombre, Dirección, Teléfono.
    private static readonly ReporteColumna[] ColumnasSuplidoresListado =
    [
        new("codigo", "Código", "entero"), new("nombre", "Nombre"), new("direccion", "Dirección"), new("telefono", "Teléfono"),
    ];

    // cxprepsuplidores002 «Listado de suplidores y datos generales»: añade RNC y gasto.
    private static readonly ReporteColumna[] ColumnasSuplidores =
    [
        new("codigo", "Código", "entero"), new("nombre", "Nombre"), new("direccion", "Dirección"), new("telefono", "Teléfono"),
        new("rnc", "RNC"), new("gasto", "Gasto", "entero"),
    ];

    // cxprepsuplidores003 «Plantilla de suplidores»: ficha con RNC, dirección + ciudad, teléfonos, condición, balance, tipo y representante.
    private static readonly ReporteColumna[] ColumnasSuplidoresPlantilla =
    [
        new("codigo", "Código", "entero"), new("nombre", "Nombre"), new("rnc", "RNC"), new("direccion", "Dirección"), new("telefono", "Tel."),
        new("celular", "Cel."), new("fax", "Fax"), new("condicion", "Cond."), new("balance", "Bal.", "moneda", true), new("tipo", "Tipo"),
        new("representante", "Represent."),
    ];

    public async Task<Result<ReporteTabular>> SuppliersAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, false);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var modo = (filtro.Modo ?? "datos").ToLowerInvariant();
        // Compatibilidad: antes «modo» llevaba el orden (codigo/nombre).
        var porNombre = string.Equals(filtro.Orden, "nombre", StringComparison.OrdinalIgnoreCase) || modo == "nombre";
        var orden = porNombre ? "s.nomsup" : "s.codsup";
        var sql = $"""
            SELECT s.codsup AS codigo, RTRIM(s.nomsup) AS nombre, RTRIM(ISNULL(s.dirsup, '')) AS direccion, RTRIM(ISNULL(s.telsup, '')) AS telefono,
                   RTRIM(ISNULL(s.rncsup, '')) AS rnc, ISNULL(s.codgas, 0) AS gasto, RTRIM(ISNULL(t.destip, '')) AS tipo,
                   RTRIM(ISNULL(s.celsup, '')) AS celular, RTRIM(ISNULL(s.faxsup, '')) AS fax, RTRIM(ISNULL(s.repsup, '')) AS representante,
                   RTRIM(ISNULL(c.descon, '')) AS condicion, RTRIM(ISNULL(ci.desciu, '')) AS ciudad,
                   CAST(ISNULL(s.balsup, 0) AS decimal(18, 2)) AS balance
              FROM dbo.cxpdbfsuplidor AS s
              LEFT JOIN dbo.cxpdbftipos AS t ON t.codtip = s.codtip
              LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS c ON c.CodCon = s.codcon
              LEFT JOIN Duke_Comun.dbo.cxcdbfciudades AS ci ON ci.codciu = s.codciu
             WHERE (@TipoSuplidor IS NULL OR s.codtip = @TipoSuplidor)
               AND (@Search IS NULL OR s.nomsup LIKE '%' + @Search + '%' OR s.rncsup LIKE '%' + @Search + '%')
               AND (@IncluirNulos = 1 OR s.nulo = 0)
             ORDER BY {orden};
            """;
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            var (columnas, titulo, formato) = modo switch
            {
                "listado" => (ColumnasSuplidoresListado, "Listado de suplidores", "cxprepsuplidores001"),
                "plantilla" => (ColumnasSuplidoresPlantilla, "Plantilla de suplidores", "cxprepsuplidores003"),
                _ => (ColumnasSuplidores, "Listado de suplidores y datos generales", "cxprepsuplidores002"),
            };
            if (modo == "plantilla")
            {
                // alltrim(Dirsup) + ', ' + alltrim(desciu)
                filas = filas.Select(f => (Fila)new Dictionary<string, object?>(f, StringComparer.Ordinal)
                {
                    ["direccion"] = string.Join(", ", new[] { Texto(f, "direccion"), Texto(f, "ciudad") }.Where(t => t.Length > 0)),
                }).ToList();
            }

            var grupo = ReporteBuilder.Grupo(string.Empty, string.Empty, filas, columnas);
            return ReporteBuilder.Crear("119", titulo, $"Cantidad de suplidores: {filas.Count}", columnas, [grupo]) with { Formato = formato };
        });
    }

    private static readonly ReporteColumna[] ColumnasRegistros =
    [
        new("documento", "Documento"), new("fecha", "Fecha", "fecha"), new("referencia", "Referencia"), new("suplidor", "Suplidor"),
        new("ncf", "NCF"), new("gasto", "Gasto", "entero"), new("monto", "Monto", "moneda", true), new("itbis", "ITBIS", "moneda", true),
        new("neto", "Neto", "moneda", true), new("retencionItbis", "Itbis reten.", "moneda", true), new("retencionIsr", "Isr reten.", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> InvoiceRecordsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        const string sql = """
            SELECT RTRIM(r.numreg) AS documento, r.fecreg AS fecha, RTRIM(ISNULL(r.refreg, '')) AS referencia, r.codsup AS suplidorCodigo,
                   RTRIM(ISNULL(s.nomsup, '')) AS suplidor, RTRIM(ISNULL(r.ncfreg, '')) AS ncf, r.codgas AS gasto, RTRIM(ISNULL(g.desgas, '')) AS gastoDescripcion,
                   CAST(r.totreg - r.totitb AS decimal(18, 2)) AS monto, CAST(r.totitb AS decimal(18, 2)) AS itbis, CAST(r.totreg AS decimal(18, 2)) AS neto,
                   CAST(ISNULL(r.totretitb, 0) AS decimal(18, 2)) AS retencionItbis, CAST(ISNULL(r.totretisr, 0) AS decimal(18, 2)) AS retencionIsr, r.nulo AS nulo
              FROM dbo.cxpdbfregistros AS r
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = r.codsup
              LEFT JOIN dbo.cxpdbfgastos AS g ON g.codgas = r.codgas
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta)
               AND (@Suplidor IS NULL OR r.codsup = @Suplidor)
               AND (@Gasto IS NULL OR r.codgas = @Gasto)
               AND ISNULL(r.moneda, 1) = @Moneda
               AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.fecreg, r.numreg;
            """;
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            var grupos = string.Equals(filtro.Modo, "suplidor", StringComparison.OrdinalIgnoreCase)
                ? ReporteBuilder.Agrupar(filas, f => Texto(f, "suplidorCodigo"), f => $"[{Texto(f, "suplidorCodigo")}] {Texto(f, "suplidor")}", _ => string.Empty, ColumnasRegistros)
                : [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasRegistros)];
            // «TOTALES POR TIPO DE GASTO» del FRX CXPREPREGISTROS001 (monto e ITBIS por codgas, sin nulos).
            // cxprepregistros001_02 es el mismo diseño con la columna Referencia, que aquí se incluye siempre.
            var resumen = ReportesFrx.TotalesPorGasto(filas, ColumnasRegistros);
            return ReporteBuilder.Crear("73", "Listado de registro de facturas", ReporteBuilder.Rango(filtro), ColumnasRegistros, grupos, resumen)
                with { Formato = "cxprepregistros001_02" };
        });
    }

    // cxprepcxp001 / cxprepbalancefecha002: detalle por suplidor (Días = corte − fecha; Días venc. = corte − vencimiento).
    private static readonly ReporteColumna[] ColumnasPendientes =
    [
        new("documento", "Documento"), new("fecha", "Fecha", "fecha"), new("referencia", "Referencia"), new("ncf", "NCF"),
        new("vence", "Vence", "fecha"), new("dias", "Días", "entero"), new("diasVencidos", "Días venc.", "entero"), new("monto", "Monto", "moneda"),
        new("balance", "Balance", "moneda", true),
    ];

    // cxprepantigueda002 «Estado de cuentas»: Documento, Referencia, Fecha, Fecha venc., NCF, Monto y Balance con total general de ambos.
    private static readonly ReporteColumna[] ColumnasPendientesEstado =
    [
        new("documento", "Documento"), new("referencia", "Referencia"), new("fecha", "Fecha", "fecha"), new("vence", "Fecha venc.", "fecha"),
        new("ncf", "NCF"), new("monto", "Monto", "moneda", true), new("balance", "Balance", "moneda", true),
    ];

    // cxprepcxp003 / cxprepcxp004 / cxprepbalancefecha001: resumida por suplidor.
    private static readonly ReporteColumna[] ColumnasPendientesResumen =
    [
        new("codigo", "Código", "entero"), new("suplidor", "Suplidor"), new("telefono", "Teléfono"), new("facturas", "Facturas", "entero", true),
        new("balance", "Balance", "moneda", true),
    ];

    // cxprepcxp002 / cxprepbalancefecha003 / cxprepantigueda001: antigüedad por suplidor.
    private static readonly ReporteColumna[] ColumnasAntiguedad =
    [
        new("codigo", "Código", "entero"), new("suplidor", "Suplidor"), new("telefono", "Teléfono"), new("de1a15", "1 a 15", "moneda", true),
        new("de16a30", "16 a 30", "moneda", true), new("de31a45", "31 a 45", "moneda", true), new("de46a60", "46 a 60", "moneda", true),
        new("de61a90", "61 a 90", "moneda", true), new("mas90", "Más de 90", "moneda", true), new("balance", "Balance", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> PendingAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, false);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var corte = (filtro.Hasta ?? _time.GetLocalNow().DateTime).Date;
        var modo = (filtro.Modo ?? "detalle").ToLowerInvariant();

        return await Run(async connection =>
        {
            var facturas = await CargarPendientesAsync(connection, filtro, corte, cancellationToken);
            // Los FRX cxprepcxp00x imprimen «Desde … Hasta …»: la fecha inicial (opcional) limita la fecha de la factura.
            var subtitulo = filtro.Desde is { } desde ? $"Desde {desde:dd/MM/yyyy} Hasta {corte:dd/MM/yyyy}" : $"Al {corte:dd/MM/yyyy}";
            if (modo == "resumen")
            {
                var filas = facturas.GroupBy(f => Texto(f, "codigo")).Select(g => (Fila)new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = g.First()["codigo"],
                    ["suplidor"] = g.First()["suplidor"],
                    ["telefono"] = g.First()["telefono"],
                    ["facturas"] = g.Count(),
                    ["balance"] = CxpProcesosRules.Redondear(g.Sum(f => ReporteBuilder.Numero(f, "balance"))),
                }).ToList();
                return ReporteBuilder.Crear("74", "Cuentas por pagar resumida por suplidor", subtitulo, ColumnasPendientesResumen,
                    [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasPendientesResumen)]) with { Formato = "cxprepcxp003" };
            }

            if (modo == "antiguedad")
            {
                var filas = facturas.GroupBy(f => Texto(f, "codigo")).Select(g =>
                {
                    var fila = new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        ["codigo"] = g.First()["codigo"], ["suplidor"] = g.First()["suplidor"], ["telefono"] = g.First()["telefono"],
                        ["de1a15"] = 0m, ["de16a30"] = 0m, ["de31a45"] = 0m, ["de46a60"] = 0m, ["de61a90"] = 0m, ["mas90"] = 0m,
                    };
                    foreach (var factura in g)
                    {
                        var tramo = ReporteBuilder.Tramo(Convert.ToInt32(factura["diasTramo"], CultureInfo.InvariantCulture));
                        fila[tramo] = (decimal)fila[tramo]! + ReporteBuilder.Numero(factura, "balance");
                    }

                    fila["balance"] = CxpProcesosRules.Redondear(g.Sum(f => ReporteBuilder.Numero(f, "balance")));
                    return (Fila)fila;
                }).ToList();
                var reporte = ReporteBuilder.Crear("74", "Listado de antigüedad de saldos", subtitulo, ColumnasAntiguedad,
                    [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasAntiguedad)]);
                // Fila de porcentajes por tramo de cxprepantigueda001.
                return reporte with { Formato = "cxprepcxp002", Pie = ReportesFrx.PorcentajesAntiguedad(reporte.Totales) };
            }

            if (modo == "estado")
            {
                var gruposEstado = ReporteBuilder.Agrupar(facturas.OrderBy(f => ReporteBuilder.Numero(f, "codigo")).ToList(), f => Texto(f, "codigo"),
                    f => $"{Texto(f, "suplidor")} [{Texto(f, "codigo")}]", f => Texto(f, "telefono"), ColumnasPendientesEstado);
                return ReporteBuilder.Crear("74", "Estado de cuentas", subtitulo, ColumnasPendientesEstado, gruposEstado) with { Formato = "cxprepantigueda002" };
            }

            var grupos = ReporteBuilder.Agrupar(facturas, f => Texto(f, "codigo"), f => $"[{Texto(f, "codigo")}] {Texto(f, "suplidor")}", f => Texto(f, "telefono"), ColumnasPendientes);
            return ReporteBuilder.Crear("74", "Listado de cuentas por pagar", subtitulo, ColumnasPendientes, grupos) with { Formato = "cxprepcxp001" };
        });
    }

    /// <summary>
    /// Facturas con balance a la fecha de corte. pro_cxp_balance_Fecha (balance a una fecha) se usa tal cual: reconstruye
    /// el balance de cada factura restando pagos, notas y aplicaciones de adelantos hasta la fecha (solo lectura, tabla #temporal).
    /// </summary>
    private static async Task<List<Fila>> CargarPendientesAsync(DbConnection connection, ReporteFiltro filtro, DateTime corte, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("AlaFecha", corte, DbType.DateTime);
        parameters.Add("CodigoSuplidor", filtro.Suplidor, DbType.Int32);
        parameters.Add("orden", null, DbType.Int32);
        parameters.Add("Codtip", filtro.TipoSuplidor, DbType.Int32);
        parameters.Add("Moneda", filtro.Moneda ?? 1, DbType.Int32);
        var origen = await connection.QueryAsync(new CommandDefinition(
            "dbo.pro_cxp_balance_Fecha", parameters, commandType: CommandType.StoredProcedure, commandTimeout: 120, cancellationToken: cancellationToken));
        var desde = filtro.Desde?.Date;
        return origen
            .Select(row => (IDictionary<string, object?>)row)
            .Where(row => Convert.ToDecimal(row["Balance"] ?? 0m, CultureInfo.InvariantCulture) > 0)
            .Select(row =>
            {
                var fecha = row["fecreg"] as DateTime?;
                var vence = row["fecven"] as DateTime?;
                var dias = Convert.ToInt32(row["dias"] ?? 0, CultureInfo.InvariantCulture);
                return (Fila)new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = Convert.ToInt32(row["codsup"], CultureInfo.InvariantCulture),
                    ["suplidor"] = (row["nomsup"] as string)?.Trim() ?? string.Empty,
                    ["telefono"] = (row["telsup"] as string)?.Trim() ?? string.Empty,
                    ["documento"] = (row["numreg"] as string)?.Trim() ?? string.Empty,
                    ["fecha"] = fecha,
                    ["referencia"] = (row["refreg"] as string)?.Trim() ?? string.Empty,
                    ["ncf"] = (row["ncfreg"] as string)?.Trim() ?? string.Empty,
                    ["vence"] = vence is { Year: > 1900 } ? vence : null,
                    ["diasVencidos"] = vence is { Year: > 1900 } v ? Math.Max(0, (corte - v.Date).Days) : 0,
                    // IIf(Dias>0, Dias, 0) de los FRX; los tramos usan el valor original (DATEDIFF(day, fecreg, @AlaFecha)).
                    ["dias"] = Math.Max(0, dias),
                    ["diasTramo"] = dias,
                    ["monto"] = Convert.ToDecimal(row["totreg"] ?? 0m, CultureInfo.InvariantCulture),
                    ["balance"] = Convert.ToDecimal(row["Balance"], CultureInfo.InvariantCulture),
                };
            })
            .Where(f => desde is null || (f["fecha"] is DateTime fecha && fecha.Date >= desde))
            .OrderBy(f => Texto(f, "suplidor"))
            .ThenBy(f => f["fecha"] as DateTime?)
            .ToList();
    }

    private static readonly ReporteColumna[] ColumnasEstado =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("tipo", "Tipo"), new("referencia", "Referencia"),
        new("debito", "Débito", "moneda", true), new("credito", "Crédito", "moneda", true), new("pendiente", "Pendiente", "moneda", true),
        new("acumulado", "Acumulado", "moneda"),
    ];

    public async Task<Result<ReporteTabular>> StatementAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        if (filtro.Suplidor is null or <= 0) return Result<ReporteTabular>.Failure(CxpProcesosRules.Invalido("Seleccione el suplidor."));
        // Estado de cuenta (cxprepestado001): facturas y notas de crédito suman (crédito); pagos, notas de débito y
        // aplicaciones de adelantos restan (débito). Balance anterior = movimientos previos a la fecha inicial.
        const string sql = """
            SELECT u.fecha, u.documento, u.tipo, u.referencia, u.debito, u.credito, u.pendiente, u.orden
              INTO #mov
              FROM (
                SELECT r.fecreg AS fecha, RTRIM(r.numreg) AS documento, 'FACTURA' AS tipo, RTRIM(ISNULL(r.refreg, '')) AS referencia,
                       CAST(0 AS decimal(18, 2)) AS debito, CAST(r.totreg AS decimal(18, 2)) AS credito, CAST(r.balreg AS decimal(18, 2)) AS pendiente, 1 AS orden
                  FROM dbo.cxpdbfregistros AS r WHERE r.codsup = @Suplidor AND r.nulo = 0 AND ISNULL(r.moneda, 1) = @Moneda
                UNION ALL
                SELECT p.fecpag, RTRIM(p.numpag), 'PAGO', CASE WHEN ISNULL(p.numche, 0) > 0 THEN 'CK ' + CAST(CAST(p.numche AS decimal(18, 0)) AS varchar(20)) ELSE RTRIM(ISNULL(p.notpag, '')) END,
                       CAST(p.totpag + ISNULL(p.totdes, 0) + ISNULL(p.totretisr, 0) + ISNULL(p.totretitb, 0) AS decimal(18, 2)), 0, 0, 2
                  FROM dbo.cxpdbfpagos AS p WHERE p.codsup = @Suplidor AND p.nulo = 0 AND ISNULL(p.moneda, 1) = @Moneda
                UNION ALL
                SELECT d.fecreg, RTRIM(d.numreg), CASE WHEN d.tipreg = 1 THEN 'NOTA DE DEBITO' ELSE 'NOTA DE CREDITO' END, RTRIM(ISNULL(d.refreg, '')),
                       CASE WHEN d.tipreg = 1 THEN CAST(d.totreg AS decimal(18, 2)) ELSE 0 END, CASE WHEN d.tipreg = 1 THEN 0 ELSE CAST(d.totreg AS decimal(18, 2)) END, 0, 3
                  FROM dbo.cxpdbfdebcre AS d WHERE d.codsup = @Suplidor AND d.nulo = 0 AND ISNULL(d.moneda, 1) = @Moneda
                UNION ALL
                SELECT a.fecpag, RTRIM(a.numpag), 'APLICACION ADELANTO', RTRIM(ISNULL(a.refpag, '')), CAST(a.totpag AS decimal(18, 2)), 0, 0, 4
                  FROM dbo.cxpdbfpagos_depositos AS a WHERE a.codsup = @Suplidor AND a.nulo = 0 AND ISNULL(a.moneda, 1) = @Moneda
              ) AS u;
            -- Tabla temporal (no CTE): el CTE solo es visible en la primera sentencia y las dos consultas lo usan.
            SELECT CAST(ISNULL(SUM(credito - debito), 0) AS decimal(18, 2)) FROM #mov WHERE fecha < @Desde;
            SELECT fecha, documento, tipo, referencia, debito, credito, pendiente FROM #mov
             WHERE fecha >= @Desde AND fecha < DATEADD(day, 1, @Hasta)
             ORDER BY fecha, orden, documento;
            SELECT RTRIM(nomsup) AS nombre, RTRIM(ISNULL(telsup, '')) AS telefono FROM dbo.cxpdbfsuplidor WHERE codsup = @Suplidor;
            """;
        return await Run(async connection =>
        {
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, Parametros(filtro), commandTimeout: 120, cancellationToken: cancellationToken));
            var anterior = await grid.ReadSingleAsync<decimal>();
            var movimientos = (await grid.ReadAsync()).Select(Normalizar).ToList();
            var suplidor = (await grid.ReadAsync()).Select(Normalizar).FirstOrDefault();
            var acumulado = anterior;
            var filas = new List<Fila>
            {
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["tipo"] = "BALANCE ANTERIOR", ["acumulado"] = anterior },
            };
            foreach (var movimiento in movimientos)
            {
                acumulado += ReporteBuilder.Numero(movimiento, "credito") - ReporteBuilder.Numero(movimiento, "debito");
                var fila = new Dictionary<string, object?>(movimiento, StringComparer.Ordinal) { ["acumulado"] = CxpProcesosRules.Redondear(acumulado) };
                filas.Add(fila);
            }

            var titulo = suplidor is null ? $"[{filtro.Suplidor}]" : $"[{filtro.Suplidor}] {Texto(suplidor, "nombre")}";
            // Pie de cxprepestado001: Bal. Anterior, Más Créditos, Menos Débitos y Balance.
            var pie = ReportesFrx.PieEstadoCuenta(anterior, movimientos.Sum(m => ReporteBuilder.Numero(m, "credito")), movimientos.Sum(m => ReporteBuilder.Numero(m, "debito")));
            var grupo = ReporteBuilder.Grupo(titulo, $"Tel. {(suplidor is null ? string.Empty : Texto(suplidor, "telefono"))} · Bal. anterior: {anterior:N2}", filas, ColumnasEstado) with { Pie = pie };
            return ReporteBuilder.Crear("74", "Estado de cuentas", ReporteBuilder.Rango(filtro), ColumnasEstado, [grupo]) with { Formato = "cxprepestado001" };
        });
    }

    private static readonly ReporteColumna[] ColumnasPagos =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("suplidor", "Suplidor"), new("cheque", "CK/Transf."),
        new("importe", "Importe", "moneda", true), new("retencionIsr", "ISR", "moneda", true), new("retencionItbis", "ITBIS", "moneda", true),
        new("descuento", "Descuento", "moneda", true), new("neto", "Neto", "moneda", true),
    ];

    private static readonly ReporteColumna[] ColumnasPagosDetalle =
    [
        new("documento", "Documento"), new("fecha", "Fecha", "fecha"), new("ncf", "NCF"), new("importe", "Importe", "moneda", true),
        new("retencionIsr", "ISR", "moneda", true), new("retencionItbis", "ITBIS", "moneda", true), new("descuento", "Descuento", "moneda", true),
        new("neto", "Neto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> PaymentsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var modo = (filtro.Modo ?? "listado").ToLowerInvariant();
        const string encabezados = """
            SELECT p.fecpag AS fecha, RTRIM(p.numpag) AS documento, p.codsup AS suplidorCodigo, RTRIM(ISNULL(s.nomsup, '')) AS suplidor,
                   RTRIM(ISNULL(s.rncsup, '')) AS rnc, RTRIM(ISNULL(s.dirsup, '')) + '  Tel. ' + RTRIM(ISNULL(s.telsup, '')) AS contacto,
                   CASE WHEN ISNULL(p.numche, 0) > 0 THEN CAST(CAST(p.numche AS decimal(18, 0)) AS varchar(20)) ELSE '' END AS cheque,
                   CAST(p.totpag + ISNULL(p.totdes, 0) + ISNULL(p.totretisr, 0) + ISNULL(p.totretitb, 0) AS decimal(18, 2)) AS importe,
                   CAST(ISNULL(p.totretisr, 0) AS decimal(18, 2)) AS retencionIsr, CAST(ISNULL(p.totretitb, 0) AS decimal(18, 2)) AS retencionItbis,
                   CAST(ISNULL(p.totdes, 0) AS decimal(18, 2)) AS descuento, CAST(p.totpag AS decimal(18, 2)) AS neto, p.nulo AS nulo
              FROM dbo.cxpdbfpagos AS p
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
             WHERE p.fecpag >= @Desde AND p.fecpag < DATEADD(day, 1, @Hasta)
               AND (@Suplidor IS NULL OR p.codsup = @Suplidor)
               AND ISNULL(p.moneda, 1) = @Moneda
               AND (@IncluirNulos = 1 OR p.nulo = 0)
             ORDER BY p.fecpag, p.numpag;
            """;
        const string detalle = """
            SELECT RTRIM(p.numpag) AS pago, p.fecpag AS fechaPago, p.codsup AS suplidorCodigo, RTRIM(ISNULL(s.nomsup, '')) AS suplidor,
                   CAST(ISNULL(p.numche, 0) AS decimal(18, 0)) AS cheque, RTRIM(ISNULL(p.notpag, '')) AS nota,
                   CAST(ISNULL(p.totche, 0) + ISNULL(p.tottra, 0) AS decimal(18, 2)) AS bancario, CAST(ISNULL(p.totefe, 0) AS decimal(18, 2)) AS efectivo,
                   RTRIM(ISNULL(c.numcue, '')) AS cuentaBanco, RTRIM(ISNULL(b.desban, '')) AS banco,
                   RTRIM(d.numreg) AS documento, r.fecreg AS fecha, RTRIM(ISNULL(r.ncfreg, '')) AS ncf,
                   CAST(d.monpag AS decimal(18, 2)) AS importe, CAST(ISNULL(d.monretisr, 0) AS decimal(18, 2)) AS retencionIsr,
                   CAST(ISNULL(d.monretitb, 0) AS decimal(18, 2)) AS retencionItbis, CAST(ISNULL(d.mondes, 0) AS decimal(18, 2)) AS descuento,
                   CAST(d.monpag - ISNULL(d.mondes, 0) - ISNULL(d.monretisr, 0) - ISNULL(d.monretitb, 0) AS decimal(18, 2)) AS neto, p.nulo AS nulo
              FROM dbo.cxpdbfpagos AS p
              INNER JOIN dbo.cxpdbfdetpagos AS d ON d.numpag = p.numpag
              LEFT JOIN dbo.cxpdbfregistros AS r ON r.numreg = d.numreg
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
              LEFT JOIN dbo.bandbfregistros AS br ON br.numreg = p.numreg AND ISNULL(p.numreg, 0) > 0
              LEFT JOIN dbo.bandbfcuentas AS c ON c.codcue = br.codcue
              LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE p.fecpag >= @Desde AND p.fecpag < DATEADD(day, 1, @Hasta)
               AND (@Suplidor IS NULL OR p.codsup = @Suplidor)
               AND ISNULL(p.moneda, 1) = @Moneda
               AND (@IncluirNulos = 1 OR p.nulo = 0)
             ORDER BY p.fecpag, p.numpag, d.numreg;
            """;
        return await Run(async connection =>
        {
            if (modo == "detallado")
            {
                var lineas = await Rows(connection, detalle, Parametros(filtro), cancellationToken);
                var grupos = ReporteBuilder.Agrupar(lineas, f => Texto(f, "pago"),
                    f => $"Pago No: {Texto(f, "pago")} · Fecha: {Fecha(f, "fechaPago")} · [{Texto(f, "suplidorCodigo")}] {Texto(f, "suplidor")}",
                    FormaPagoDetalle,
                    ColumnasPagosDetalle);
                return ReporteBuilder.Crear("75", "Listado de pagos de facturas detallados", ReporteBuilder.Rango(filtro), ColumnasPagosDetalle, grupos)
                    with { Formato = "cxpreppagos002" };
            }

            var filas = await Rows(connection, encabezados, Parametros(filtro), cancellationToken);
            if (modo == "suplidor")
            {
                var grupos = ReporteBuilder.Agrupar(filas.OrderBy(f => Texto(f, "suplidor")).ToList(), f => Texto(f, "suplidorCodigo"),
                    f => $"[{Texto(f, "suplidorCodigo")}] {Texto(f, "suplidor")}   RNC: {Texto(f, "rnc")}", f => Texto(f, "contacto"), ColumnasPagos);
                return ReporteBuilder.Crear("75", "Listado de pagos de facturas por suplidor", ReporteBuilder.Rango(filtro), ColumnasPagos, grupos)
                    with { Formato = "cxpreppagos003" };
            }

            return ReporteBuilder.Crear("75", "Listado de pagos de facturas", ReporteBuilder.Rango(filtro), ColumnasPagos,
                [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasPagos)]) with { Formato = "cxpreppagos001" };
        });
    }

    /// <summary>
    /// Encabezado de pago de cxpreppagos002: «Con Cheque No: … Cta No: … Banco: …» cuando totche + tottra > 0 y
    /// «Pago en Efectivo» cuando totefe > 0, seguido de la nota del pago.
    /// </summary>
    private static string FormaPagoDetalle(Fila f)
    {
        var partes = new List<string>();
        if (ReporteBuilder.Numero(f, "bancario") > 0)
        {
            partes.Add($"Con cheque No: {ReporteBuilder.Numero(f, "cheque"):0}");
            if (Texto(f, "cuentaBanco").Length > 0) partes.Add($"Cta No: {Texto(f, "cuentaBanco")}");
            if (Texto(f, "banco").Length > 0) partes.Add($"Banco: {Texto(f, "banco")}");
        }

        if (ReporteBuilder.Numero(f, "efectivo") > 0) partes.Add("Pago en efectivo");
        if (Texto(f, "nota").Length > 0) partes.Add(Texto(f, "nota"));
        return string.Join(" · ", partes);
    }

    private static readonly ReporteColumna[] ColumnasNotas =
    [
        new("documento", "Registro"), new("fecha", "Fecha", "fecha"), new("suplidor", "Suplidor"), new("tipo", "Tipo"), new("ncf", "NCF"),
        new("importe", "Importe", "moneda", true), new("itbis", "Itbis", "moneda", true), new("monto", "Monto", "moneda", true),
    ];

    private static readonly ReporteColumna[] ColumnasNotasDetalle =
    [
        new("documento", "Registro"), new("fecha", "Fecha", "fecha"), new("suplidor", "Suplidor"), new("ncf", "NCF"), new("factura", "Factura"),
        new("modificado", "Modificado"), new("importe", "Importe", "moneda", true), new("itbis", "Itbis", "moneda", true), new("monto", "Monto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> NotesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var detallado = string.Equals(filtro.Modo, "detallado", StringComparison.OrdinalIgnoreCase);
        var sql = detallado
            ? """
              SELECT RTRIM(n.numreg) AS documento, n.fecreg AS fecha, RTRIM(ISNULL(s.nomsup, '')) AS suplidor, RTRIM(ISNULL(n.ncf, '')) AS ncf,
                     RTRIM(d.numfac) AS factura, RTRIM(ISNULL(r.ncfreg, '')) AS modificado, CAST(ISNULL(d.monimp, 0) AS decimal(18, 2)) AS importe,
                     CAST(ISNULL(d.monitb, 0) AS decimal(18, 2)) AS itbis, CAST(d.monreg AS decimal(18, 2)) AS monto, n.nulo AS nulo
                FROM dbo.cxpdbfdebcre AS n
                INNER JOIN dbo.cxpdbfdetdebcre AS d ON d.numreg = n.numreg
                LEFT JOIN dbo.cxpdbfregistros AS r ON r.numreg = d.numfac
                LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = n.codsup
               WHERE n.fecreg >= @Desde AND n.fecreg < DATEADD(day, 1, @Hasta) AND (@Tipo IS NULL OR n.tipreg = @Tipo)
                 AND (@Suplidor IS NULL OR n.codsup = @Suplidor) AND ISNULL(n.moneda, 1) = @Moneda AND (@IncluirNulos = 1 OR n.nulo = 0)
               ORDER BY n.fecreg, n.numreg, d.numfac;
              """
            : """
              SELECT RTRIM(n.numreg) AS documento, n.fecreg AS fecha, RTRIM(ISNULL(s.nomsup, '')) AS suplidor,
                     CASE WHEN n.tipreg = 1 THEN 'DEBITO' ELSE 'CREDITO' END AS tipo, RTRIM(ISNULL(n.ncf, '')) AS ncf,
                     CAST(ISNULL(n.totimp, 0) AS decimal(18, 2)) AS importe, CAST(ISNULL(n.totitb, 0) AS decimal(18, 2)) AS itbis,
                     CAST(n.totreg AS decimal(18, 2)) AS monto, n.nulo AS nulo
                FROM dbo.cxpdbfdebcre AS n
                LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = n.codsup
               WHERE n.fecreg >= @Desde AND n.fecreg < DATEADD(day, 1, @Hasta) AND (@Tipo IS NULL OR n.tipreg = @Tipo)
                 AND (@Suplidor IS NULL OR n.codsup = @Suplidor) AND ISNULL(n.moneda, 1) = @Moneda AND (@IncluirNulos = 1 OR n.nulo = 0)
               ORDER BY n.fecreg, n.numreg;
              """;
        var titulo = filtro.Tipo switch
        {
            1 => "Listado de notas de débito (CxP)",
            2 => "Listado de notas de crédito (CxP)",
            _ => "Listado de notas de débito y crédito (CxP)",
        };
        return await Run(async connection =>
        {
            var columnas = detallado ? ColumnasNotasDetalle : ColumnasNotas;
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            return ReporteBuilder.Crear("76", detallado ? titulo.Replace("Listado", "Listado detallado", StringComparison.Ordinal) : titulo,
                ReporteBuilder.Rango(filtro), columnas, [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, columnas)])
                with { Formato = detallado ? "cxprepdebcre002" : "cxprepdebcre001" };
        });
    }

    // cxprepEGRESOS001: Documento, Fecha, Referencia, A la orden de, Concepto, Total (aquí también el tipo).
    private static readonly ReporteColumna[] ColumnasEgresos =
    [
        new("documento", "Documento"), new("fecha", "Fecha", "fecha"), new("referencia", "Referencia"), new("beneficiario", "A la orden de"),
        new("concepto", "Concepto"), new("tipo", "Tipo"), new("total", "Total", "moneda", true),
    ];

    // cxpreppagoadelantado001 «Listado de pagos adelantados»: Documento, Fecha, Referencia, Suplidor, Monto y Balance.
    private static readonly ReporteColumna[] ColumnasAdelantos =
    [
        new("documento", "Documento"), new("fecha", "Fecha", "fecha"), new("referencia", "Referencia"), new("beneficiario", "Suplidor"),
        new("total", "Monto", "moneda", true), new("balance", "Balance", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> ExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var adelantos = string.Equals(filtro.Modo, "adelantos", StringComparison.OrdinalIgnoreCase);
        // Pagos adelantados = egresos tipreg 1 (pa_cxp_pagos_adelantados) con su balance pendiente de aplicar.
        var parametros = adelantos ? (Parametros(filtro, tipo: 1)) : Parametros(filtro);
        const string sql = """
            SELECT RTRIM(e.numreg) AS documento, e.fecreg AS fecha, RTRIM(ISNULL(e.refreg, '')) AS referencia, RTRIM(ISNULL(e.nomsup, '')) AS beneficiario,
                   RTRIM(ISNULL(e.conreg, '')) AS concepto, CASE WHEN ISNULL(e.tipreg, 0) = 1 THEN 'ADELANTO' ELSE 'EGRESO' END AS tipo,
                   CAST(e.totreg AS decimal(18, 2)) AS total, CAST(ISNULL(e.balreg, 0) AS decimal(18, 2)) AS balance, e.nulo AS nulo
              FROM dbo.cxpdbfegresos AS e
             WHERE e.fecreg >= @Desde AND e.fecreg < DATEADD(day, 1, @Hasta) AND ISNULL(e.moneda, 1) = @Moneda
               AND (@Tipo IS NULL OR ISNULL(e.tipreg, 0) = @Tipo) AND (@IncluirNulos = 1 OR e.nulo = 0)
               AND (@Suplidor IS NULL OR e.codsup = @Suplidor)
               AND (@Search IS NULL OR e.nomsup LIKE '%' + @Search + '%' OR e.conreg LIKE '%' + @Search + '%')
             ORDER BY e.fecreg, e.numreg;
            """;
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, parametros, cancellationToken);
            return adelantos
                ? ReporteBuilder.Crear("82", "Listado de pagos adelantados", ReporteBuilder.Rango(filtro), ColumnasAdelantos,
                    [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasAdelantos)]) with { Formato = "cxpreppagoadelantado001" }
                : ReporteBuilder.Crear("82", "Listado de recibos de egresos", ReporteBuilder.Rango(filtro), ColumnasEgresos,
                    [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasEgresos)]) with { Formato = "cxprepEGRESOS001" };
        });
    }

    private static readonly ReporteColumna[] ColumnasMovimientos =
    [
        new("fecha", "Fecha", "fecha"), new("registro", "Registro", "entero"), new("cheque", "Ch."), new("tipo", "Tipo"), new("descripcion", "Descripción"),
        new("ncf", "NCF"), new("debito", "Débito", "moneda", true), new("credito", "Crédito", "moneda", true), new("acumulado", "Acumulado", "moneda"),
    ];

    private static readonly ReporteColumna[] ColumnasMovimientosResumen =
    [
        new("tipo", "Tipo registro"), new("debito", "Débito", "moneda", true), new("credito", "Crédito", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> BankMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        // Balance anterior (inferido): balini de la cuenta (saldo conciliado a fecini) más los movimientos activos
        // no conciliados anteriores a la fecha inicial; los conciliados ya están incluidos en balini.
        const string sql = """
            SELECT c.codcue AS cuenta, RTRIM(c.numcue) AS numeroCuenta, RTRIM(ISNULL(b.desban, '')) AS banco,
                   CAST(ISNULL(c.balini, 0) + ISNULL((SELECT SUM(r.totdeb - r.totcre) FROM dbo.bandbfregistros AS r
                         WHERE r.codcue = c.codcue AND r.nulo = 0 AND ISNULL(r.estreg, 'T') <> 'C' AND r.fecreg < @Desde), 0) AS decimal(18, 2)) AS anterior
              FROM dbo.bandbfcuentas AS c LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE (@Cuenta IS NULL OR c.codcue = @Cuenta) AND c.nulo = 0
             ORDER BY c.numcue;

            SELECT r.codcue AS cuenta, r.fecreg AS fecha, r.numreg AS registro,
                   CASE WHEN ISNULL(r.numche, 0) > 0 THEN CAST(CAST(r.numche AS decimal(18, 0)) AS varchar(20)) ELSE '' END AS cheque,
                   RTRIM(ISNULL(t.abrtip, '')) AS tipo, RTRIM(ISNULL(t.destip, '')) AS tipoDescripcion, RTRIM(ISNULL(r.desreg, '')) AS descripcion,
                   RTRIM(ISNULL(r.ncfreg, '')) AS ncf, CAST(r.totdeb AS decimal(18, 2)) AS debito, CAST(r.totcre AS decimal(18, 2)) AS credito, r.nulo AS nulo
              FROM dbo.bandbfregistros AS r
              LEFT JOIN dbo.bandbftipos AS t ON t.codtip = r.codtip
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta)
               AND (@Cuenta IS NULL OR r.codcue = @Cuenta) AND (@Tipo IS NULL OR r.codtip = @Tipo)
               AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.codcue, r.fecreg, r.numreg;
            """;
        var modo = (filtro.Modo ?? "detalle").ToLowerInvariant();
        return await Run(async connection =>
        {
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, Parametros(filtro), commandTimeout: 120, cancellationToken: cancellationToken));
            var cuentas = (await grid.ReadAsync()).Select(Normalizar).ToList();
            var movimientos = (await grid.ReadAsync()).Select(Normalizar).ToList();
            var grupos = new List<ReporteGrupo>();
            var resumenCuentas = new List<Fila>();
            foreach (var cuenta in cuentas)
            {
                var codigo = Texto(cuenta, "cuenta");
                var propios = movimientos.Where(m => Texto(m, "cuenta") == codigo).ToList();
                if (propios.Count == 0 && filtro.Cuenta is null) continue;
                var anterior = ReporteBuilder.Numero(cuenta, "anterior");
                var titulo = $"{Texto(cuenta, "numeroCuenta")}  {Texto(cuenta, "banco")}";
                switch (modo)
                {
                    case "resumen":
                    {
                        // banrepregistros003: grupo NumCue + codtip, totales de débito y crédito activos por tipo.
                        var porTipo = propios.Where(m => !ReporteBuilder.EsNulo(m)).GroupBy(m => Texto(m, "tipoDescripcion")).Select(g => (Fila)new Dictionary<string, object?>(StringComparer.Ordinal)
                        {
                            ["tipo"] = g.Key,
                            ["debito"] = CxpProcesosRules.Redondear(g.Sum(m => ReporteBuilder.Numero(m, "debito"))),
                            ["credito"] = CxpProcesosRules.Redondear(g.Sum(m => ReporteBuilder.Numero(m, "credito"))),
                        }).ToList();
                        grupos.Add(ReporteBuilder.Grupo(titulo, $"Bal. anterior: {anterior:N2}", porTipo, ColumnasMovimientosResumen));
                        break;
                    }

                    case "cuentas":
                        // banrepregistros004: una línea por cuenta.
                        resumenCuentas.Add(ReportesFrx.ResumenCuenta(titulo, anterior, propios));
                        break;
                    default:
                    {
                        var filas = ReportesFrx.Acumular(propios, "debito", "credito", anterior);
                        var balance = filas.Count == 0 ? anterior : ReporteBuilder.Numero(filas[^1], "acumulado");
                        grupos.Add(ReporteBuilder.Grupo(titulo, $"Balance anterior: {anterior:N2} · Balance: {balance:N2}", filas,
                            modo == "ncf" ? ColumnasMovimientosNcf : ColumnasMovimientos));
                        break;
                    }
                }
            }

            return modo switch
            {
                "resumen" => ReporteBuilder.Crear("429", "Resumen de movimientos por tipo", ReporteBuilder.Rango(filtro), ColumnasMovimientosResumen, grupos)
                    with { Formato = "banrepregistros003" },
                "cuentas" => ReporteBuilder.Crear("429", "Resumen de movimientos por cuenta", ReporteBuilder.Rango(filtro), ColumnasMovimientosCuentas,
                    [ReporteBuilder.Grupo(string.Empty, string.Empty, resumenCuentas, ColumnasMovimientosCuentas)]) with { Formato = "banrepregistros004" },
                "ncf" => ReporteBuilder.Crear("429", "Reporte de movimientos bancarios por NCF", ReporteBuilder.Rango(filtro), ColumnasMovimientosNcf, grupos)
                    with { Formato = "banrepregistros002" },
                // banrepregistros001 y 005 (mismo contenido; 005 con la columna CK junto al registro).
                _ => ReporteBuilder.Crear("429", "Movimientos bancarios", ReporteBuilder.Rango(filtro), ColumnasMovimientos, grupos)
                    with { Formato = "banrepregistros001" },
            };
        });
    }

    // banrepregistros002 «Movimientos bancarios por NCF»: Fecha, Registro, Descripción, NCF, Tipo, Débito, Crédito, Acumulado.
    private static readonly ReporteColumna[] ColumnasMovimientosNcf =
    [
        new("fecha", "Fecha", "fecha"), new("registro", "Registro", "entero"), new("descripcion", "Descripción"), new("ncf", "NCF"), new("tipo", "Tipo"),
        new("debito", "Débito", "moneda", true), new("credito", "Crédito", "moneda", true), new("acumulado", "Acumulado", "moneda"),
    ];

    // banrepregistros004 «Resumen de movimientos por cuenta»: Cuenta, Bal. Anterior, Débitos, Créditos, Balance.
    private static readonly ReporteColumna[] ColumnasMovimientosCuentas =
    [
        new("cuenta", "Cuenta"), new("anterior", "Bal. anterior", "moneda", true), new("debito", "Débitos", "moneda", true),
        new("credito", "Créditos", "moneda", true), new("balance", "Balance", "moneda", true),
    ];

    // banrepsolicitud001: Fecha, Número, Cuenta, Cheque, Tipo, Beneficiario, Monto.
    private static readonly ReporteColumna[] ColumnasSolicitudes =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Número"), new("cuenta", "Cuenta"), new("beneficiario", "Beneficiario"),
        new("monto", "Monto", "moneda", true), new("cheque", "Cheque"), new("tipo", "Tipo"),
    ];

    // banrepsolicitud002 «Solicitud de cheques por cuentas»: agrupado por cuenta, sin la columna Cuenta.
    private static readonly ReporteColumna[] ColumnasSolicitudesCuenta =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Número"), new("cheque", "Cheque"), new("tipo", "Tipo"), new("beneficiario", "Beneficiario"),
        new("monto", "Monto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> CheckRequestsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        const string sql = """
            SELECT s.fecsol AS fecha, RTRIM(s.numsol) AS numero, s.codcue AS cuentaCodigo, RTRIM(ISNULL(c.numcue, '')) AS cuenta, RTRIM(ISNULL(b.desban, '')) AS banco,
                   RTRIM(ISNULL(s.nomben, '')) AS beneficiario, CAST(s.totsol AS decimal(18, 2)) AS monto,
                   CASE WHEN ISNULL(s.numche, 0) > 0 THEN CAST(CAST(s.numche AS decimal(18, 0)) AS varchar(20)) ELSE '' END AS cheque,
                   CASE WHEN ISNULL(s.tipsol, 1) = 1 THEN 'CXP' ELSE 'EGRESO' END AS tipo, s.nulo AS nulo
              FROM dbo.bandbfsolicitud AS s
              LEFT JOIN dbo.bandbfcuentas AS c ON c.codcue = s.codcue
              LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE s.fecsol >= @Desde AND s.fecsol < DATEADD(day, 1, @Hasta)
               AND (@Cuenta IS NULL OR s.codcue = @Cuenta) AND (@Suplidor IS NULL OR s.codsup = @Suplidor)
               AND (@IncluirNulos = 1 OR s.nulo = 0)
             ORDER BY c.numcue, s.fecsol, s.numsol;
            """;
        var porCuenta = string.Equals(filtro.Modo, "cuenta", StringComparison.OrdinalIgnoreCase);
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            if (porCuenta)
            {
                var grupos = ReporteBuilder.Agrupar(filas, f => Texto(f, "cuentaCodigo"), f => $"{Texto(f, "cuenta")} {Texto(f, "banco")}", _ => string.Empty,
                    ColumnasSolicitudesCuenta);
                return ReporteBuilder.Crear("451", "Solicitud de cheques por cuentas", ReporteBuilder.Rango(filtro), ColumnasSolicitudesCuenta, grupos)
                    with { Formato = "banrepsolicitud002" };
            }

            var ordenadas = filas.OrderBy(f => f["fecha"] as DateTime?).ThenBy(f => Texto(f, "numero"), StringComparer.Ordinal).ToList();
            return ReporteBuilder.Crear("451", "Solicitud de cheques", ReporteBuilder.Rango(filtro), ColumnasSolicitudes,
                [ReporteBuilder.Grupo(string.Empty, string.Empty, ordenadas, ColumnasSolicitudes)]) with { Formato = "banrepsolicitud001" };
        });
    }

    // banrepCHEQUES001 / banrepcheques002: Fecha, Cheque, (Cuenta), Descripción, Concepto, Monto.
    private static readonly ReporteColumna[] ColumnasCheques =
    [
        new("fecha", "Fecha", "fecha"), new("cheque", "Cheque"), new("cuenta", "Cuenta"), new("concepto", "Concepto"), new("descripcion", "Descripción"),
        new("monto", "Monto", "moneda", true),
    ];

    // banrepcheques003 «Listado de cheques y conceptos»: por cuenta, con el concepto completo (notre1 + notre2 + notre3).
    private static readonly ReporteColumna[] ColumnasChequesConceptos =
    [
        new("fecha", "Fecha", "fecha"), new("cheque", "Cheque"), new("descripcion", "Descripción"), new("conceptoCompleto", "Concepto"),
        new("monto", "Monto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> ChecksAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        const string sql = """
            SELECT r.fecreg AS fecha, CAST(CAST(ISNULL(r.numche, 0) AS decimal(18, 0)) AS varchar(20)) AS cheque, r.codcue AS cuentaCodigo,
                   RTRIM(ISNULL(c.numcue, '')) AS cuenta, RTRIM(ISNULL(b.desban, '')) AS banco, RTRIM(ISNULL(c.cuecon, '')) AS cuentaContable,
                   RTRIM(ISNULL(r.notre1, '')) AS concepto, RTRIM(ISNULL(r.notre2, '')) AS concepto2, RTRIM(ISNULL(r.notre3, '')) AS concepto3,
                   RTRIM(ISNULL(r.desreg, '')) AS descripcion, CAST(r.totcre AS decimal(18, 2)) AS monto, r.nulo AS nulo
              FROM dbo.bandbfregistros AS r
              LEFT JOIN dbo.bandbfcuentas AS c ON c.codcue = r.codcue
              LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE r.codtip = 1 AND r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta)
               AND (@Cuenta IS NULL OR r.codcue = @Cuenta) AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY c.numcue, r.numche;
            """;
        var modo = (filtro.Modo ?? "listado").ToLowerInvariant();
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            if (modo == "conceptos")
            {
                var conConcepto = filas.Select(f => (Fila)new Dictionary<string, object?>(f, StringComparer.Ordinal)
                {
                    ["conceptoCompleto"] = ReportesFrx.UnirNotas(Texto(f, "concepto"), Texto(f, "concepto2"), Texto(f, "concepto3")),
                }).ToList();
                var gruposConceptos = ReporteBuilder.Agrupar(conConcepto, f => Texto(f, "cuentaCodigo"), f => $"{Texto(f, "cuenta")}     Cta. -> {Texto(f, "cuentaContable")}",
                    f => Texto(f, "banco"), ColumnasChequesConceptos);
                return ReporteBuilder.Crear("452", "Listado de cheques y conceptos", ReporteBuilder.Rango(filtro), ColumnasChequesConceptos, gruposConceptos)
                    with { Formato = "banrepcheques003" };
            }

            var porCuenta = modo == "cuenta";
            var grupos = porCuenta
                ? ReporteBuilder.Agrupar(filas, f => Texto(f, "cuentaCodigo"), f => $"{Texto(f, "cuenta")}     Cta. -> {Texto(f, "cuentaContable")}", f => Texto(f, "banco"), ColumnasCheques)
                : [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasCheques)];
            return ReporteBuilder.Crear("452", porCuenta ? "Listado de cheques por cuentas" : "Listado de cheques", ReporteBuilder.Rango(filtro), ColumnasCheques, grupos)
                with { Formato = porCuenta ? "banrepcheques002" : "banrepCHEQUES001" };
        });
    }

    private static object Parametros(ReporteFiltro filtro, int? tipo = null) => new
    {
        Desde = filtro.Desde?.Date ?? new DateTime(1900, 1, 1),
        Hasta = filtro.Hasta?.Date ?? new DateTime(2999, 12, 31),
        filtro.Suplidor,
        filtro.TipoSuplidor,
        filtro.Gasto,
        Moneda = filtro.Moneda ?? 1,
        filtro.Cuenta,
        Tipo = tipo ?? filtro.Tipo,
        Search = string.IsNullOrWhiteSpace(filtro.Search) ? null : filtro.Search.Trim(),
        IncluirNulos = filtro.IncluirNulos ? 1 : 0,
        Numero = string.IsNullOrWhiteSpace(filtro.Numero) ? null : filtro.Numero.Trim(),
    };

    private async Task<Result<ReporteTabular>> Run(Func<DbConnection, Task<ReporteTabular>> work) =>
        await CxpProcesses.Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(CancellationToken.None);
            return Result<ReporteTabular>.Success(await work(connection));
        });

    private static async Task<IReadOnlyList<Fila>> Rows(DbConnection connection, string sql, object parameters, CancellationToken cancellationToken)
    {
        var rows = await connection.QueryAsync(new CommandDefinition(sql, parameters, commandTimeout: 120, cancellationToken: cancellationToken));
        return rows.Select(Normalizar).ToList();
    }

    /// <summary>Convierte una fila Dapper en diccionario; «nulo» ≠ 0 se expone como «_nulo» = true.</summary>
    private static Fila Normalizar(dynamic row)
    {
        var origen = (IDictionary<string, object?>)row;
        var fila = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (clave, valor) in origen)
        {
            if (string.Equals(clave, "nulo", StringComparison.OrdinalIgnoreCase))
            {
                fila[ReporteBuilder.ClaveNulo] = valor is not null && Convert.ToInt32(valor, CultureInfo.InvariantCulture) != 0;
                continue;
            }

            fila[clave] = valor is string texto ? texto.Trim() : valor;
        }

        return fila;
    }

    private static string Texto(Fila fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null ? Convert.ToString(valor, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty : string.Empty;

    private static string Fecha(Fila fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is DateTime fecha ? fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : string.Empty;
}
