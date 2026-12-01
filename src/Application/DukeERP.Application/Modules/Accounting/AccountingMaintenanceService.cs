using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public interface IAccountingMaintenance
{
    Task<Result> CreateAccountAsync(AccountWriteCommand command, CancellationToken cancellationToken = default);
    Task<Result> UpdateAccountAsync(AccountWriteCommand command, CancellationToken cancellationToken = default);
    Task<Result> CancelAccountAsync(string code, CancellationToken cancellationToken = default);
    Task<Result<AccountLevelUpdateResult>> UpdateLevelsAsync(CancellationToken cancellationToken = default);

    Task<Result> CreateEntryTypeAsync(EntryTypeWriteCommand command, CancellationToken cancellationToken = default);
    Task<Result> UpdateEntryTypeAsync(EntryTypeWriteCommand command, CancellationToken cancellationToken = default);
    Task<Result> CancelEntryTypeAsync(string code, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<PeriodMonth>>> PreviewPeriodAsync(GeneratePeriodCommand command, CancellationToken cancellationToken = default);
    Task<Result> GeneratePeriodAsync(GeneratePeriodCommand command, CancellationToken cancellationToken = default);
    Task<Result> DeletePeriodAsync(int number, CancellationToken cancellationToken = default);
    Task<Result> CloseMonthAsync(int number, int order, CancellationToken cancellationToken = default);
    Task<Result> ReopenMonthAsync(int number, int order, CancellationToken cancellationToken = default);

    Task<Result<ClosingPreview>> GetClosingPreviewAsync(int period, CancellationToken cancellationToken = default);
    Task<OpeningBalancePreview> GetOpeningBalanceAsync(CancellationToken cancellationToken = default);
    Task<Result<string>> PostOpeningBalanceAsync(PostOpeningBalanceCommand command, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<PendingPostingRow>>> GetPendingPostingsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reglas de 600/601/602/629/630/632/633. No hay SP de mantenimiento: la infraestructura escribe con Dapper
/// en transacción + bloqueo de aplicación y ejecuta estas guardas sobre el estado releído.
/// </summary>
public sealed class AccountingMaintenanceService(IAccountingMaintenanceStore store, IAccountingQueries queries, IJournalEntryWriter writer)
    : IAccountingMaintenance
{
    public const string OpeningBalanceType = "BI";
    private static readonly string[] Months = ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto",
        "Septiembre", "Octubre", "Noviembre", "Diciembre"];

    // ---------------- 600 ----------------

    public Task<Result> CreateAccountAsync(AccountWriteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var normalized = Normalize(command);
        if (ValidateAccount(normalized) is { } invalid) return Task.FromResult(Result.Failure(invalid));
        return store.CreateAccountAsync(normalized, (existing, parent) =>
        {
            if (existing is not null) return Result.Failure(Error.Conflict("Accounting.AccountExists", "Ya existe una cuenta con ese código."));
            return ParentRule(normalized, parent);
        }, cancellationToken);
    }

    public Task<Result> UpdateAccountAsync(AccountWriteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var normalized = Normalize(command);
        if (ValidateAccount(normalized) is { } invalid) return Task.FromResult(Result.Failure(invalid));
        return store.UpdateAccountAsync(normalized, (existing, parent) =>
        {
            if (existing is null) return Result.Failure(Error.NotFound("Accounting.AccountNotFound", "No se encontró la cuenta."));
            if (existing.Matches > 1) return Result.Failure(Ambiguous());
            if (existing.Status != 0) return Result.Failure(Error.Conflict("Accounting.AccountCancelled", "La cuenta está anulada."));
            if (normalized.Type == 2 && existing.AllChildren > 0)
                return Result.Failure(Error.Conflict("Accounting.AccountHasChildren", "Una cuenta con subcuentas debe ser de control."));
            return ParentRule(normalized, parent);
        }, cancellationToken);
    }

    public Task<Result> CancelAccountAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 25) return Task.FromResult(Result.Failure(InvalidAccount("El código de la cuenta no es válido.")));
        return store.CancelAccountAsync(code.Trim(), existing =>
        {
            if (existing is null) return Result.Failure(Error.NotFound("Accounting.AccountNotFound", "No se encontró la cuenta."));
            if (existing.Matches > 1) return Result.Failure(Ambiguous());
            if (existing.Status != 0) return Result.Failure(Error.Conflict("Accounting.AccountCancelled", "La cuenta ya está anulada."));
            if (existing.ActiveChildren > 0)
                return Result.Failure(Error.Conflict("Accounting.AccountHasChildren", "Anule primero las subcuentas activas."));
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result<AccountLevelUpdateResult>> UpdateLevelsAsync(CancellationToken cancellationToken = default) =>
        store.UpdateLevelsAsync(cancellationToken);

    private static AccountWriteCommand Normalize(AccountWriteCommand command) => command with
    {
        Code = command.Code?.Trim() ?? "", Description = command.Description?.Trim() ?? "", ParentCode = command.ParentCode?.Trim() ?? ""
    };

    private static Error? ValidateAccount(AccountWriteCommand command)
    {
        if (command.Code.Length is 0 or > 25 || !char.IsAsciiDigit(command.Code[0]) || command.Code.Any(c => !(char.IsAsciiDigit(c) || c == '.')))
            return InvalidAccount("El código admite dígitos y puntos (máximo 25) y empieza por el dígito del grupo.");
        if (command.Description.Length is 0 or > 70) return InvalidAccount("La descripción es obligatoria (máximo 70 caracteres).");
        if (command.Type is not (1 or 2)) return InvalidAccount("El tipo debe ser 1 (control) o 2 (auxiliar).");
        if (command.Nature is not (1 or 2)) return InvalidAccount("La naturaleza debe ser 1 (deudora) o 2 (acreedora).");
        if (command.ParentCode.Length > 25 || command.ParentCode == command.Code) return InvalidAccount("La cuenta control no es válida.");
        if (command.InitialDebits < 0 || command.InitialCredits < 0 || decimal.Round(command.InitialDebits, 2) != command.InitialDebits
            || decimal.Round(command.InitialCredits, 2) != command.InitialCredits || command.InitialDebits >= 10_000_000_000_000_000m
            || command.InitialCredits >= 10_000_000_000_000_000m)
            return InvalidAccount("Los saldos iniciales deben ser positivos o cero, con dos decimales como máximo.");
        if (command.ParentCode.Length > 0 && !command.Code.StartsWith(command.ParentCode, StringComparison.Ordinal))
            return InvalidAccount("El código de la cuenta debe comenzar con el código de su cuenta control.");
        return null;
    }

    private static Result ParentRule(AccountWriteCommand command, AccountState? parent)
    {
        if (command.ParentCode.Length == 0) return Result.Success();
        if (parent is null) return Result.Failure(InvalidAccount("La cuenta control no existe."));
        if (parent.Matches > 1) return Result.Failure(Ambiguous());
        if (parent.Status != 0) return Result.Failure(InvalidAccount("La cuenta control está anulada."));
        if (parent.Type != 1) return Result.Failure(InvalidAccount("La cuenta control debe ser de tipo control (1)."));
        return Result.Success();
    }

    /// <summary>Nivel = nivel(padre)+1 (raíz 1) y grupo = primer dígito del código; verificado sin discrepancias en datos.</summary>
    public static (int Level, int Group) Derive(AccountWriteCommand command, AccountState? parent) =>
        (parent is null ? 1 : parent.Level + 1, command.Code[0] - '0');

    // ---------------- 601 ----------------

    public Task<Result> CreateEntryTypeAsync(EntryTypeWriteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var normalized = Normalize(command);
        if (ValidateType(normalized) is { } invalid) return Task.FromResult(Result.Failure(invalid));
        return store.CreateEntryTypeAsync(normalized, existing => existing is null ? Result.Success()
            : Result.Failure(Error.Conflict("Accounting.EntryTypeExists", "Ya existe un tipo de transacción con ese código.")), cancellationToken);
    }

    public Task<Result> UpdateEntryTypeAsync(EntryTypeWriteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var normalized = Normalize(command);
        if (ValidateType(normalized) is { } invalid) return Task.FromResult(Result.Failure(invalid));
        return store.UpdateEntryTypeAsync(normalized, ExistingType, cancellationToken);
    }

    public Task<Result> CancelEntryTypeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 2) return Task.FromResult(Result.Failure(InvalidType("El código del tipo no es válido.")));
        return store.CancelEntryTypeAsync(code.Trim().ToUpperInvariant(), ExistingType, cancellationToken);
    }

    private static Result ExistingType(EntryTypeState? existing) => existing switch
    {
        null => Result.Failure(Error.NotFound("Accounting.EntryTypeNotFound", "No se encontró el tipo de transacción.")),
        { Matches: > 1 } => Result.Failure(Ambiguous()),
        { Status: not 0 } => Result.Failure(Error.Conflict("Accounting.EntryTypeCancelled", "El tipo de transacción está anulado.")),
        _ => Result.Success()
    };

    private static EntryTypeWriteCommand Normalize(EntryTypeWriteCommand command) => command with
    {
        Code = command.Code?.Trim().ToUpperInvariant() ?? "", Description = command.Description?.Trim() ?? ""
    };

    private static Error? ValidateType(EntryTypeWriteCommand command)
    {
        if (command.Code.Length != 2 || !command.Code.All(char.IsAsciiLetterOrDigit)) return InvalidType("El código debe tener dos letras o dígitos.");
        if (command.Description.Length is 0 or > 70) return InvalidType("La descripción es obligatoria (máximo 70 caracteres).");
        if (command.DisplayOrder is < 0 or > 999) return InvalidType("El orden debe estar entre 0 y 999.");
        return null;
    }

    // ---------------- 602 / 629 ----------------

    /// <summary>«Procesar»: 12 meses consecutivos desde el mes de la fecha inicial (Ordper = posición, desper = mes en español).</summary>
    public static IReadOnlyList<PeriodMonth> BuildPeriod(GeneratePeriodCommand command)
    {
        var first = new DateTime(command.StartDate.Year, command.StartDate.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return Enumerable.Range(0, 12).Select(index =>
        {
            var start = first.AddMonths(index);
            return new PeriodMonth(command.Number, index + 1, Months[start.Month - 1], start, start.AddMonths(1).AddDays(-1), 0);
        }).ToArray();
    }

    public Task<Result<IReadOnlyList<PeriodMonth>>> PreviewPeriodAsync(GeneratePeriodCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Task.FromResult(PeriodInputError(command) is { } error
            ? Result<IReadOnlyList<PeriodMonth>>.Failure(error)
            : Result<IReadOnlyList<PeriodMonth>>.Success(BuildPeriod(command)));
    }

    public Task<Result> GeneratePeriodAsync(GeneratePeriodCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (PeriodInputError(command) is { } error) return Task.FromResult(Result.Failure(error));
        return store.GeneratePeriodAsync(BuildPeriod(command), state =>
        {
            if (state.Months.Count > 0) return Result.Failure(Error.Conflict("Accounting.PeriodExists", "Ya existe un período con ese número."));
            // Diferencia deliberada: el legacy permitió períodos solapados (la función de estado toma una fila arbitraria).
            if (state.OverlappingMonths > 0)
                return Result.Failure(Error.Conflict("Accounting.PeriodOverlap", "Las fechas se solapan con otro período registrado."));
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result> DeletePeriodAsync(int number, CancellationToken cancellationToken = default)
    {
        if (number <= 0) return Task.FromResult(Result.Failure(InvalidPeriod("El número de período no es válido.")));
        return store.DeletePeriodAsync(number, state =>
        {
            if (state.Months.Count == 0) return Result.Failure(Error.NotFound("Accounting.PeriodNotFound", "No se encontró el período."));
            if (state.Months.Any(month => month.Status != 0))
                return Result.Failure(Error.Conflict("Accounting.PeriodHasClosedMonths", "El período tiene meses cerrados y no puede borrarse."));
            if (state.ActiveFiscalCloses > 0)
                return Result.Failure(Error.Conflict("Accounting.PeriodClosed", "El período tiene un cierre fiscal registrado."));
            if (state.OrphanedEntries > 0)
                return Result.Failure(Error.Conflict("Accounting.PeriodHasEntries",
                    "Hay asientos en esas fechas que quedarían sin período contable. No se puede borrar."));
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result> CloseMonthAsync(int number, int order, CancellationToken cancellationToken = default)
    {
        if (number <= 0 || order is < 1 or > 12) return Task.FromResult(Result.Failure(InvalidPeriod("Indique el período y el mes (1 a 12).")));
        return store.SetMonthStatusAsync(number, order, 1, state =>
        {
            var month = state.Months.SingleOrDefault(item => item.Order == order);
            if (month is null) return Result.Failure(Error.NotFound("Accounting.PeriodNotFound", "No se encontró el mes del período."));
            if (month.Status == 1) return Result.Failure(Error.Conflict("Accounting.MonthAlreadyClosed", "El mes ya está cerrado."));
            if (month.Status != 0) return Result.Failure(Error.Conflict("Accounting.PeriodStatusUnknown", "El mes tiene un estado no reconocido."));
            // Inferido: el cierre anual exige meses 1..11 cerrados; se cierra en orden.
            if (state.Months.Any(item => item.Order < order && item.Status != 1))
                return Result.Failure(Error.Conflict("Accounting.PreviousMonthOpen", "Cierre primero los meses anteriores del período."));
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result> ReopenMonthAsync(int number, int order, CancellationToken cancellationToken = default)
    {
        if (number <= 0 || order is < 1 or > 12) return Task.FromResult(Result.Failure(InvalidPeriod("Indique el período y el mes (1 a 12).")));
        return store.SetMonthStatusAsync(number, order, 0, state =>
        {
            var month = state.Months.SingleOrDefault(item => item.Order == order);
            if (month is null) return Result.Failure(Error.NotFound("Accounting.PeriodNotFound", "No se encontró el mes del período."));
            if (month.Status != 1) return Result.Failure(Error.Conflict("Accounting.MonthNotClosed", "El mes no está cerrado."));
            if (state.ActiveFiscalCloses > 0)
                return Result.Failure(Error.Conflict("Accounting.PeriodClosed", "El período tiene un cierre fiscal registrado."));
            if (state.Months.Any(item => item.Order > order && item.Status == 1))
                return Result.Failure(Error.Conflict("Accounting.LaterMonthClosed", "Reabra primero los meses posteriores."));
            return Result.Success();
        }, cancellationToken);
    }

    private static Error? PeriodInputError(GeneratePeriodCommand command) =>
        command.Number is <= 0 or > 9999 || command.StartDate.Year is < 1900 or > 9000
            ? InvalidPeriod("Indique un número de período positivo y una fecha inicial válida.")
            : null;

    // ---------------- 630 / 632 / 633 ----------------

    public Task<Result<ClosingPreview>> GetClosingPreviewAsync(int period, CancellationToken cancellationToken = default) =>
        period <= 0
            ? Task.FromResult(Result<ClosingPreview>.Failure(InvalidPeriod("El número de período no es válido.")))
            : store.GetClosingPreviewAsync(period, cancellationToken);

    public Task<OpeningBalancePreview> GetOpeningBalanceAsync(CancellationToken cancellationToken = default) =>
        store.GetOpeningBalanceAsync(cancellationToken);

    /// <summary>632: postea debini/creini de las cuentas activas como un asiento tipo BI mediante pa_con_registros INSERTAR.</summary>
    public async Task<Result<string>> PostOpeningBalanceAsync(PostOpeningBalanceCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CodigoUsuario <= 0) return Result<string>.Failure(Error.Unauthorized("Accounting.ActorRequired", "No se pudo identificar al usuario."));
        var concept = string.IsNullOrWhiteSpace(command.Concepto) ? "BALANCE INICIAL" : command.Concepto.Trim();
        var texts = JournalEntryRules.ValidateHeaderTexts("", concept, null, null, null);
        if (texts.IsFailure) return Result<string>.Failure(texts.Error);
        var preview = await store.GetOpeningBalanceAsync(cancellationToken);
        if (preview.ExistingOpeningEntries > 0)
            return Result<string>.Failure(Error.Conflict("Accounting.OpeningBalanceExists",
                "Ya existe un asiento de balance inicial activo. Anúlelo antes de volver a postear."));
        if (preview.Lines.Count == 0)
            return Result<string>.Failure(Error.Validation("Accounting.OpeningBalanceEmpty", "Ninguna cuenta tiene saldos iniciales para postear."));
        var lines = preview.Lines.Select((line, index) => new JournalEntryLine(line.AccountCode, line.Debit, line.Credit, index + 1)).ToArray();
        var valid = JournalEntryRules.ValidateLines(lines);
        if (valid.IsFailure)
        {
            return Result<string>.Failure(valid.Error.Code == "Accounting.JournalEntryUnbalanced"
                ? Error.Validation("Accounting.OpeningBalanceUnbalanced", "Los débitos y créditos iniciales del catálogo no cuadran.")
                : valid.Error);
        }

        var period = await queries.GetPeriodStatusAsync(command.Fecha.Date, cancellationToken);
        if (JournalEntryRules.PeriodError(period, "del balance inicial") is { } periodError) return Result<string>.Failure(periodError);
        return await writer.ExecuteAsync(new CreateJournalEntryCommand(command.Fecha.Date, "", OpeningBalanceType, concept,
            null, null, null, command.CodigoUsuario, lines), cancellationToken);
    }

    public async Task<Result<IReadOnlyList<PendingPostingRow>>> GetPendingPostingsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (from > to || to.DayNumber - from.DayNumber > 366 || from.Year < 1753)
            return Result<IReadOnlyList<PendingPostingRow>>.Failure(Error.Validation("Accounting.InvalidFilter", "Revise el rango (máximo 366 días)."));
        return Result<IReadOnlyList<PendingPostingRow>>.Success(await store.GetPendingPostingsAsync(from, to, cancellationToken));
    }

    private static Error Ambiguous() => Error.Conflict("Accounting.AmbiguousIdentity", "El código está repetido; no se puede identificar el registro.");
    private static Error InvalidAccount(string message) => Error.Validation("Accounting.InvalidAccount", message);
    private static Error InvalidType(string message) => Error.Validation("Accounting.InvalidEntryType", message);
    private static Error InvalidPeriod(string message) => Error.Validation("Accounting.InvalidPeriod", message);
}
