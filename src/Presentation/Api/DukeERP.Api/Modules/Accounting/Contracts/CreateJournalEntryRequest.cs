namespace DukeERP.Api.Modules.Accounting.Contracts;

public sealed record CreateJournalEntryRequest(
    DateTime Fecha,
    string Referencia,
    string TipoEntrada,
    string Concepto,
    string? Concepto2,
    string? Concepto3,
    string? NumeroNcf,
    int CodigoUsuario,
    IReadOnlyList<JournalEntryLineRequest> Lineas);
