using System.Globalization;
using DukeERP.Application.Modules.CxpProcesos;
using Fila = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace DukeERP.Application.Modules.CxpReportes;

/// <summary>
/// Cálculos de pie y acumulados de los FRX de CxP, Bancos y Caja chica (puros, sin SQL, verificables con pruebas).
/// Cada método cita el FRX cuya expresión reproduce.
/// </summary>
public static class ReportesFrx
{
    /// <summary>Tramos de antigüedad en el orden del FRX.</summary>
    public static readonly (string Clave, string Titulo)[] Tramos =
    [
        ("de1a15", "1 a 15"), ("de16a30", "16 a 30"), ("de31a45", "31 a 45"), ("de46a60", "46 a 60"), ("de61a90", "61 a 90"), ("mas90", "Más de 90"),
    ];

    /// <summary>
    /// cxprepantigueda001: <c>str(round((totXX / totcxc) * 100, 2), 6, 2) + " %"</c> por tramo y «100 %» del balance.
    /// Con balance total cero el FRX dividiría entre cero; aquí cada tramo vale 0.
    /// </summary>
    public static IReadOnlyList<ReportePie> PorcentajesAntiguedad(IReadOnlyDictionary<string, decimal> totales)
    {
        var total = totales.TryGetValue("balance", out var valor) ? valor : 0m;
        var pie = Tramos
            .Select(t => new ReportePie($"% {t.Titulo}", total == 0 ? 0m : Math.Round((totales.GetValueOrDefault(t.Clave) / total) * 100m, 2, MidpointRounding.AwayFromZero), "porcentaje"))
            .ToList();
        pie.Add(new ReportePie("% Balance", total == 0 ? 0m : 100m, "porcentaje"));
        return pie;
    }

    /// <summary>
    /// Acumulado fila a fila: <c>inicial + Σ(mas − menos)</c>. Las filas anuladas muestran el acumulado vigente y no lo
    /// alteran (variables <c>IIf(Nulo=0, …, 0)</c> de banrepregistros / cxprepestado).
    /// </summary>
    public static IReadOnlyList<Fila> Acumular(IEnumerable<Fila> filas, string mas, string menos, decimal inicial, string clave = "acumulado")
    {
        var acumulado = inicial;
        var resultado = new List<Fila>();
        foreach (var fila in filas)
        {
            if (!ReporteBuilder.EsNulo(fila))
                acumulado += ReporteBuilder.Numero(fila, mas) - ReporteBuilder.Numero(fila, menos);
            resultado.Add(new Dictionary<string, object?>(fila, StringComparer.Ordinal) { [clave] = CxpProcesosRules.Redondear(acumulado) });
        }

        return resultado;
    }

    /// <summary>cxprepestado001: «Bal. Anterior / Más Créditos / Menos Débitos / Balance».</summary>
    public static IReadOnlyList<ReportePie> PieEstadoCuenta(decimal anterior, decimal creditos, decimal debitos) =>
    [
        new("Bal. anterior", CxpProcesosRules.Redondear(anterior)),
        new("Más créditos", CxpProcesosRules.Redondear(creditos)),
        new("Menos débitos", CxpProcesosRules.Redondear(debitos)),
        new("Balance", CxpProcesosRules.Redondear(anterior + creditos - debitos)),
    ];

    /// <summary>
    /// cxprepmovimientos_suplidor001 (por suplidor): nFactura = Σ crédito de tipo_registro 1, nPago = Σ débito de 2,
    /// nMenos = Σ crédito de 3 (rotulado «Más Notas Crédito»), nMas = Σ débito de 4 (rotulado «Menos Notas de Débito»),
    /// Acumulado = Σ(crédito − débito) del período. El FRX imprime ese acumulado como «Balance» sin sumar el anterior;
    /// «Balance con anterior» es una línea adicional [inferida].
    /// </summary>
    public static IReadOnlyList<ReportePie> PieMovimientosSuplidor(decimal anterior, IEnumerable<Fila> filas)
    {
        var lista = filas.Where(f => !ReporteBuilder.EsNulo(f)).ToList();
        decimal Suma(int tipo, string clave) => CxpProcesosRules.Redondear(lista
            .Where(f => (int)ReporteBuilder.Numero(f, "tipoRegistro") == tipo)
            .Sum(f => ReporteBuilder.Numero(f, clave)));
        var periodo = CxpProcesosRules.Redondear(lista.Sum(f => ReporteBuilder.Numero(f, "credito") - ReporteBuilder.Numero(f, "debito")));
        return
        [
            new("Bal. anterior", CxpProcesosRules.Redondear(anterior)),
            new("Más facturas", Suma(1, "credito")),
            new("Menos pagos", Suma(2, "debito")),
            new("Más notas crédito", Suma(3, "credito")),
            new("Menos notas de débito", Suma(4, "debito")),
            new("Balance", periodo),
            new("Balance con anterior", CxpProcesosRules.Redondear(anterior + periodo)),
        ];
    }

    /// <summary>
    /// «TOTALES POR TIPO DE GASTO» (CXPREPREGISTROS001, cajrepregistros002/003): Σ monto e ITBIS por código de gasto,
    /// sin anulados. Se devuelve como resumen (grupos sin filas).
    /// </summary>
    public static IReadOnlyList<ReporteGrupo> TotalesPorGasto(
        IReadOnlyList<Fila> filas,
        IReadOnlyList<ReporteColumna> columnas,
        string claveGasto = "gasto",
        string claveDescripcion = "gastoDescripcion") =>
        ReporteBuilder.Agrupar(
                filas.Where(f => !ReporteBuilder.EsNulo(f)).OrderBy(f => ReporteBuilder.Numero(f, claveGasto)).ToList(),
                f => Texto(f, claveGasto),
                f => $"{ReporteBuilder.Numero(f, claveGasto):00} · {Texto(f, claveDescripcion)}",
                _ => "Totales por tipo de gasto",
                columnas)
            .Select(g => g with { Filas = [] })
            .ToList();

    /// <summary>
    /// banrepregistros004 «Resumen de movimientos por Cuenta»: Bal. anterior, Σ débitos y Σ créditos activos y
    /// Balance = anterior + débitos − créditos [inferido: el FRX imprime la suma de «Balanceo»].
    /// </summary>
    public static Fila ResumenCuenta(string cuenta, decimal anterior, IEnumerable<Fila> movimientos)
    {
        var activos = movimientos.Where(m => !ReporteBuilder.EsNulo(m)).ToList();
        var debitos = CxpProcesosRules.Redondear(activos.Sum(m => ReporteBuilder.Numero(m, "debito")));
        var creditos = CxpProcesosRules.Redondear(activos.Sum(m => ReporteBuilder.Numero(m, "credito")));
        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["cuenta"] = cuenta,
            ["anterior"] = CxpProcesosRules.Redondear(anterior),
            ["debito"] = debitos,
            ["credito"] = creditos,
            ["balance"] = CxpProcesosRules.Redondear(anterior + debitos - creditos),
        };
    }

    /// <summary>Texto de una celda (recortado); cadena vacía si no existe.</summary>
    public static string Texto(Fila fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null ? Convert.ToString(valor, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty : string.Empty;

    /// <summary>Fecha corta dd/MM/yyyy de una celda, o cadena vacía.</summary>
    public static string Fecha(Fila fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is DateTime fecha ? fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>Concatenación de las notas 1–3 (Alltrim(NotRe1) + " " + Alltrim(Notre2) + " " + Alltrim(Notre3)).</summary>
    public static string UnirNotas(params string?[] notas) =>
        string.Join(" ", notas.Select(n => n?.Trim()).Where(n => !string.IsNullOrEmpty(n)));
}
