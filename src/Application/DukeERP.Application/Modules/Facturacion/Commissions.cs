using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Facturacion;

/// <summary>Cobro aplicado a una factura, base de los reportes CXCREPCOMISIONES001/004/005.</summary>
public sealed record CommissionCollectionRow(int SellerId, string SellerName, string CollectionNumber, DateTime CollectionDate,
    int CustomerId, string CustomerName, string InvoiceNumber, DateTime InvoiceDate, decimal Amount, decimal InvoiceTotal, decimal InvoiceItbis);

public sealed record CommissionDetailLine(string CollectionNumber, DateTime CollectionDate, string CustomerName, string InvoiceNumber,
    DateTime InvoiceDate, int Days, decimal Amount, decimal AmountWithoutItbis, decimal Rate, decimal Commission);

public sealed record CommissionSellerSummary(int SellerId, string SellerName, decimal Days0To30, decimal Days31To45, decimal Days46To60,
    decimal Days61To90, decimal Over90, decimal Total, decimal Commission, decimal ReturnedChecks, int Collections,
    IReadOnlyList<CommissionDetailLine> Lines);

public sealed record CommissionReport(DateOnly From, DateOnly To, string Basis, IReadOnlyList<decimal> Rates,
    IReadOnlyList<CommissionSellerSummary> Sellers, decimal Total, decimal TotalWithoutItbis, decimal Commission, bool Truncated);

public sealed record CommissionQuery
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int? SellerId { get; init; }

    /// <summary>"gross" = cobro con ITBIS (FRX 001); "net" = cobro sin ITBIS (FRX 005).</summary>
    public string Basis { get; init; } = "gross";

    /// <summary>Un porcentaje (se aplica a todos los tramos) o cinco: 0-30, 31-45, 46-60, 61-90 y más de 90 días.</summary>
    public IReadOnlyList<decimal> Rates { get; init; } = [];
}

public interface ICommissionQueries
{
    Task<(IReadOnlyList<CommissionCollectionRow> Rows, bool Truncated)> CollectionsAsync(DateOnly from, DateOnly to, int? sellerId, int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<int, decimal>> ReturnedChecksAsync(DateOnly from, DateOnly to, int? sellerId, CancellationToken cancellationToken);
}

/// <summary>
/// Comisiones por cobros. No hay tabla, vista ni procedimiento de comisiones: los FRX calculan en el cliente FoxPro con un
/// porcentaje (tasa_comision) que no existe en la base; aquí el porcentaje lo indica el usuario [inferido]. Los FRX 002/003
/// (cumplimiento de metas) no se implementan: las metas (metven/metcob) no existen en ninguna base.
/// </summary>
public sealed class CommissionService(ICommissionQueries queries)
{
    public const int MaxRows = 20000;
    private static readonly string[] Buckets = ["0-30", "31-45", "46-60", "61-90", "+90"];

    public static IReadOnlyList<string> BucketNames => Buckets;

    public async Task<Result<CommissionReport>> ReportAsync(CommissionQuery query, CancellationToken cancellationToken = default)
    {
        var error = Validate(query);
        if (error is not null) return Result<CommissionReport>.Failure(error);
        var (rows, truncated) = await queries.CollectionsAsync(query.From, query.To, query.SellerId, MaxRows, cancellationToken);
        var returned = await queries.ReturnedChecksAsync(query.From, query.To, query.SellerId, cancellationToken);
        return Result<CommissionReport>.Success(Build(query, rows, returned, truncated));
    }

    public static Error? Validate(CommissionQuery query)
    {
        if (query is null || query.From == default || query.To == default || query.From > query.To || query.To.DayNumber - query.From.DayNumber > 370)
            return Error.Validation("Commissions.InvalidRange", "Indique un rango de fechas válido de hasta un año.");
        if (query.Basis is not ("gross" or "net")) return Error.Validation("Commissions.InvalidBasis", "La base debe ser con ITBIS o sin ITBIS.");
        if (query.Rates is null || query.Rates.Count is not (0 or 1 or 5) || query.Rates.Any(rate => rate is < 0 or > 100 || decimal.Round(rate, 2) != rate))
            return Error.Validation("Commissions.InvalidRates", "Indique un porcentaje o cinco (uno por tramo de días), entre 0 y 100.");
        return query.SellerId is <= 0 ? Error.Validation("Commissions.InvalidSeller", "El vendedor no es válido.") : null;
    }

    /// <summary>Tramos de los FRX: días = fecha del cobro − fecha de la factura (0-30, 31-45, 46-60, 61-90, más de 90).</summary>
    public static int Bucket(int days) => days switch { <= 30 => 0, <= 45 => 1, <= 60 => 2, <= 90 => 3, _ => 4 };

    /// <summary>Cobro sin ITBIS = cobro × (1 − ITBIS/total de la factura) [inferido; FRX 005 «Cobros sin Itbis»].</summary>
    public static decimal WithoutItbis(decimal amount, decimal invoiceTotal, decimal invoiceItbis) =>
        invoiceTotal <= 0 || invoiceItbis <= 0 ? amount : Round(amount * (1m - invoiceItbis / invoiceTotal));

    public static CommissionReport Build(CommissionQuery query, IReadOnlyList<CommissionCollectionRow> rows,
        IReadOnlyDictionary<int, decimal> returnedChecks, bool truncated)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(returnedChecks);
        var rates = query.Rates.Count switch { 0 => [0m, 0m, 0m, 0m, 0m], 1 => Enumerable.Repeat(query.Rates[0], 5).ToArray(), _ => query.Rates.ToArray() };
        var sellers = rows.GroupBy(row => row.SellerId).Select(group =>
        {
            var buckets = new decimal[5];
            var lines = group.OrderBy(row => row.CollectionDate).ThenBy(row => row.CollectionNumber, StringComparer.Ordinal).Select(row =>
            {
                var days = Math.Max(0, (int)(row.CollectionDate.Date - row.InvoiceDate.Date).TotalDays);
                var net = WithoutItbis(row.Amount, row.InvoiceTotal, row.InvoiceItbis);
                var basis = query.Basis == "net" ? net : row.Amount;
                var bucket = Bucket(days);
                buckets[bucket] += basis;
                return new CommissionDetailLine(row.CollectionNumber, row.CollectionDate, row.CustomerName, row.InvoiceNumber, row.InvoiceDate,
                    days, row.Amount, net, rates[bucket], Round(basis * rates[bucket] / 100m));
            }).ToArray();
            var first = group.First();
            return new CommissionSellerSummary(group.Key, first.SellerName, buckets[0], buckets[1], buckets[2], buckets[3], buckets[4],
                buckets.Sum(), lines.Sum(line => line.Commission), returnedChecks.GetValueOrDefault(group.Key),
                lines.Select(line => line.CollectionNumber).Distinct(StringComparer.Ordinal).Count(), lines);
        }).OrderBy(seller => seller.SellerName, StringComparer.CurrentCulture).ThenBy(seller => seller.SellerId).ToArray();
        return new CommissionReport(query.From, query.To, query.Basis, rates, sellers, rows.Sum(row => row.Amount),
            sellers.Sum(seller => seller.Lines.Sum(line => line.AmountWithoutItbis)), sellers.Sum(seller => seller.Commission), truncated);
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
