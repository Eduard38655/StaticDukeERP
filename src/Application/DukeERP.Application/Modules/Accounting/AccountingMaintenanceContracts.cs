using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

// ---------------- 600 Catálogo de cuentas ----------------

/// <summary>Alta/modificación de cuenta. Nivel y grupo los calcula la API (nivel = nivel(padre)+1; grupo = primer dígito).</summary>
public sealed record AccountWriteCommand(string Code, string Description, string ParentCode, int Type, int Nature,
    decimal InitialDebits, decimal InitialCredits);

/// <summary>Cuenta tal como está guardada, releída bajo bloqueo.</summary>
public sealed record AccountState(string Code, string ParentCode, int Type, int Level, int Status, int Matches,
    int ActiveChildren, int AllChildren);

public sealed record AccountLevelUpdateResult(int Updated, int Unreachable);

// ---------------- 601 Tipos de transacción ----------------

/// <summary>Ver = casilla «Poder modificar y cancelar registro» (inferido); Orden = numord.</summary>
public sealed record EntryTypeWriteCommand(string Code, string Description, bool AllowEdit, int DisplayOrder);

public sealed record EntryTypeState(string Code, int Status, int Matches);

// ---------------- 602 Períodos / 629 Cierre de mes ----------------

public sealed record GeneratePeriodCommand(int Number, DateOnly StartDate);

public sealed record PeriodMonth(int Number, int Order, string Description, DateTime StartDate, DateTime EndDate, int Status);

public sealed record PeriodSetState(int Number, IReadOnlyList<PeriodMonth> Months, int ActiveFiscalCloses,
    int OverlappingMonths, int OrphanedEntries);

// ---------------- 630/631 Cierre anual: vista previa ----------------

public sealed record ClosingPreviewLine(string AccountCode, string Description, decimal Group, decimal Debit, decimal Credit);

public sealed record ClosingPreview(int Period, DateTime? StartDate, DateTime? EndDate, string ClosingAccount,
    IReadOnlyList<ClosingPreviewLine> Lines, decimal TotalDebits, decimal TotalCredits, decimal Difference,
    int OpenMonths, bool AlreadyClosed, IReadOnlyList<string> Blockers);

// ---------------- 632 Posteo de balance inicial ----------------

public sealed record OpeningBalanceLine(string AccountCode, string Description, decimal Debit, decimal Credit);

public sealed record OpeningBalancePreview(IReadOnlyList<OpeningBalanceLine> Lines, decimal TotalDebits, decimal TotalCredits,
    int ExistingOpeningEntries);

public sealed record PostOpeningBalanceCommand(DateTime Fecha, string Concepto, int CodigoUsuario);

// ---------------- 633 Pase a contabilidad (consulta) ----------------

public sealed record PendingPostingRow(string Source, string Description, DateTime Date, int Documents, decimal Amount);

public interface IAccountingMaintenanceStore
{
    Task<Result> CreateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> UpdateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> CancelAccountAsync(string code, Func<AccountState?, Result> guard, CancellationToken cancellationToken = default);
    Task<Result<AccountLevelUpdateResult>> UpdateLevelsAsync(CancellationToken cancellationToken = default);

    Task<Result> CreateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> UpdateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> CancelEntryTypeAsync(string code, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PeriodMonth>> GetPeriodMonthsAsync(CancellationToken cancellationToken = default);
    Task<Result> GeneratePeriodAsync(IReadOnlyList<PeriodMonth> months, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> DeletePeriodAsync(int number, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default);
    Task<Result> SetMonthStatusAsync(int number, int order, int status, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default);

    Task<Result<ClosingPreview>> GetClosingPreviewAsync(int period, CancellationToken cancellationToken = default);
    Task<OpeningBalancePreview> GetOpeningBalanceAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPostingRow>> GetPendingPostingsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}
