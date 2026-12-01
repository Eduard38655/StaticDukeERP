namespace DukeERP.Domain.Modules.Accounting;

public sealed record JournalEntry(
    string Numero,
    DateTime Fecha,
    string Referencia,
    string Concepto,
    decimal Debitos,
    decimal Creditos,
    JournalEntryStatus Estado);
