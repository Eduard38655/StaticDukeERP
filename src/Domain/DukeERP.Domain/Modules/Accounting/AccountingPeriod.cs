namespace DukeERP.Domain.Modules.Accounting;

public sealed record AccountingPeriod(
    int Anio,
    int Mes,
    string Descripcion,
    DateTime FechaInicio,
    DateTime FechaFin,
    PeriodStatus Estado);
