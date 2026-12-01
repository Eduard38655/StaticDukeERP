using System.Xml.Linq;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

public sealed record CashCountCommand
{
    public DateOnly Date { get; init; }
    public int Shift { get; init; } = 1;
    public int Count2000 { get; init; }
    public int Count1000 { get; init; }
    public int Count500 { get; init; }
    public int Count200 { get; init; }
    public int Count100 { get; init; }
    public int Count50 { get; init; }
    public int Count25 { get; init; }
    public int Count20 { get; init; }
    public int Count10 { get; init; }
    public int Count5 { get; init; }
    public int Count1 { get; init; }
    public decimal OpeningCash { get; init; }
    public decimal Checks { get; init; }
    public decimal Cards { get; init; }
    public decimal Dollars { get; init; }
    public decimal DollarRate { get; init; }
    public decimal Deposits { get; init; }
    public decimal Other { get; init; }
}

public sealed record CashSystemTotals(
    decimal Cash, decimal Checks, decimal Transfers, decimal Credits, decimal Cards, decimal Sales, int PendingDocuments);

public sealed record CashCountTotals(decimal Cash, decimal DollarTotal, decimal Declared);

public sealed record CashPreview(DateOnly Date, int BranchId, CashSystemTotals System);

public sealed record CashClosed(string Number, CashCountTotals Declared, CashSystemTotals System, decimal Difference);

/// <summary>Cierre de facturación (105): documentos con faccer = 0 que el próximo cuadre marcaría.</summary>
public sealed record BillingCloseSource(string Source, int Documents, int Canceled, decimal Total);

public sealed record BillingClosePending(DateOnly Date, int BranchId, IReadOnlyList<BillingCloseSource> Sources, CashSystemTotals System);

public interface ICashClosingStore
{
    /// <summary>Totales del sistema con los mismos filtros SELECT que pa_inv_cuadre_caja (solo lectura).</summary>
    Task<CashSystemTotals> GetSystemTotalsAsync(DateOnly date, int branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BillingCloseSource>> GetPendingSourcesAsync(DateOnly date, int branchId, CancellationToken cancellationToken = default);
}

public static class CashClosingRules
{
    private static readonly (int Value, Func<CashCountCommand, int> Count)[] Denominations =
    [
        (2000, c => c.Count2000), (1000, c => c.Count1000), (500, c => c.Count500), (200, c => c.Count200),
        (100, c => c.Count100), (50, c => c.Count50), (25, c => c.Count25), (20, c => c.Count20),
        (10, c => c.Count10), (5, c => c.Count5), (1, c => c.Count1),
    ];

    /// <summary>
    /// Inferido (no hay cuadres históricos): efectivo = Σ denominaciones; dólares = R(cantidad × tasa);
    /// declarado (Totcua) = efectivo − fondo inicial + cheques + tarjetas + dólares + depósitos + otros, porque el SP
    /// calcula Diferencia = Totcua − ventas del sistema y las ventas no incluyen el fondo de caja.
    /// </summary>
    public static CashCountTotals Calculate(CashCountCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var cash = Denominations.Sum(item => item.Value * (decimal)item.Count(command));
        var dollars = ProcessRules.Round(command.Dollars * command.DollarRate);
        var declared = cash - command.OpeningCash + command.Checks + command.Cards + dollars + command.Deposits + command.Other;
        return new(cash, dollars, declared);
    }

    public static bool IsValid(CashCountCommand command) =>
        command is not null && command.Date >= new DateOnly(1753, 1, 1) && command.Shift is >= 1 and <= 255
        && Denominations.All(item => item.Count(command) is >= 0 and <= 1_000_000)
        && new[] { command.OpeningCash, command.Checks, command.Cards, command.Dollars, command.DollarRate, command.Deposits, command.Other }
            .All(value => value is >= 0 and <= 9_999_999_999m && ProcessRules.HasScale(value, 2));

    public static string Xml(CashCountCommand command, ProcessActor actor, CashCountTotals totals)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(totals);
        return new XElement("Encabezado",
            new XElement("Feccua", ProcessRules.Date(command.Date)),
            new XElement("Turno", command.Shift),
            new XElement("Codusu", actor.UserId),
            new XElement("Sucursal", actor.Branch),
            new XElement("Cantidad_2000", command.Count2000), new XElement("Cantidad_1000", command.Count1000),
            new XElement("Cantidad_500", command.Count500), new XElement("Cantidad_200", command.Count200),
            new XElement("Cantidad_100", command.Count100), new XElement("Cantidad_50", command.Count50),
            new XElement("Cantidad_25", command.Count25), new XElement("Cantidad_20", command.Count20),
            new XElement("Cantidad_10", command.Count10), new XElement("Cantidad_5", command.Count5),
            new XElement("Cantidad_1", command.Count1),
            new XElement("Inicaj", command.OpeningCash),
            new XElement("Totefe", totals.Cash),
            new XElement("Totche", command.Checks),
            new XElement("Tottar", command.Cards),
            new XElement("Cantidad_us", command.Dollars),
            new XElement("Tasa_us", command.DollarRate),
            new XElement("Total_us", totals.DollarTotal),
            new XElement("Totdep", command.Deposits),
            new XElement("Tototr", command.Other),
            new XElement("Totcua", totals.Declared))
            .ToString(SaveOptions.DisableFormatting);
    }
}

public sealed class CashClosingService(ICashClosingStore store, IProcedureExecutor executor, IOperationalContextAccessor contextAccessor)
{
    public async Task<Result<CashPreview>> PreviewAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        if (date < new DateOnly(1753, 1, 1)) return Result<CashPreview>.Failure(Invalid());
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<CashPreview>.Failure(actor.Error);
        return Result<CashPreview>.Success(new(date, actor.Value!.Branch,
            await store.GetSystemTotalsAsync(date, actor.Value.Branch, cancellationToken)));
    }

    public async Task<Result<BillingClosePending>> GetPendingAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        if (date < new DateOnly(1753, 1, 1)) return Result<BillingClosePending>.Failure(Invalid());
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<BillingClosePending>.Failure(actor.Error);
        var branch = actor.Value!.Branch;
        return Result<BillingClosePending>.Success(new(date, branch,
            await store.GetPendingSourcesAsync(date, branch, cancellationToken),
            await store.GetSystemTotalsAsync(date, branch, cancellationToken)));
    }

    public async Task<Result<CashClosed>> CreateAsync(CashCountCommand command, CancellationToken cancellationToken = default)
    {
        if (!CashClosingRules.IsValid(command)) return Result<CashClosed>.Failure(Invalid());
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<CashClosed>.Failure(actor.Error);
        var totals = CashClosingRules.Calculate(command);
        if (totals.Declared == 0)
            return Result<CashClosed>.Failure(Error.Validation("CashReconciliations.InvalidRequest",
                "El total declarado no puede ser cero (validación del procedimiento legacy)."));
        var system = await store.GetSystemTotalsAsync(command.Date, actor.Value!.Branch, cancellationToken);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_inv_cuadre_caja",
            [ProcedureParameter.Xml("cDetalle_xml", CashClosingRules.Xml(command, actor.Value, totals))], "DukeERP:cash-closing",
            "SELECT COUNT(*) FROM dbo.invdbfcuadrecaja WHERE numcua = TRY_CONVERT(int, @Number) AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "CashReconciliations");
        return saved.IsSuccess
            ? Result<CashClosed>.Success(new(saved.Value!, totals, system, totals.Declared - system.Sales))
            : Result<CashClosed>.Failure(saved.Error);
    }

    private static Error Invalid() => Error.Validation("CashReconciliations.InvalidRequest",
        "Revise fecha, turno, cantidades de billetes/monedas (enteros) e importes (dos decimales, no negativos).");
}
