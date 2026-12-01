using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

/// <summary>Fila de <c>invdbfcuentas</c> (configuración de cuentas del pase).</summary>
public sealed record PostingAccountConfig(int Number, string Description, string Account, int Rows);

/// <summary>Estado de una cuenta del catálogo usada por el pase.</summary>
public sealed record PostingAccountStatus(string Code, string Description, int Type, int Status, int Matches);

/// <summary>Agregados de los documentos activos sin <c>codtra</c> de una clase y un día, leídos (o releídos bajo bloqueo).</summary>
public sealed record PostingDaySnapshot(string Class, DateOnly Date, int Documents, int UnsupportedDocuments,
    IReadOnlyDictionary<string, decimal> Amounts, IReadOnlyList<PostingAccountConfig> Config,
    IReadOnlyList<PostingAccountStatus> Accounts, int ActiveEntryTypes);

public sealed record PostingPreviewLine(int Order, int ConfigNumber, string AccountCode, string AccountDescription, string Description,
    decimal Debit, decimal Credit, PostingRuleLabel Label, string Evidence);

public sealed record PostingPreview(string Class, string Description, DateOnly Date, string EntryType, string Concept, int Documents,
    IReadOnlyList<PostingPreviewLine> Lines, decimal TotalDebits, decimal TotalCredits, bool HasInferredRules,
    IReadOnlyList<string> Blockers, IReadOnlyList<string> Notes)
{
    public bool CanPost => Blockers.Count == 0;
}

public sealed record PostingRulesCatalog(IReadOnlyList<PostingClassRule> Classes, IReadOnlyList<BlockedPostingClass> Blocked,
    IReadOnlyList<PostingAccountConfig> Config);

public sealed record PostDayCommand(string Class, DateOnly Date, int UserCode, bool AcceptInferredRules,
    int ExpectedDocuments, decimal ExpectedTotal);

public sealed record PostingResult(string EntryNumber, string Class, DateOnly Date, int Documents, decimal Total);

/// <summary>Lecturas y posteo del pase. El posteo relee el día bajo bloqueo, ejecuta el plan y llama pa_con_registros.</summary>
public interface IAccountingPostingStore
{
    Task<IReadOnlyList<PostingAccountConfig>> GetConfigAsync(CancellationToken cancellationToken = default);

    Task<PostingDaySnapshot> GetSnapshotAsync(PostingClassRule rule, DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>
    /// En una transacción con bloqueo de aplicación: relee el día, aplica <paramref name="plan"/>, inserta el asiento con
    /// pa_con_registros INSERTAR y enlaza los documentos (<c>codtra</c>) del día. Revierte todo si algo no coincide.
    /// </summary>
    Task<Result<PostingResult>> PostAsync(PostingClassRule rule, DateOnly date, int userCode,
        Func<PostingDaySnapshot, Result<PostingPreview>> plan, CancellationToken cancellationToken = default);
}

public interface IAccountingPosting
{
    Task<PostingRulesCatalog> GetRulesAsync(CancellationToken cancellationToken = default);

    Task<Result<PostingPreview>> PreviewAsync(string postingClass, DateOnly date, CancellationToken cancellationToken = default);

    Task<Result<PostingResult>> PostAsync(PostDayCommand command, CancellationToken cancellationToken = default);
}

public sealed class AccountingPostingService(IAccountingPostingStore store, IAccountingQueries queries) : IAccountingPosting
{
    public async Task<PostingRulesCatalog> GetRulesAsync(CancellationToken cancellationToken = default) =>
        new(AccountingPostingRules.Classes, AccountingPostingRules.BlockedClasses, await store.GetConfigAsync(cancellationToken));

    public async Task<Result<PostingPreview>> PreviewAsync(string postingClass, DateOnly date, CancellationToken cancellationToken = default)
    {
        var rule = Resolve(postingClass, date);
        if (rule.IsFailure) return Result<PostingPreview>.Failure(rule.Error);
        var period = await queries.GetPeriodStatusAsync(date.ToDateTime(TimeOnly.MinValue), cancellationToken);
        var snapshot = await store.GetSnapshotAsync(rule.Value!, date, cancellationToken);
        return Result<PostingPreview>.Success(AccountingPostingPlanner.Plan(rule.Value!, snapshot, period));
    }

    public async Task<Result<PostingResult>> PostAsync(PostDayCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.UserCode <= 0)
            return Result<PostingResult>.Failure(Error.Unauthorized("Accounting.ActorRequired", "No se pudo identificar al usuario."));
        var rule = Resolve(command.Class, command.Date);
        if (rule.IsFailure) return Result<PostingResult>.Failure(rule.Error);
        var period = await queries.GetPeriodStatusAsync(command.Date.ToDateTime(TimeOnly.MinValue), cancellationToken);
        return await store.PostAsync(rule.Value!, command.Date, command.UserCode, snapshot =>
        {
            var preview = AccountingPostingPlanner.Plan(rule.Value!, snapshot, period);
            if (!preview.CanPost)
                return Result<PostingPreview>.Failure(Error.Validation("Accounting.PostingBlocked", string.Join(" ", preview.Blockers)));
            if (preview.Documents != command.ExpectedDocuments || preview.TotalDebits != command.ExpectedTotal)
            {
                return Result<PostingPreview>.Failure(Error.Conflict("Accounting.PostingChanged",
                    "Los documentos del día cambiaron desde la vista previa. Vuelva a calcularla antes de postear."));
            }

            if (preview.HasInferredRules && !command.AcceptInferredRules)
            {
                return Result<PostingPreview>.Failure(Error.Validation("Accounting.PostingInferredRulesNotAccepted",
                    "El asiento usa reglas inferidas. Revíselas y confirme que las acepta antes de postear."));
            }

            return Result<PostingPreview>.Success(preview);
        }, cancellationToken);
    }

    private static Result<PostingClassRule> Resolve(string postingClass, DateOnly date)
    {
        if (AccountingPostingRules.FindBlocked(postingClass) is { } blocked)
        {
            return Result<PostingClassRule>.Failure(Error.Conflict("Accounting.PostingRuleUnconfirmed",
                $"{blocked.Description}: {blocked.Reason}"));
        }

        if (AccountingPostingRules.Find(postingClass) is not { } rule)
            return Result<PostingClassRule>.Failure(Error.Validation("Accounting.PostingClassUnknown", "La clase de documento no existe."));
        if (date < new DateOnly(1753, 1, 1) || date > DateOnly.FromDateTime(DateTime.Today))
            return Result<PostingClassRule>.Failure(Error.Validation("Accounting.InvalidFilter", "La fecha del pase no es válida."));
        return Result<PostingClassRule>.Success(rule);
    }
}

/// <summary>Arma el asiento de un día a partir de la regla y los agregados (función pura, probada sin SQL).</summary>
public static class AccountingPostingPlanner
{
    public static PostingPreview Plan(PostingClassRule rule, PostingDaySnapshot snapshot, PeriodLookupStatus period)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(snapshot);
        var blockers = new List<string>();
        if (snapshot.Documents == 0) blockers.Add("No hay documentos activos pendientes de pase en esa fecha.");
        if (snapshot.UnsupportedDocuments > 0)
        {
            blockers.Add($"{snapshot.UnsupportedDocuments} documento(s) del día no encajan en la regla confirmada " +
                "(moneda extranjera, totales que no cuadran, compra de contado, retenciones o tipo de devolución desconocido).");
        }

        if (JournalEntryRules.PeriodError(period, "del pase") is { } periodError) blockers.Add(periodError.Description);
        if (snapshot.ActiveEntryTypes != 1)
            blockers.Add($"El tipo de transacción {rule.EntryType} no existe, está anulado o repetido en condbftipos.");

        var lines = new List<PostingPreviewLine>();
        foreach (var lineRule in rule.Lines.OrderBy(line => line.Order))
        {
            var amount = decimal.Round(snapshot.Amounts.GetValueOrDefault(lineRule.AmountKey), 2);
            if (amount == 0) continue; // el legacy omite los renglones en cero y renumera el orden.
            if (amount < 0)
            {
                blockers.Add($"El importe de «{lineRule.Description}» es negativo ({amount:N2}).");
                continue;
            }

            var config = snapshot.Config.Where(item => item.Number == lineRule.ConfigNumber).ToArray();
            var account = config.Length == 1 ? config[0].Account.Trim() : "";
            if (config.Length != 1 || config[0].Rows != 1)
                blockers.Add($"La cuenta número {lineRule.ConfigNumber} no está configurada (o está repetida) en la configuración de cuentas.");
            else if (account.Length == 0)
                blockers.Add($"La cuenta número {lineRule.ConfigNumber} ({config[0].Description.Trim()}) está en blanco en la configuración de cuentas.");
            var status = snapshot.Accounts.FirstOrDefault(item => string.Equals(item.Code.Trim(), account, StringComparison.Ordinal));
            if (account.Length > 0)
            {
                if (status is null || status.Matches == 0) blockers.Add($"La cuenta {account} no existe en el catálogo.");
                else if (status.Matches > 1) blockers.Add($"La cuenta {account} está repetida en el catálogo.");
                else if (status.Status != 0) blockers.Add($"La cuenta {account} está anulada en el catálogo.");
                else if (status.Type != 2) blockers.Add($"La cuenta {account} es de control; el asiento requiere cuentas auxiliares.");
            }

            lines.Add(new PostingPreviewLine(lines.Count + 1, lineRule.ConfigNumber, account, status?.Description ?? "",
                lineRule.Description, lineRule.Side == PostingSide.Debito ? amount : 0, lineRule.Side == PostingSide.Credito ? amount : 0,
                lineRule.Label, lineRule.Evidence));
        }

        var debits = lines.Sum(line => line.Debit);
        var credits = lines.Sum(line => line.Credit);
        if (snapshot.Documents > 0 && blockers.Count == 0)
        {
            var valid = JournalEntryRules.ValidateLines(lines.Select(line => new JournalEntryLine(line.AccountCode, line.Debit, line.Credit, line.Order)).ToArray());
            if (valid.IsFailure) blockers.Add(valid.Error.Description);
        }

        return new PostingPreview(rule.Class, rule.Description, snapshot.Date, rule.EntryType, AccountingPostingRules.Concept(rule, snapshot.Date),
            snapshot.Documents, lines, debits, credits, lines.Any(line => line.Label == PostingRuleLabel.Inferida), blockers.Distinct().ToArray(), rule.Notes);
    }
}
