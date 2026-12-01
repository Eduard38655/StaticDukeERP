namespace DukeERP.Application.Modules.Reports;

public sealed record ReporteGraficaDto(
    string Label,
    decimal Total,
    int Facturas
);
