using System.Globalization;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.CxpReportes;

/// <summary>Agrupación y totales de reportes (pura, sin SQL) para que sea verificable con pruebas.</summary>
public static class ReporteBuilder
{
    public const string ClaveNulo = "_nulo";

    public static Error? ValidarRango(ReporteFiltro filtro, bool requiereRango)
    {
        if (requiereRango && (filtro.Desde is null || filtro.Hasta is null))
            return Error.Validation("Reportes.Rango", "Indique la fecha inicial y final.");
        if (filtro.Desde is { } desde && filtro.Hasta is { } hasta)
        {
            if (desde.Date > hasta.Date) return Error.Validation("Reportes.Rango", "La fecha inicial no puede ser posterior a la final.");
            if ((hasta - desde).TotalDays > 3700) return Error.Validation("Reportes.Rango", "El rango no puede exceder 10 años.");
        }

        if (filtro.Search?.Length > 100) return Error.Validation("Reportes.Busqueda", "La búsqueda es demasiado larga.");
        return null;
    }

    public static bool EsNulo(IReadOnlyDictionary<string, object?> fila) =>
        fila.TryGetValue(ClaveNulo, out var valor) && valor is true;

    public static decimal Numero(IReadOnlyDictionary<string, object?> fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null
            ? Convert.ToDecimal(valor, CultureInfo.InvariantCulture)
            : 0m;

    public static IReadOnlyDictionary<string, decimal> Totales(IEnumerable<IReadOnlyDictionary<string, object?>> filas, IEnumerable<ReporteColumna> columnas)
    {
        var activas = filas.Where(f => !EsNulo(f)).ToList();
        return columnas.Where(c => c.Total).ToDictionary(
            c => c.Clave,
            c => CxpProcesosRules.Redondear(activas.Sum(f => Numero(f, c.Clave))));
    }

    public static ReporteGrupo Grupo(string titulo, string subtitulo, IReadOnlyList<IReadOnlyDictionary<string, object?>> filas, IReadOnlyList<ReporteColumna> columnas) =>
        new(titulo, subtitulo, filas, Totales(filas, columnas), filas.Count(f => !EsNulo(f)));

    public static IReadOnlyList<ReporteGrupo> Agrupar(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> filas,
        Func<IReadOnlyDictionary<string, object?>, string> clave,
        Func<IReadOnlyDictionary<string, object?>, string> titulo,
        Func<IReadOnlyDictionary<string, object?>, string> subtitulo,
        IReadOnlyList<ReporteColumna> columnas) =>
        filas
            .GroupBy(clave, StringComparer.Ordinal)
            .Select(g => Grupo(titulo(g.First()), subtitulo(g.First()), g.ToList(), columnas))
            .ToList();

    public static ReporteTabular Crear(
        string codigo,
        string titulo,
        string subtitulo,
        IReadOnlyList<ReporteColumna> columnas,
        IReadOnlyList<ReporteGrupo> grupos,
        IReadOnlyList<ReporteGrupo>? resumen = null)
    {
        var filas = grupos.SelectMany(g => g.Filas).ToList();
        return new ReporteTabular(codigo, titulo, subtitulo, columnas, grupos, Totales(filas, columnas), filas.Count(f => !EsNulo(f)), resumen ?? []);
    }

    /// <summary>
    /// Antigüedad de saldos (cxprepcxp002 / cxprepantigueda001): tramos 1-15, 16-30, 31-45, 46-60, 61-90 y más de 90
    /// días desde la fecha del registro hasta la fecha de corte (DATEDIFF(day, fecreg, @AlaFecha) de pro_cxp_balance_Fecha).
    /// </summary>
    public static string Tramo(int dias) => dias switch
    {
        <= 15 => "de1a15",
        <= 30 => "de16a30",
        <= 45 => "de31a45",
        <= 60 => "de46a60",
        <= 90 => "de61a90",
        _ => "mas90",
    };

    public static string Rango(ReporteFiltro filtro) =>
        filtro.Desde is { } desde && filtro.Hasta is { } hasta
            ? $"Desde {desde:dd/MM/yyyy} Hasta {hasta:dd/MM/yyyy}"
            : filtro.Hasta is { } corte ? $"Al {corte:dd/MM/yyyy}" : "Todas las fechas";
}
