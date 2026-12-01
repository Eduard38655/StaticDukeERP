using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.CxpReportes;

/// <summary>Tipo de dato de una columna: texto, fecha, moneda, entero o porcentaje.</summary>
public sealed record ReporteColumna(string Clave, string Titulo, string Tipo = "texto", bool Total = false);

/// <summary>Línea de pie (etiqueta + importe; Tipo «moneda» o «porcentaje») como «Bal. Anterior», «Más Facturas» o «% 1 a 15» de los FRX.</summary>
public sealed record ReportePie(string Etiqueta, decimal Valor, string Tipo = "moneda");

public sealed record ReporteGrupo(
    string Titulo,
    string Subtitulo,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Filas,
    IReadOnlyDictionary<string, decimal> Totales,
    int Conteo)
{
    /// <summary>Pie del grupo (banda «group footer» del FRX) con importes que no son la suma de una columna.</summary>
    public IReadOnlyList<ReportePie> Pie { get; init; } = [];
}

/// <summary>
/// Reporte tabular que replica columnas, agrupaciones y totales de los FRX legacy (cxprep*, banrep*).
/// Las filas anuladas llevan la clave «_nulo» = true y no suman en los totales (IIf(Nulo=0, …) en los FRX).
/// </summary>
public sealed record ReporteTabular(
    string Codigo,
    string Titulo,
    string Subtitulo,
    IReadOnlyList<ReporteColumna> Columnas,
    IReadOnlyList<ReporteGrupo> Grupos,
    IReadOnlyDictionary<string, decimal> Totales,
    int Conteo,
    IReadOnlyList<ReporteGrupo> Resumen)
{
    /// <summary>Nombre del FRX legacy cuyo diseño reproduce (trazabilidad: p. ej. «cxprepsuplidores002»).</summary>
    public string Formato { get; init; } = string.Empty;

    /// <summary>Pie del reporte (banda «summary» del FRX): porcentajes, balance anterior, etc.</summary>
    public IReadOnlyList<ReportePie> Pie { get; init; } = [];
}

public sealed record ReporteFiltro
{
    public DateTime? Desde { get; init; }
    public DateTime? Hasta { get; init; }
    public int? Suplidor { get; init; }
    public int? TipoSuplidor { get; init; }
    public int? Gasto { get; init; }
    public int? Moneda { get; init; }
    public int? Cuenta { get; init; }
    public int? Tipo { get; init; }
    public string? Modo { get; init; }
    public string? Search { get; init; }
    public bool IncluirNulos { get; init; } = true;

    /// <summary>Orden de listados de suplidores: «codigo» (defecto) o «nombre».</summary>
    public string? Orden { get; init; }

    /// <summary>Número de documento para formatos de un solo documento (factura CxP, gasto menor, nota de caja chica).</summary>
    public string? Numero { get; init; }
}

public interface ICxpBancosReports
{
    Task<Result<ReporteTabular>> SuppliersAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> InvoiceRecordsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> PendingAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> StatementAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> PaymentsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> NotesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> ExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> BankMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> CheckRequestsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<ReporteTabular>> ChecksAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>Historial de suplidor (cxprephistorialsuplidor001–004): estado, pendientes, pagos o registros de un suplidor.</summary>
    Task<Result<ReporteTabular>> SupplierHistoryAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>Movimientos por suplidor (cxprepmovimientos_suplidor001) sobre pa_cxp_movimientos_suplidor.</summary>
    Task<Result<ReporteTabular>> SupplierMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>Movimientos de una factura CxP (cxprepmovimientos001): factura, pagos, notas y aplicaciones.</summary>
    Task<Result<ReporteTabular>> InvoiceMovementsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>Gastos menores de cxpdbfmenores (cxprepmenores001 listado, cxprepmenores01 comprobante).</summary>
    Task<Result<ReporteTabular>> MinorExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);
}

/// <summary>Reportes de caja chica (C:\Sistema_SPS\Reports\CajaChica, tablas cajdbf* y vistas View_caj*).</summary>
public interface ICajaChicaReports
{
    /// <summary>cajrepgastos001 (listado) / cajrepgastos002 (detallado) sobre View_cajdbfgastos.</summary>
    Task<Result<ReporteTabular>> ExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>cajrepregistros001–003 (registros de facturas) y cajrepregistros004 (gastos por factura).</summary>
    Task<Result<ReporteTabular>> InvoicesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>cajreprEPOSICION001 (listado) / cajreprEPOSICION002 (detallado) sobre View_caj_reposicion.</summary>
    Task<Result<ReporteTabular>> ReplenishmentsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);

    /// <summary>cajrepdebcre01: notas de crédito de caja chica (View_caj_detalle_debcre).</summary>
    Task<Result<ReporteTabular>> CreditNotesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default);
}
