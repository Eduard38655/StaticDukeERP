namespace DukeERP.Application.Modules.Accounting;

public sealed record CreateFiscalCloseCommand(
    int Periodo,
    int CodigoUsuario,
    string? Observaciones);
