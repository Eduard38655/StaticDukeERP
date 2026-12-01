namespace DukeERP.Application.Modules.Reports;

public sealed record ReporteDto(
    string Numfac,
    string? Reffac,
    DateTime Fecfac,
    decimal Totfac,
    int Estado,
    decimal Itbis,
    decimal Subtotal,
    string? Cliente,
    string? Empleado

    );
