namespace DukeERP.Domain.Modules.Accounting;

public enum PeriodStatus
{
    Activo = 0,
    Cerrado = 1
}

public enum JournalEntryStatus
{
    Registrado = 0,
    Anulado = 1
}

public enum PeriodLookupStatus
{
    Activo = 0,
    Cerrado = 1,
    NoExiste = -1
}
