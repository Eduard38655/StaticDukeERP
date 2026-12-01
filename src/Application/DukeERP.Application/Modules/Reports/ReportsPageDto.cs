namespace DukeERP.Application.Modules.Reports;

public sealed record ReportsPageDto(
    IReadOnlyList<ReporteDto> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages,
    CalculosVentasDto Calculos,
    IReadOnlyList<ReporteGraficaDto> Chart,
    ReportesFiltrosDto Filters
);
