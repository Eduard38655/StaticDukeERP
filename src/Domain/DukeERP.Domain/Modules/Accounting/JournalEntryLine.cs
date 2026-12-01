namespace DukeERP.Domain.Modules.Accounting;

public sealed record JournalEntryLine(
    string Cuenta,
    decimal Debito,
    decimal Credito,
    int Orden);
