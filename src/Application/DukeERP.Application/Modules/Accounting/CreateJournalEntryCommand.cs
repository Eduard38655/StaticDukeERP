using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public sealed record CreateJournalEntryCommand(
    DateTime Fecha,
    string Referencia,
    string TipoEntrada,
    string Concepto,
    string? Concepto2,
    string? Concepto3,
    string? NumeroNcf,
    int CodigoUsuario,
    IReadOnlyList<JournalEntryLine> Lineas);
