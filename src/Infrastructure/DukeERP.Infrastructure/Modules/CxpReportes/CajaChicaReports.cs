using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.CxpProcesos;
using Fila = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace DukeERP.Infrastructure.Modules.CxpReportes;

/// <summary>
/// Reportes de caja chica (C:\Sistema_SPS\Reports\CajaChica). Fuentes: View_cajdbfgastos, view_cajdbfregistros,
/// View_caj_reposicion + cajdbfdetreposicion y View_caj_detalle_debcre. Las tablas cajdbf* están vacías en duke y duke2
/// (2026-11-05); los reportes quedan operativos para cuando el proceso 72 registre datos.
/// </summary>
public sealed class CajaChicaReports(ISqlConnectionFactory connectionFactory) : ICajaChicaReports
{
    // cajrepgastos001 «Listado de gastos de caja chica»: Registro, Fecha, Beneficiario, Concepto, Total.
    private static readonly ReporteColumna[] ColumnasGastos =
    [
        new("numero", "Registro"), new("fecha", "Fecha", "fecha"), new("beneficiario", "Beneficiario"), new("concepto", "Concepto"),
        new("total", "Total", "moneda", true),
    ];

    // cajrepgastos002 «Listado de gastos detallado << Caja Chica >>»: añade Referencia, NCF y Cuenta.
    private static readonly ReporteColumna[] ColumnasGastosDetalle =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Registro"), new("referencia", "Referencia"), new("beneficiario", "Beneficiario"),
        new("concepto", "Concepto"), new("ncf", "NCF"), new("cuenta", "Cuenta"), new("total", "Total", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> ExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        // Los FRX suman totreg sin condición de nulo (TOTAL de totreg); aquí los anulados se muestran tachados y no suman,
        // igual que el resto de reportes (cancelación de gasto = nulo 1).
        const string sql = """
            SELECT RTRIM(g.numreg) AS numero, g.fecreg AS fecha, RTRIM(ISNULL(g.nomsup, '')) AS beneficiario, RTRIM(ISNULL(g.descon, '')) AS concepto,
                   RTRIM(ISNULL(g.refreg, '')) AS referencia, RTRIM(ISNULL(g.ncfreg, '')) AS ncf, RTRIM(ISNULL(g.codcue, '')) AS cuenta,
                   CAST(g.totreg AS decimal(18, 2)) AS total, g.nulo AS nulo
              FROM dbo.View_cajdbfgastos AS g
             WHERE g.fecreg >= @Desde AND g.fecreg < DATEADD(day, 1, @Hasta) AND (@IncluirNulos = 1 OR g.nulo = 0)
               AND (@Search IS NULL OR g.nomsup LIKE '%' + @Search + '%' OR g.descon LIKE '%' + @Search + '%')
             ORDER BY g.fecreg, g.numreg;
            """;
        var detallado = string.Equals(filtro.Modo, "detallado", StringComparison.OrdinalIgnoreCase);
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            var columnas = detallado ? ColumnasGastosDetalle : ColumnasGastos;
            return ReporteBuilder.Crear("72", detallado ? "Listado de gastos detallado (caja chica)" : "Listado de gastos de caja chica", ReporteBuilder.Rango(filtro),
                columnas, [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, columnas)]) with { Formato = detallado ? "cajrepgastos002" : "cajrepgastos001" };
        });
    }

    // cajrepregistros001: Fecha, Número, Cuenta, NCF, Proveedor, Subtotal (monimp), ITBIS, Total.
    private static readonly ReporteColumna[] ColumnasRegistros =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Número"), new("cuenta", "Cuenta"), new("ncf", "NCF"), new("suplidor", "Proveedor"),
        new("importe", "Subtotal", "moneda", true), new("itbis", "ITBIS", "moneda", true), new("total", "Total", "moneda", true),
    ];

    // cajrepregistros002 «Detallados»: Fecha, Registro, Suplidor, RNC, NCF, Gasto, Monto (totreg − totitb), ITBIS, Neto + totales por gasto.
    private static readonly ReporteColumna[] ColumnasRegistrosDetalle =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Registro"), new("suplidor", "Suplidor"), new("rnc", "RNC"), new("ncf", "NCF"),
        new("gasto", "Gasto", "entero"), new("monto", "Monto", "moneda", true), new("itbis", "ITBIS", "moneda", true), new("total", "Neto", "moneda", true),
    ];

    // cajrepregistros003: Fecha, Registro, Suplidor, NCF, Gasto, Monto (monimp), ITBIS, Reten. ISR, Reten. ITBIS, Total + totales por gasto.
    private static readonly ReporteColumna[] ColumnasRegistrosRetenciones =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Registro"), new("suplidor", "Suplidor"), new("ncf", "NCF"), new("gasto", "Gasto", "entero"),
        new("importe", "Monto", "moneda", true), new("itbis", "ITBIS", "moneda", true), new("retencionIsr", "Reten. ISR", "moneda", true),
        new("retencionItbis", "Reten. Itb", "moneda", true), new("total", "Total", "moneda", true),
    ];

    // cajrepregistros004 «Listado de gastos por facturas»: por factura de caja chica, los gastos procesados en ella.
    private static readonly ReporteColumna[] ColumnasGastosPorFactura =
    [
        new("fecha", "Fecha", "fecha"), new("numero", "Número"), new("beneficiario", "Beneficiario"), new("concepto", "Concepto"),
        new("total", "Total", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> InvoicesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var modo = (filtro.Modo ?? "listado").ToLowerInvariant();
        const string sql = """
            SELECT RTRIM(r.numreg) AS numero, r.fecreg AS fecha, RTRIM(ISNULL(r.codcue, '')) AS cuenta, RTRIM(ISNULL(r.ncfreg, '')) AS ncf,
                   RTRIM(ISNULL(r.nomsup, '')) AS suplidor, RTRIM(ISNULL(r.rncsup, '')) AS rnc, r.codgas AS gasto, RTRIM(ISNULL(r.desgas, '')) AS gastoDescripcion,
                   CAST(ISNULL(r.monimp, 0) AS decimal(18, 2)) AS importe, CAST(ISNULL(r.totitb, 0) AS decimal(18, 2)) AS itbis,
                   CAST(r.totreg - ISNULL(r.totitb, 0) AS decimal(18, 2)) AS monto, CAST(r.totreg AS decimal(18, 2)) AS total,
                   CAST(ISNULL(r.totretisr, 0) AS decimal(18, 2)) AS retencionIsr, CAST(ISNULL(r.totretitb, 0) AS decimal(18, 2)) AS retencionItbis, r.nulo AS nulo
              FROM dbo.view_cajdbfregistros AS r
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta) AND (@Suplidor IS NULL OR r.codsup = @Suplidor)
               AND (@Gasto IS NULL OR r.codgas = @Gasto) AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.fecreg, r.numreg;
            """;
        // pa_caj_procesar_gastos_menores asigna el NCF del registro a los gastos procesados (UPDATE cajdbfgastos.ncfreg);
        // su detalle cajdbfdetregistros no existe en duke/duke2, por eso el vínculo factura → gastos es el NCF [inferido].
        const string sqlGastos = """
            SELECT RTRIM(r.numreg) AS factura, r.fecreg AS fechaFactura, RTRIM(ISNULL(r.ncfreg, '')) AS ncfFactura, r.codgas AS gasto,
                   RTRIM(ISNULL(r.desgas, '')) AS gastoDescripcion, RTRIM(ISNULL(r.codcue, '')) AS cuentaFactura, r.nulo AS nuloFactura,
                   RTRIM(g.numreg) AS numero, g.fecreg AS fecha, RTRIM(ISNULL(g.nomsup, '')) AS beneficiario, RTRIM(ISNULL(g.descon, '')) AS concepto,
                   CAST(g.totreg AS decimal(18, 2)) AS total, g.nulo AS nulo
              FROM dbo.view_cajdbfregistros AS r
              INNER JOIN dbo.View_cajdbfgastos AS g ON RTRIM(g.ncfreg) = RTRIM(r.ncfreg) AND RTRIM(ISNULL(r.ncfreg, '')) <> ''
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta) AND (@Suplidor IS NULL OR r.codsup = @Suplidor)
               AND (@Gasto IS NULL OR r.codgas = @Gasto) AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.numreg, g.fecreg, g.numreg;
            """;
        return await Run(async connection =>
        {
            if (modo == "gastos")
            {
                var lineas = await Rows(connection, sqlGastos, Parametros(filtro), cancellationToken);
                var grupos = ReporteBuilder.Agrupar(lineas, f => Texto(f, "factura"),
                    f => $"Factura No.: {Texto(f, "factura")} · Fecha: {ReportesFrx.Fecha(f, "fechaFactura")} · NCF: {Texto(f, "ncfFactura")}",
                    f => $"Gasto: [{Texto(f, "gasto")}] {Texto(f, "gastoDescripcion")} · Cuenta: {Texto(f, "cuentaFactura")}"
                        + (ReporteBuilder.Numero(f, "nuloFactura") == 1 ? " · CANCELADO" : string.Empty),
                    ColumnasGastosPorFactura);
                return ReporteBuilder.Crear("72", "Listado de gastos por facturas", ReporteBuilder.Rango(filtro), ColumnasGastosPorFactura, grupos)
                    with { Formato = "cajrepregistros004" };
            }

            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            var (columnas, titulo, formato) = modo switch
            {
                "detallado" => (ColumnasRegistrosDetalle, "Registros de facturas caja chica detallados", "cajrepregistros002"),
                "retenciones" => (ColumnasRegistrosRetenciones, "Registros de facturas caja chica", "cajrepregistros003"),
                _ => (ColumnasRegistros, "Registros de facturas caja chica", "cajrepregistros001"),
            };
            // «TOTALES POR TIPO DE GASTO» de cajrepregistros002/003.
            var resumen = modo is "detallado" or "retenciones" ? ReportesFrx.TotalesPorGasto(filas, columnas) : null;
            return ReporteBuilder.Crear("72", titulo, ReporteBuilder.Rango(filtro), columnas, [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, columnas)], resumen)
                with { Formato = formato };
        });
    }

    // cajreprEPOSICION001: Número, Fecha, Banco, Cuenta, Cheque, Total.
    private static readonly ReporteColumna[] ColumnasReposiciones =
    [
        new("numero", "Número"), new("fecha", "Fecha", "fecha"), new("banco", "Banco"), new("cuenta", "Cuenta"), new("cheque", "Cheque"),
        new("total", "Total", "moneda", true),
    ];

    // cajreprEPOSICION002 «Listado de reposiciones de caja chica detallados»: por reposición, Registro, Fecha, NCF, Suplidor, Monto.
    private static readonly ReporteColumna[] ColumnasReposicionesDetalle =
    [
        new("registro", "Registro"), new("fecha", "Fecha", "fecha"), new("ncf", "NCF"), new("suplidor", "Suplidor"), new("monto", "Monto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> ReplenishmentsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        const string sql = """
            SELECT RIGHT('00000' + CAST(r.numrep AS varchar(10)), 5) AS numero, r.numrep AS numeroReposicion, r.fecreg AS fecha, RTRIM(ISNULL(r.desban, '')) AS banco,
                   RTRIM(ISNULL(r.numcue, '')) AS cuenta, CASE WHEN ISNULL(r.numche, 0) > 0 THEN CAST(CAST(r.numche AS decimal(18, 0)) AS varchar(20)) ELSE '' END AS cheque,
                   CAST(r.totreg AS decimal(18, 2)) AS total, r.nulo AS nulo
              FROM dbo.View_caj_reposicion AS r
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta) AND (@Cuenta IS NULL OR r.codcue = @Cuenta) AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.fecreg, r.numrep;
            """;
        const string sqlDetalle = """
            SELECT RIGHT('00000' + CAST(r.numrep AS varchar(10)), 5) AS numero, r.fecreg AS fechaReposicion, RTRIM(ISNULL(r.desban, '')) AS banco,
                   RTRIM(ISNULL(r.numcue, '')) AS cuenta, CAST(ISNULL(r.numche, 0) AS decimal(18, 0)) AS cheque, r.nulo AS nulo,
                   RTRIM(d.numreg) AS registro, d.fecreg AS fecha, RTRIM(ISNULL(d.ncfreg, '')) AS ncf, RTRIM(ISNULL(s.nomsup, '')) AS suplidor,
                   CAST(d.monreg AS decimal(18, 2)) AS monto
              FROM dbo.View_caj_reposicion AS r
              INNER JOIN dbo.cajdbfdetreposicion AS d ON d.numrep = r.numrep
              LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = d.codsup
             WHERE r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta) AND (@Cuenta IS NULL OR r.codcue = @Cuenta) AND (@IncluirNulos = 1 OR r.nulo = 0)
             ORDER BY r.numrep, d.fecreg, d.numreg;
            """;
        var detallado = string.Equals(filtro.Modo, "detallado", StringComparison.OrdinalIgnoreCase);
        return await Run(async connection =>
        {
            if (detallado)
            {
                var lineas = await Rows(connection, sqlDetalle, Parametros(filtro), cancellationToken);
                var grupos = ReporteBuilder.Agrupar(lineas, f => Texto(f, "numero"),
                    f => $"Reposición número: {Texto(f, "numero")} · De fecha: {ReportesFrx.Fecha(f, "fechaReposicion")}",
                    f => $"No. Cheque: {ReporteBuilder.Numero(f, "cheque"):0} · Cta. bancaria: {Texto(f, "cuenta")} · Banco {Texto(f, "banco")}",
                    ColumnasReposicionesDetalle);
                return ReporteBuilder.Crear("72", "Listado de reposiciones de caja chica detallados", ReporteBuilder.Rango(filtro), ColumnasReposicionesDetalle, grupos)
                    with { Formato = "cajreprEPOSICION002" };
            }

            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            return ReporteBuilder.Crear("72", "Listado de reposición de caja chica", ReporteBuilder.Rango(filtro), ColumnasReposiciones,
                [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasReposiciones)]) with { Formato = "cajreprEPOSICION001" };
        });
    }

    // cajrepdebcre01 «Nota de crédito — Caja chica»: por nota, factura afectada con Balance actual, Importe, Itbis y Total.
    private static readonly ReporteColumna[] ColumnasNotasCredito =
    [
        new("factura", "Factura"), new("referencia", "Referencia"), new("fechaFactura", "Fecha fact.", "fecha"), new("ncfAfectado", "NCF afectado"),
        new("balance", "Balance actual", "moneda"), new("importe", "Importe", "moneda", true), new("itbis", "Itbis", "moneda", true),
        new("total", "Total", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> CreditNotesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var porNumero = int.TryParse(filtro.Numero?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0;
        var error = ReporteBuilder.ValidarRango(filtro, !porNumero);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        // View_caj_detalle_debcre une la nota con la factura de caja chica (numfac); la fecha de la factura sale de cajdbfregistros.
        const string sql = """
            SELECT n.numreg AS nota, n.fecreg AS fecha, RTRIM(ISNULL(n.horreg, '')) AS hora, RTRIM(ISNULL(n.ncfreg, '')) AS ncf, RTRIM(ISNULL(n.refreg, '')) AS referencia,
                   n.codsup AS codigo, RTRIM(ISNULL(n.nomsup, '')) AS suplidor, RTRIM(ISNULL(n.dirsup, '')) AS direccion, RTRIM(ISNULL(n.telsup, '')) AS telefono,
                   RTRIM(ISNULL(n.rncsup, '')) AS rnc, RTRIM(ISNULL(n.conreg, '')) AS concepto, RTRIM(n.numfac) AS factura, f.fecreg AS fechaFactura,
                   RTRIM(ISNULL(n.ncffac, '')) AS ncfAfectado, CAST(ISNULL(n.balreg, 0) AS decimal(18, 2)) AS balance,
                   CAST(ISNULL(n.totimp, 0) AS decimal(18, 2)) AS importe, CAST(ISNULL(n.totitb, 0) AS decimal(18, 2)) AS itbis,
                   CAST(n.totreg AS decimal(18, 2)) AS total, RTRIM(ISNULL(u.nomusu, '')) AS usuario, n.nulo AS nulo
              FROM dbo.View_caj_detalle_debcre AS n
              LEFT JOIN dbo.cajdbfregistros AS f ON f.numreg = n.numfac
              LEFT JOIN dbo.nomdbfempleados AS u ON u.CodEmp = n.codusu
             WHERE ((@Numero IS NOT NULL AND n.numreg = @Numero)
                    OR (@Numero IS NULL AND n.fecreg >= @Desde AND n.fecreg < DATEADD(day, 1, @Hasta)))
               AND (@Suplidor IS NULL OR n.codsup = @Suplidor) AND (@IncluirNulos = 1 OR n.nulo = 0)
             ORDER BY n.fecreg, n.numreg;
            """;
        return await Run(async connection =>
        {
            var parametros = new DynamicParameters(Parametros(filtro));
            parametros.Add("Numero", porNumero ? numero : null);
            var filas = await Rows(connection, sql, parametros, cancellationToken);
            var grupos = ReporteBuilder.Agrupar(filas, f => Texto(f, "nota"),
                f => $"Registro No: {Texto(f, "nota").PadLeft(10, '0')} · Fecha: {ReportesFrx.Fecha(f, "fecha")} {Texto(f, "hora")} · NCF: {Texto(f, "ncf")} · Refer.: {Texto(f, "referencia")}"
                    + (ReporteBuilder.EsNulo(f) ? " · CANCELADO" : string.Empty),
                f => $"Suplidor: {Texto(f, "suplidor")} [{Texto(f, "codigo")}] · {Texto(f, "direccion")} · Tel.: {Texto(f, "telefono")} · RNC {Texto(f, "rnc")} · Concepto: {Texto(f, "concepto")} · Digitado por {Texto(f, "usuario")}",
                ColumnasNotasCredito);
            var subtitulo = porNumero ? $"Nota {numero}" : ReporteBuilder.Rango(filtro);
            return ReporteBuilder.Crear("72", "Nota de crédito caja chica", subtitulo, ColumnasNotasCredito, grupos) with { Formato = "cajrepdebcre01" };
        });
    }

    private static object Parametros(ReporteFiltro filtro) => new
    {
        Desde = filtro.Desde?.Date ?? new DateTime(1900, 1, 1),
        Hasta = filtro.Hasta?.Date ?? new DateTime(2999, 12, 31),
        filtro.Suplidor,
        filtro.Gasto,
        filtro.Cuenta,
        Search = string.IsNullOrWhiteSpace(filtro.Search) ? null : filtro.Search.Trim(),
        IncluirNulos = filtro.IncluirNulos ? 1 : 0,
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
        return rows.Select(row =>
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

            return (Fila)fila;
        }).ToList();
    }

    private static string Texto(Fila fila, string clave) => ReportesFrx.Texto(fila, clave);
}
