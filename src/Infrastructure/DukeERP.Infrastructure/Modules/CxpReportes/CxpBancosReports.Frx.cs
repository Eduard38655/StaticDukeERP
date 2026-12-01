using System.Data;
using Dapper;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using Fila = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace DukeERP.Infrastructure.Modules.CxpReportes;

/// <summary>
/// Reportes CxP de la tercera ola (cobertura FRX): historial de suplidor (cxprephistorialsuplidor001–004),
/// movimientos por suplidor (cxprepmovimientos_suplidor001), movimientos por factura (cxprepmovimientos001) y
/// gastos menores (cxprepmenores001 / cxprepmenores01).
/// </summary>
public sealed partial class CxpBancosReports
{
    // cxprephistorialsuplidor002 «Listado de cuentas por pagar» del suplidor: Pendiente y Total (acumulado del pendiente).
    private static readonly ReporteColumna[] ColumnasHistorialPendientes =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("referencia", "Referencia"), new("vence", "Vence", "fecha"),
        new("diasVencidos", "Días venc.", "entero"), new("monto", "Monto", "moneda", true), new("balance", "Pendiente", "moneda", true),
        new("acumulado", "Total", "moneda"),
    ];

    // cxprephistorialsuplidor004 «Listado de registro de factura» del suplidor: Fecha, Documento, Referencia, NCF, Nota, Total.
    private static readonly ReporteColumna[] ColumnasHistorialRegistros =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("referencia", "Referencia"), new("ncf", "NCF"), new("nota", "Nota"),
        new("total", "Total", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> SupplierHistoryAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        if (filtro.Suplidor is null or <= 0) return Result<ReporteTabular>.Failure(CxpProcesosRules.Invalido("Seleccione el suplidor."));
        var modo = (filtro.Modo ?? "estado").ToLowerInvariant();
        switch (modo)
        {
            case "estado":
            {
                // cxprephistorialsuplidor001 repite el diseño de cxprepestado001; sus rótulos «Más Débitos / Menos Créditos»
                // son los de CxC y contradicen el cálculo, por eso se usa la semántica de cxprepestado001 [inferido].
                var estado = await StatementAsync(filtro, cancellationToken);
                return estado.IsSuccess ? Result<ReporteTabular>.Success(estado.Value! with { Formato = "cxprephistorialsuplidor001" }) : estado;
            }

            case "pagos":
            {
                // cxprephistorialsuplidor003: pagos del suplidor sin la columna Suplidor (va en el encabezado).
                var pagos = await PaymentsAsync(filtro with { Modo = "listado" }, cancellationToken);
                if (!pagos.IsSuccess) return pagos;
                var reporte = pagos.Value!;
                var nombre = reporte.Grupos.SelectMany(g => g.Filas).Select(f => Texto(f, "suplidor")).FirstOrDefault(n => n.Length > 0) ?? string.Empty;
                var columnas = reporte.Columnas.Where(c => c.Clave != "suplidor").ToList();
                return Result<ReporteTabular>.Success(reporte with
                {
                    Titulo = "Listado de pagos de facturas",
                    Columnas = columnas,
                    Grupos = reporte.Grupos.Select(g => g with { Titulo = $"{nombre} [{filtro.Suplidor}]" }).ToList(),
                    Formato = "cxprephistorialsuplidor003",
                });
            }

            case "pendientes":
            {
                var error = ReporteBuilder.ValidarRango(filtro, false);
                if (error is not null) return Result<ReporteTabular>.Failure(error);
                var corte = (filtro.Hasta ?? _time.GetLocalNow().DateTime).Date;
                return await Run(async connection =>
                {
                    var facturas = await CargarPendientesAsync(connection, filtro, corte, cancellationToken);
                    // Columna «Total»: acumulado del pendiente dentro del suplidor [inferido: Trans(balance) en detalle].
                    var filas = ReportesFrx.Acumular(facturas.OrderBy(f => f["fecha"] as DateTime?), "balance", "_ninguno", 0m);
                    var titulo = filas.Count == 0 ? $"[{filtro.Suplidor}]" : $"{Texto(filas[0], "suplidor")} [{filtro.Suplidor}]";
                    var grupo = ReporteBuilder.Grupo(titulo, filas.Count == 0 ? string.Empty : Texto(filas[0], "telefono"), filas, ColumnasHistorialPendientes);
                    return ReporteBuilder.Crear("74", "Listado de cuentas por pagar", $"Al {corte:dd/MM/yyyy}", ColumnasHistorialPendientes, [grupo])
                        with { Formato = "cxprephistorialsuplidor002" };
                });
            }

            case "registros":
            {
                var error = ReporteBuilder.ValidarRango(filtro, true);
                if (error is not null) return Result<ReporteTabular>.Failure(error);
                const string sql = """
                    SELECT r.fecreg AS fecha, RTRIM(r.numreg) AS documento, RTRIM(ISNULL(r.refreg, '')) AS referencia, RTRIM(ISNULL(r.ncfreg, '')) AS ncf,
                           RTRIM(ISNULL(r.notre1, '')) AS nota1, RTRIM(ISNULL(r.notre2, '')) AS nota2, RTRIM(ISNULL(r.notre3, '')) AS nota3,
                           CAST(r.totreg AS decimal(18, 2)) AS total, RTRIM(ISNULL(s.nomsup, '')) AS suplidor, RTRIM(ISNULL(s.dirsup, '')) AS direccion, r.nulo AS nulo
                      FROM dbo.cxpdbfregistros AS r
                      LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = r.codsup
                     WHERE r.codsup = @Suplidor AND r.fecreg >= @Desde AND r.fecreg < DATEADD(day, 1, @Hasta)
                       AND ISNULL(r.moneda, 1) = @Moneda AND (@IncluirNulos = 1 OR r.nulo = 0)
                     ORDER BY r.fecreg, r.numreg;
                    """;
                return await Run(async connection =>
                {
                    var filas = (await Rows(connection, sql, Parametros(filtro), cancellationToken))
                        .Select(f => (Fila)new Dictionary<string, object?>(f, StringComparer.Ordinal)
                        {
                            // notreg del FRX no existe en cxpdbfregistros; se usan las notas 1–3 [inferido].
                            ["nota"] = ReportesFrx.UnirNotas(Texto(f, "nota1"), Texto(f, "nota2"), Texto(f, "nota3")),
                        })
                        .ToList();
                    var titulo = filas.Count == 0 ? $"[{filtro.Suplidor}]" : $"{Texto(filas[0], "suplidor")} [{filtro.Suplidor}]";
                    var grupo = ReporteBuilder.Grupo(titulo, filas.Count == 0 ? string.Empty : Texto(filas[0], "direccion"), filas, ColumnasHistorialRegistros);
                    return ReporteBuilder.Crear("73", "Listado de registro de factura", ReporteBuilder.Rango(filtro), ColumnasHistorialRegistros, [grupo])
                        with { Formato = "cxprephistorialsuplidor004" };
                });
            }

            default:
                return Result<ReporteTabular>.Failure(CxpProcesosRules.Invalido("Formato de historial no válido."));
        }
    }

    // cxprepmovimientos_suplidor001. Los rótulos «Crédito»/«Débito» del FRX están cruzados respecto de los campos del
    // procedimiento: bajo «Crédito» imprime «debito» (pagos y N/D) y bajo «Débito» imprime «credito» (facturas y N/C). Se replica.
    private static readonly ReporteColumna[] ColumnasMovimientosSuplidor =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("referencia", "Referencia"), new("tipo", "Tipo"),
        new("debito", "Crédito", "moneda", true), new("credito", "Débito", "moneda", true), new("pendiente", "Pendiente", "moneda", true),
        new("acumulado", "Acumulado", "moneda"),
    ];

    public async Task<Result<ReporteTabular>> SupplierMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        var desde = filtro.Desde!.Value.Date;
        var hasta = filtro.Hasta!.Value.Date;
        return await Run(async connection =>
        {
            // pa_cxp_movimientos_suplidor se llama tal cual (solo SELECT). Defectos heredados: rotula las notas tipreg 1 como
            // «NOTA DE CREDITO» (D5) y filtra el tipo de suplidor con «>=» (D7).
            var periodo = await MovimientosSuplidorAsync(connection, desde.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture),
                hasta.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture), filtro, cancellationToken);
            // Balance anterior [inferido]: el mismo procedimiento sin fecha inicial y hasta el día anterior a «Desde».
            var previos = await MovimientosSuplidorAsync(connection, string.Empty,
                desde.AddDays(-1).ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture), filtro, cancellationToken);
            var anteriores = previos.GroupBy(f => Texto(f, "codigo")).ToDictionary(
                g => g.Key,
                g => (Total: CxpProcesosRules.Redondear(g.Sum(f => ReporteBuilder.Numero(f, "credito") - ReporteBuilder.Numero(f, "debito"))),
                      Pendiente: CxpProcesosRules.Redondear(g.Sum(f => ReporteBuilder.Numero(f, "pendiente")))),
                StringComparer.Ordinal);

            var grupos = periodo
                .GroupBy(f => Texto(f, "codigo"))
                .OrderBy(g => ReporteBuilder.Numero(g.First(), "codigo"))
                .Select(g =>
                {
                    var anterior = anteriores.TryGetValue(g.Key, out var valor) ? valor : (Total: 0m, Pendiente: 0m);
                    var ordenadas = g.OrderBy(f => f["fecha"] as DateTime?).ThenBy(f => ReporteBuilder.Numero(f, "tipoRegistro")).ThenBy(f => Texto(f, "documento")).ToList();
                    // Acumulado = Σ(crédito − débito) del período, reiniciado por suplidor (variable «Acumulado» del FRX).
                    var filas = ReportesFrx.Acumular(ordenadas, "credito", "debito", 0m);
                    var primero = g.First();
                    var subtitulo = $"Tel. {Texto(primero, "telefono")} · Balance anterior: {anterior.Pendiente:N2} / {anterior.Total:N2}";
                    return ReporteBuilder.Grupo($" [{g.Key}] {Texto(primero, "suplidor")}", subtitulo, filas, ColumnasMovimientosSuplidor)
                        with { Pie = ReportesFrx.PieMovimientosSuplidor(anterior.Total, ordenadas) };
                })
                .ToList();
            var moneda = filtro.Moneda ?? 1;
            return ReporteBuilder.Crear("74", "Movimientos por suplidor", $"{ReporteBuilder.Rango(filtro)} · Moneda: {moneda}", ColumnasMovimientosSuplidor, grupos)
                with { Formato = "cxprepmovimientos_suplidor001" };
        });
    }

    private static async Task<IReadOnlyList<Fila>> MovimientosSuplidorAsync(
        System.Data.Common.DbConnection connection, string inicial, string final, ReporteFiltro filtro, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("fecha_inicial", inicial, DbType.String, size: 10);
        parameters.Add("fecha_hasta", final, DbType.String, size: 10);
        parameters.Add("codsup", filtro.Suplidor ?? 0, DbType.Int32);
        parameters.Add("codtip", (byte)Math.Clamp(filtro.TipoSuplidor ?? 0, 0, 255), DbType.Byte);
        parameters.Add("moneda", (byte)Math.Clamp(filtro.Moneda ?? 1, 0, 255), DbType.Byte);
        var filas = await connection.QueryAsync(new CommandDefinition(
            "dbo.pa_cxp_movimientos_suplidor", parameters, commandType: CommandType.StoredProcedure, commandTimeout: 120, cancellationToken: cancellationToken));
        return filas.Select(row =>
        {
            var origen = (IDictionary<string, object?>)row;
            return (Fila)new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = origen["codsup"],
                ["suplidor"] = (origen["nomsup"] as string)?.Trim() ?? string.Empty,
                ["telefono"] = (origen["telsup"] as string)?.Trim() ?? string.Empty,
                ["fecha"] = origen["fecreg"],
                ["documento"] = Convert.ToString(origen["numreg"], System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty,
                ["referencia"] = (origen["refreg"] as string)?.Trim() ?? string.Empty,
                ["tipo"] = (origen["tipo"] as string)?.Trim() ?? string.Empty,
                ["tipoRegistro"] = origen["tipo_registro"],
                ["debito"] = ReporteBuilder.Numero(origen.AsReadOnly(), "debito"),
                ["credito"] = ReporteBuilder.Numero(origen.AsReadOnly(), "credito"),
                ["pendiente"] = ReporteBuilder.Numero(origen.AsReadOnly(), "balreg"),
            };
        }).ToList();
    }

    // cxprepmovimientos001 «Movimientos por factura CxP»: Fecha, Documento, Tipo, No CK, Débito, Crédito, Pendiente, Acumulado.
    private static readonly ReporteColumna[] ColumnasMovimientosFactura =
    [
        new("fecha", "Fecha", "fecha"), new("documento", "Documento"), new("tipo", "Tipo"), new("cheque", "No CK."),
        new("debito", "Débito", "moneda", true), new("credito", "Crédito", "moneda", true), new("pendiente", "Pendiente", "moneda", true),
        new("acumulado", "Acumulado", "moneda"),
    ];

    public async Task<Result<ReporteTabular>> InvoiceMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filtro.Numero) || filtro.Numero.Trim().Length > 10)
            return Result<ReporteTabular>.Failure(CxpProcesosRules.Invalido("Indique el número de la factura (registro CxP)."));
        // Débito: pagos (monpag bruto, como pro_cxp_balance_Fecha), notas de débito y aplicaciones de adelantos;
        // crédito: la factura y las notas de crédito (semántica de pa_cxp_debcre). Acumulado = Σ(crédito − débito) activos.
        const string sql = """
            SELECT r.codsup AS codigo, RTRIM(ISNULL(s.nomsup, '')) AS suplidor, RTRIM(ISNULL(s.dirsup, '')) AS direccion, RTRIM(ISNULL(s.rncsup, '')) AS rnc
              FROM dbo.cxpdbfregistros AS r LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = r.codsup
             WHERE r.numreg = @Numero;

            SELECT u.fecha, u.documento, u.tipo, u.cheque, u.debito, u.credito, u.pendiente, u.nulo
              FROM (
                SELECT r.fecreg AS fecha, RTRIM(r.numreg) AS documento, 'FACTURA' AS tipo, '' AS cheque, CAST(0 AS decimal(18, 2)) AS debito,
                       CAST(r.totreg AS decimal(18, 2)) AS credito, CAST(r.balreg AS decimal(18, 2)) AS pendiente, r.nulo AS nulo, 1 AS orden
                  FROM dbo.cxpdbfregistros AS r WHERE r.numreg = @Numero
                UNION ALL
                SELECT p.fecpag, RTRIM(p.numpag), 'PAGO', CASE WHEN ISNULL(p.numche, 0) > 0 THEN CAST(CAST(p.numche AS decimal(18, 0)) AS varchar(20)) ELSE '' END,
                       CAST(d.monpag AS decimal(18, 2)), 0, 0, p.nulo, 2
                  FROM dbo.cxpdbfdetpagos AS d INNER JOIN dbo.cxpdbfpagos AS p ON p.numpag = d.numpag WHERE d.numreg = @Numero
                UNION ALL
                SELECT n.fecreg, RTRIM(n.numreg), CASE WHEN n.tipreg = 1 THEN 'NOTA DE DEBITO' ELSE 'NOTA DE CREDITO' END, '',
                       CASE WHEN n.tipreg = 1 THEN CAST(d.monreg AS decimal(18, 2)) ELSE 0 END, CASE WHEN n.tipreg = 1 THEN 0 ELSE CAST(d.monreg AS decimal(18, 2)) END,
                       0, n.nulo, 3
                  FROM dbo.cxpdbfdetdebcre AS d INNER JOIN dbo.cxpdbfdebcre AS n ON n.numreg = d.numreg WHERE d.numfac = @Numero
                UNION ALL
                SELECT a.fecpag, RTRIM(a.numpag), 'APLICACION ADELANTO', '', CAST(d.monpag AS decimal(18, 2)), 0, 0, a.nulo, 4
                  FROM dbo.cxpdbfdetpagos_depositos AS d INNER JOIN dbo.cxpdbfpagos_depositos AS a ON a.numpag = d.numpag WHERE d.numreg = @Numero
              ) AS u
             WHERE (@IncluirNulos = 1 OR u.nulo = 0)
             ORDER BY u.fecha, u.orden, u.documento;
            """;
        return await Run(async connection =>
        {
            using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, Parametros(filtro), commandTimeout: 120, cancellationToken: cancellationToken));
            var cabecera = (await grid.ReadAsync()).Select(Normalizar).FirstOrDefault();
            var movimientos = (await grid.ReadAsync()).Select(Normalizar).ToList();
            var filas = ReportesFrx.Acumular(movimientos, "credito", "debito", 0m);
            var titulo = cabecera is null ? filtro.Numero!.Trim() : $"{Texto(cabecera, "suplidor")} [{Texto(cabecera, "codigo")}]";
            var subtitulo = cabecera is null ? "Factura no encontrada" : $"{Texto(cabecera, "direccion")} · RNC: {Texto(cabecera, "rnc")}";
            var grupo = ReporteBuilder.Grupo(titulo, subtitulo, filas, ColumnasMovimientosFactura);
            return ReporteBuilder.Crear("74", "Movimientos por factura CxP", $"Factura {filtro.Numero!.Trim().ToUpperInvariant()}", ColumnasMovimientosFactura, [grupo])
                with { Formato = "cxprepmovimientos001" };
        });
    }

    // cxprepmenores001 «Listado de gastos menores»: Num., Fecha, NCF, Tipo de gasto, Total.
    private static readonly ReporteColumna[] ColumnasMenores =
    [
        new("numero", "Num.", "entero"), new("fecha", "Fecha", "fecha"), new("ncf", "NCF"), new("tipoGasto", "Tipo de gasto"), new("total", "Total", "moneda", true),
    ];

    // cxprepmenores01 (comprobante): cuenta, descripción y monto de cada línea de cxpdbfdetmenores.
    private static readonly ReporteColumna[] ColumnasMenoresComprobante =
    [
        new("cuenta", "Cuenta"), new("descripcion", "Descripción"), new("monto", "Monto", "moneda", true),
    ];

    public async Task<Result<ReporteTabular>> MinorExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default)
    {
        var comprobante = string.Equals(filtro.Modo, "comprobante", StringComparison.OrdinalIgnoreCase);
        if (comprobante)
        {
            if (!int.TryParse(filtro.Numero?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var numero) || numero <= 0)
                return Result<ReporteTabular>.Failure(CxpProcesosRules.Invalido("Indique el número del gasto menor."));
            const string sqlComprobante = """
                SELECT m.numreg AS numero, m.fecreg AS fecha, RTRIM(ISNULL(m.ncfreg, '')) AS ncf, RTRIM(ISNULL(g.desgas, '')) AS gasto,
                       RTRIM(ISNULL(m.notreg, '')) AS observacion, CAST(m.totreg AS decimal(18, 2)) AS total, RTRIM(ISNULL(u.nomusu, '')) AS usuario, m.nulo AS nulo
                  FROM dbo.cxpdbfmenores AS m
                  LEFT JOIN dbo.cxpdbfgastos AS g ON g.codgas = m.codgas
                  LEFT JOIN dbo.nomdbfempleados AS u ON u.CodEmp = m.codusu
                 WHERE m.numreg = @Numero;
                SELECT RTRIM(ISNULL(d.codcue, '')) AS cuenta, RTRIM(ISNULL(d.descue, '')) AS descripcion, CAST(d.monreg AS decimal(18, 2)) AS monto
                  FROM dbo.cxpdbfdetmenores AS d WHERE d.numreg = @Numero ORDER BY d.ordreg;
                """;
            return await Run(async connection =>
            {
                using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sqlComprobante, new { Numero = numero }, commandTimeout: 60, cancellationToken: cancellationToken));
                var cabecera = (await grid.ReadAsync()).Select(Normalizar).FirstOrDefault();
                var lineas = (await grid.ReadAsync()).Select(Normalizar).ToList();
                if (cabecera is null)
                    return ReporteBuilder.Crear("72", "Gastos menores", $"Registro {numero} no encontrado", ColumnasMenoresComprobante, []) with { Formato = "cxprepmenores01" };
                var grupo = ReporteBuilder.Grupo(
                    $"Registro: {numero} · Fecha: {Fecha(cabecera, "fecha")} · NCF: {Texto(cabecera, "ncf")}",
                    $"Gasto: {Texto(cabecera, "gasto")} · Observ.: {Texto(cabecera, "observacion")} · Realizado por: {Texto(cabecera, "usuario")}"
                        + (ReporteBuilder.EsNulo(cabecera) ? " · NULO" : string.Empty),
                    lineas,
                    ColumnasMenoresComprobante) with { Pie = [new ReportePie("Total", ReporteBuilder.Numero(cabecera, "total"))] };
                return ReporteBuilder.Crear("72", "Gastos menores", $"Registro {numero}", ColumnasMenoresComprobante, [grupo]) with { Formato = "cxprepmenores01" };
            });
        }

        var error = ReporteBuilder.ValidarRango(filtro, true);
        if (error is not null) return Result<ReporteTabular>.Failure(error);
        // cxpdbfmenores no tiene datos en duke/duke2 (el legacy vigente usa cajdbf*); el reporte queda operativo igualmente.
        const string sql = """
            SELECT m.numreg AS numero, m.fecreg AS fecha, RTRIM(ISNULL(m.ncfreg, '')) AS ncf, RTRIM(ISNULL(g.desgas, '')) AS tipoGasto,
                   CAST(m.totreg AS decimal(18, 2)) AS total, m.nulo AS nulo
              FROM dbo.cxpdbfmenores AS m
              LEFT JOIN dbo.cxpdbfgastos AS g ON g.codgas = m.codgas
             WHERE m.fecreg >= @Desde AND m.fecreg < DATEADD(day, 1, @Hasta) AND (@Gasto IS NULL OR m.codgas = @Gasto)
               AND (@IncluirNulos = 1 OR m.nulo = 0)
             ORDER BY m.fecreg, m.numreg;
            """;
        return await Run(async connection =>
        {
            var filas = await Rows(connection, sql, Parametros(filtro), cancellationToken);
            return ReporteBuilder.Crear("72", "Listado de gastos menores", ReporteBuilder.Rango(filtro), ColumnasMenores,
                [ReporteBuilder.Grupo(string.Empty, string.Empty, filas, ColumnasMenores)]) with { Formato = "cxprepmenores001" };
        });
    }
}
