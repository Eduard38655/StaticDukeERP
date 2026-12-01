namespace DukeERP.Api.Modules.Accounting.Contracts;

public sealed record JournalEntryLineRequest(
    string Cuenta,
    decimal Debito,
    decimal Credito,
    int Orden);
