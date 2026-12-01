using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

public sealed record FinancialStatementLine(string Code, string Description, int Level, decimal Type, decimal Amount);

public sealed record FinancialStatementSection(string Key, string Title, IReadOnlyList<FinancialStatementLine> Lines, decimal Total);

/// <summary>Estado de resultados por grupos del catálogo (4 ingresos, 5 costos, 6 gastos) con los movimientos del período.</summary>
public sealed record IncomeStatement(DateTime GeneratedAt, DateOnly From, DateOnly To, int Level,
    IReadOnlyList<FinancialStatementSection> Sections, decimal GrossProfit, decimal NetIncome, IReadOnlyList<string> Warnings);

/// <summary>Balance general por grupos del catálogo (1 activos, 2 pasivos, 3 capital) con saldos acumulados a la fecha de corte.</summary>
public sealed record BalanceSheet(DateTime GeneratedAt, DateOnly AsOf, int Level, IReadOnlyList<FinancialStatementSection> Sections,
    decimal AccumulatedResult, decimal TotalAssets, decimal TotalLiabilitiesAndEquity, decimal Difference, IReadOnlyList<string> Warnings);

public interface IFinancialStatements
{
    Task<Result<IncomeStatement>> GetIncomeStatementAsync(DateOnly from, DateOnly to, int level, CancellationToken cancellationToken = default);

    Task<Result<BalanceSheet>> GetBalanceSheetAsync(DateOnly asOf, int level, CancellationToken cancellationToken = default);
}

/// <summary>
/// Estados financieros. El diseño legacy configurable (condbfestados/condbfdetestados/condbfresultados, FRX conrepestados002)
/// está vacío en duke y duke2 y la semántica de <c>tipo</c>/<c>valor</c> no se puede deducir (pendiente); estos estados se
/// arman por grupo del catálogo (<c>grucue</c>) a partir de la balanza 652 (inferido).
/// </summary>
public sealed class FinancialStatementsService(IAccountingLedgerQueries ledger) : IFinancialStatements
{
    internal const string DesignWarning =
        "Estado armado por grupos del catálogo (inferido): el diseño legacy de estados (condbfestados/condbfdetestados) está vacío.";

    public async Task<Result<IncomeStatement>> GetIncomeStatementAsync(DateOnly from, DateOnly to, int level, CancellationToken cancellationToken = default)
    {
        if (level is < 1 or > 20) return Result<IncomeStatement>.Failure(InvalidLevel());
        var balance = await ledger.GetTrialBalanceAsync(new AccountingLedgerFilter { From = from, To = to, Level = level }, cancellationToken);
        if (balance.IsFailure) return Result<IncomeStatement>.Failure(balance.Error);
        return Result<IncomeStatement>.Success(BuildIncome(balance.Value!, level));
    }

    public async Task<Result<BalanceSheet>> GetBalanceSheetAsync(DateOnly asOf, int level, CancellationToken cancellationToken = default)
    {
        if (level is < 1 or > 20) return Result<BalanceSheet>.Failure(InvalidLevel());
        var balance = await ledger.GetTrialBalanceAsync(new AccountingLedgerFilter { From = asOf, To = asOf, Level = level }, cancellationToken);
        if (balance.IsFailure) return Result<BalanceSheet>.Failure(balance.Error);
        return Result<BalanceSheet>.Success(BuildBalance(balance.Value!, asOf, level));
    }

    /// <summary>Naturaleza esperada del grupo: activos, costos y gastos deudores; pasivos, capital e ingresos acreedores.</summary>
    public static int ExpectedNature(decimal group) => group is 1 or 5 or 6 ? 1 : 2;

    /// <summary>Movimiento del período con el signo del grupo (cuentas de naturaleza contraria restan).</summary>
    public static decimal PeriodAmount(TrialBalanceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return ExpectedNature(row.Group) == 1 ? row.Debits - row.Credits : row.Credits - row.Debits;
    }

    /// <summary>Saldo acumulado con el signo del grupo (la balanza lo expresa según la naturaleza de cada cuenta).</summary>
    public static decimal BalanceAmount(TrialBalanceRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Nature == ExpectedNature(row.Group) ? row.Balance : -row.Balance;
    }

    public static IncomeStatement BuildIncome(TrialBalanceReport report, int level)
    {
        ArgumentNullException.ThrowIfNull(report);
        var income = Section(report, 4, "ingresos", "Ingresos", PeriodAmount);
        var costs = Section(report, 5, "costos", "Costos", PeriodAmount);
        var expenses = Section(report, 6, "gastos", "Gastos", PeriodAmount);
        var gross = income.Total - costs.Total;
        return new IncomeStatement(report.GeneratedAt, report.From, report.To, level, [income, costs, expenses], gross, gross - expenses.Total,
            [DesignWarning, .. report.Warnings]);
    }

    public static BalanceSheet BuildBalance(TrialBalanceReport report, DateOnly asOf, int level)
    {
        ArgumentNullException.ThrowIfNull(report);
        var assets = Section(report, 1, "activos", "Activos", BalanceAmount);
        var liabilities = Section(report, 2, "pasivos", "Pasivos", BalanceAmount);
        var equity = Section(report, 3, "capital", "Capital", BalanceAmount);
        decimal Root(decimal group) => report.Rows.Where(row => row.Level == 1 && row.Group == group).Sum(BalanceAmount);
        var result = Root(4) - Root(5) - Root(6);
        var right = liabilities.Total + equity.Total + result;
        var warnings = new List<string> { DesignWarning,
            "El resultado acumulado incluye todos los ejercicios sin asiento de cierre (el cierre fiscal legacy no salda las cuentas nominales)." };
        var difference = assets.Total - right;
        if (difference != 0) warnings.Add($"Activos y pasivo + capital + resultado difieren en {difference:N2}: revise asientos descuadrados o cuentas fuera del catálogo.");
        warnings.AddRange(report.Warnings);
        return new BalanceSheet(report.GeneratedAt, asOf, level, [assets, liabilities, equity], result, assets.Total, right, difference, warnings);
    }

    private static FinancialStatementSection Section(TrialBalanceReport report, decimal group, string key, string title,
        Func<TrialBalanceRow, decimal> amount)
    {
        var rows = report.Rows.Where(row => row.Group == group).ToArray();
        var lines = rows.Select(row => new FinancialStatementLine(row.Code, row.Description, row.Level, row.Type, amount(row)))
            .Where(line => line.Amount != 0).ToArray();
        // Total = raíces de nivel 1 (las cuentas control acumulan a sus descendientes en la balanza).
        return new FinancialStatementSection(key, title, lines, rows.Where(row => row.Level == 1).Sum(amount));
    }

    private static Error InvalidLevel() => Error.Validation("Accounting.InvalidFilter", "El nivel de detalle debe estar entre 1 y 20.");
}
