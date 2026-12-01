using System.Globalization;

namespace DukeERP.Application.Modules.InventoryReports;

/// <summary>Arma el resultado tabular común: agrupa filas, suma columnas totalizables y excluye anuladas.</summary>
internal static class InventoryReportBuilder
{
    public const string CancelledKey = "cancelled";
    public static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-DO");

    public static Dictionary<string, object?> Row(bool cancelled, params (string Key, object? Value)[] values)
    {
        var row = new Dictionary<string, object?>(values.Length + 1, StringComparer.Ordinal) { [CancelledKey] = cancelled };
        foreach (var (key, value) in values) row[key] = value;
        return row;
    }

    public static InventoryReportColumn Text(string key, string label) => new(key, label, "text");
    public static InventoryReportColumn Date(string key, string label) => new(key, label, "date");
    public static InventoryReportColumn Amount(string key, string label, bool total = false) => new(key, label, "amount", total);
    public static InventoryReportColumn Quantity(string key, string label, bool total = false) => new(key, label, "quantity", total);
    public static InventoryReportColumn Integer(string key, string label, bool total = false) => new(key, label, "integer", total);
    public static InventoryReportColumn Percent(string key, string label) => new(key, label, "percent");

    public static InventoryReport Build(ReportHeader header, IReadOnlyList<InventoryReportColumn> columns,
        IEnumerable<(string Group, Dictionary<string, object?> Row)> rows,
        IReadOnlyList<InventoryReportSummaryItem>? summary = null,
        Func<string, IReadOnlyList<Dictionary<string, object?>>, IReadOnlyList<InventoryReportSummaryItem>>? groupSummary = null)
    {
        var order = new List<string>();
        var buckets = new Dictionary<string, List<Dictionary<string, object?>>>(StringComparer.Ordinal);
        foreach (var (group, row) in rows)
        {
            if (!buckets.TryGetValue(group, out var list))
            {
                list = [];
                buckets[group] = list;
                order.Add(group);
            }
            list.Add(row);
        }
        var totalColumns = columns.Where(column => column.Total).Select(column => column.Key).ToArray();
        var groups = order.Select(title =>
        {
            var groupRows = buckets[title];
            var active = groupRows.Where(row => !IsCancelled(row)).ToArray();
            return new InventoryReportGroup(title, groupRows, Sum(active, totalColumns), active.Length,
                groupRows.Count - active.Length, groupSummary?.Invoke(title, groupRows) ?? []);
        }).ToArray();
        var all = groups.SelectMany(group => group.Rows).ToArray();
        var activeRows = all.Where(row => !IsCancelled(row)).ToArray();
        return new InventoryReport(header.Report, header.Format, header.Title, header.Orientation, header.GeneratedAt,
            header.Criteria, columns, groups, Sum(activeRows, totalColumns), summary ?? [], all.Length, activeRows.Length,
            all.Length - activeRows.Length);
    }

    public static bool IsCancelled(IReadOnlyDictionary<string, object?> row) =>
        row.TryGetValue(CancelledKey, out var value) && value is true;

    public static decimal Number(IReadOnlyDictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var value) && value is not null and not string and not bool and not DateTime
            ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : 0m;

    private static Dictionary<string, decimal> Sum(IReadOnlyCollection<IReadOnlyDictionary<string, object?>> rows, IReadOnlyList<string> keys)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var key in keys) totals[key] = rows.Sum(row => Number(row, key));
        return totals;
    }

    public static string DateText(DateTime value) => value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string DateText(DateOnly value) => value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}

internal sealed record ReportHeader(string Report, string Format, string Title, string Orientation, DateTime GeneratedAt,
    IReadOnlyList<string> Criteria);
