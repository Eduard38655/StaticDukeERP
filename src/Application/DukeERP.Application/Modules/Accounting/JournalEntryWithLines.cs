using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public sealed record JournalEntryWithLines(
    JournalEntry Entry,
    IReadOnlyList<JournalEntryLine> Lines);
