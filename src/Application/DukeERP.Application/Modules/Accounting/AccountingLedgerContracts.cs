using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

/// <summary>654 Diario general paginado: sin tope de documentos; el cliente recorre todas las páginas.</summary>
public sealed record AccountingJournalReportPage(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<AccountingJournalDetail> Documents, int Page, int PageSize, int TotalItems, int TotalPages,
    decimal TotalDebits, decimal TotalCredits);

/// <summary>Filtro común de 652/653/655: rango de fechas civiles y rango opcional de cuentas.</summary>
public sealed record AccountingLedgerFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string? AccountFrom { get; init; }
    public string? AccountTo { get; init; }
    public int? Level { get; init; }
    public bool IncludeZero { get; init; }
    /// <summary>655 resumida (conrepactividad003): una línea por cuenta y acumulado sin naturaleza.</summary>
    public bool Summary { get; init; }

    public Error? Validate() => From < new DateOnly(1753, 1, 1) || To >= DateOnly.MaxValue || From > To
        || To.DayNumber - From.DayNumber > 3660 || AccountFrom?.Trim().Length > 25 || AccountTo?.Trim().Length > 25
        || Level is < 1 or > 20
        || (!string.IsNullOrWhiteSpace(AccountFrom) && !string.IsNullOrWhiteSpace(AccountTo)
            && string.CompareOrdinal(AccountFrom.Trim(), AccountTo.Trim()) > 0)
        ? Error.Validation("Accounting.InvalidFilter", "Revise el rango de fechas (máximo 10 años), el rango de cuentas y el nivel.")
        : null;
}

/// <summary>Renglón de balanza de comprobación (652).</summary>
public sealed record TrialBalanceRow(string Code, string Description, string ParentCode, int Level, decimal Type,
    decimal Nature, decimal Group, decimal PreviousBalance, decimal Debits, decimal Credits, decimal Balance);

/// <summary>Totales = SUM(IIF(tipcue=2, debmes/cremes, 0)) del FRX conrepbalanza: solo cuentas auxiliares.</summary>
public sealed record TrialBalanceReport(DateTime GeneratedAt, DateOnly From, DateOnly To, IReadOnlyList<TrialBalanceRow> Rows,
    decimal TotalDebits, decimal TotalCredits, IReadOnlyList<string> Warnings);

/// <summary>Movimiento de una cuenta (653 Mayor y 655 Actividad).</summary>
public sealed record LedgerMovement(DateTime Date, string Number, string Type, string Reference, string Ncf, string Concept,
    decimal Debit, decimal Credit, decimal RunningBalance);

public sealed record LedgerAccount(string Code, string Description, decimal Nature, decimal PreviousBalance,
    IReadOnlyList<LedgerMovement> Movements, decimal Debits, decimal Credits, decimal FinalBalance);

public sealed record GeneralLedgerReport(DateTime GeneratedAt, DateOnly From, DateOnly To, IReadOnlyList<LedgerAccount> Accounts,
    decimal TotalDebits, decimal TotalCredits, bool Summary, IReadOnlyList<string> Warnings);

public interface IAccountingLedgerQueries
{
    Task<Result<AccountingJournalReportPage>> GetJournalPageAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default);
    Task<Result<TrialBalanceReport>> GetTrialBalanceAsync(AccountingLedgerFilter filter, CancellationToken cancellationToken = default);
    Task<Result<GeneralLedgerReport>> GetGeneralLedgerAsync(AccountingLedgerFilter filter, CancellationToken cancellationToken = default);
}
