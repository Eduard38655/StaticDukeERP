namespace DukeERP.Application.Modules.Reports;

public sealed record ReportesFiltrosDto(
  string Period,
    DateTime FromDate,
    DateTime ToDate
);
