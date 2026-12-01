namespace DukeERP.Api.Modules.Accounting.Contracts;

public sealed record CreateFiscalCloseRequest(
    int Periodo,
    int CodigoUsuario,
    string? Observaciones);
