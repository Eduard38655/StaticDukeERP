namespace DukeERP.Domain.Modules.Accounting;

public sealed record FiscalClose(
    int Periodo,
    decimal TotalDebitos,
    decimal TotalCreditos,
    decimal SaldoFinal,
    string CuentaCierre,
    string? Observaciones);
