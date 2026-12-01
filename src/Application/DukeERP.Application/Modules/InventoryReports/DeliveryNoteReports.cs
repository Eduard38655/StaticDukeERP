using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using static DukeERP.Application.Modules.InventoryReports.InventoryReportBuilder;

namespace DukeERP.Application.Modules.InventoryReports;

/// <summary>Renglón de conduce (cabecera invdbfconduces + detalle invdbfdetconduces; ProductId 0 si no tiene detalle).</summary>
public sealed record DeliveryNoteReportRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Time { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public DateTime? InvoiceDate { get; init; }
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string DeliveredBy { get; init; } = string.Empty;
    public int RawStatus { get; init; }
    public int Position { get; init; }
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Invoiced { get; init; }
    public decimal Quantity { get; init; }
    public decimal Delivered { get; init; }
}

public interface IDeliveryNoteReportQueries
{
    Task<IReadOnlyList<DeliveryNoteReportRow>> GetDeliveryNotesAsync(InventoryReportFilter filter, int limit, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reportes de conduces (INVREPCONDUCES, programa de reportes sin código en invdbfprogramas; se autoriza con 36 Conduces):
/// list = INVREPCONDUCES001, byProduct = 002, byCustomer = 003, byInvoice = 004.
/// </summary>
public sealed class DeliveryNoteReportService(IDeliveryNoteReportQueries queries, TimeProvider timeProvider)
{
    public static IReadOnlyList<string> Formats { get; } = ["list", "byProduct", "byCustomer", "byInvoice"];

    public async Task<Result<InventoryReport>> GetAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = string.IsNullOrEmpty(filter.Format) ? Formats[0] : filter.Format;
        if (!Formats.Contains(format, StringComparer.Ordinal) || !filter.IdsValid())
            return Result<InventoryReport>.Failure(InventoryReportFilter.Invalid("Revise los filtros del reporte de conduces."));
        if (!filter.RangeValid(InventoryReportService.MaximumRangeDays))
            return Result<InventoryReport>.Failure(InventoryReportFilter.Invalid(
                $"Indique un rango de fechas válido de máximo {InventoryReportService.MaximumRangeDays} días."));
        var rows = await queries.GetDeliveryNotesAsync(filter, InventoryReportService.MaximumRows + 1, cancellationToken);
        if (rows.Count > InventoryReportService.MaximumRows)
            return Result<InventoryReport>.Failure(Error.Validation("InventoryReports.ReportTooLarge",
                "El reporte supera 10 000 filas. Reduzca el rango de fechas o agregue filtros."));
        return Result<InventoryReport>.Success(format switch
        {
            "byProduct" => ByProduct(filter, rows),
            "byCustomer" => ByCustomer(filter, rows),
            "byInvoice" => ByInvoice(filter, rows),
            _ => List(filter, rows),
        });
    }

    /// <summary>INVREPCONDUCES001: una línea por conduce; «Cantidad de conduces» cuenta solo activos (IIf(Nulo=1,0,1)).</summary>
    private InventoryReport List(InventoryReportFilter filter, IReadOnlyList<DeliveryNoteReportRow> rows)
    {
        var headers = rows.GroupBy(row => row.Number, StringComparer.Ordinal).Select(group => group.First())
            .OrderBy(row => row.Date).ThenBy(row => row.Number, StringComparer.Ordinal).ToArray();
        return Build(Header(filter, "list", "Listado de conduces"),
            [Text("document", "Documento"), Date("date", "Fecha"), Text("time", "Hora"), Text("reference", "Referencia"),
                Text("customer", "Cliente"), Text("deliveredBy", "Entregado por")],
            headers.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("time", row.Time), ("reference", row.Reference), ("customer", row.CustomerName), ("deliveredBy", row.DeliveredBy)))),
            [new("Cantidad de conduces", headers.Count(row => row.RawStatus == 0), "integer")]);
    }

    /// <summary>INVREPCONDUCES002: grupo por producto; «Cantidad de registros» y «Total entregado» (Σ canent) por grupo.</summary>
    private InventoryReport ByProduct(InventoryReportFilter filter, IReadOnlyList<DeliveryNoteReportRow> rows) =>
        Build(Header(filter, "byProduct", "Listado de conduces por producto"),
            [Text("document", "Conduce"), Date("date", "Fecha"), Text("invoice", "Factura"), Text("customer", "Cliente"),
                Quantity("delivered", "Entregado", true), Text("unit", "Unidad")],
            Lines(rows).OrderBy(row => row.ProductName, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.ProductId)
                .ThenBy(row => row.Date).ThenBy(row => row.Number, StringComparer.Ordinal)
                .Select(row => ($"[{row.ProductId}] {row.ProductName}", Row(row.RawStatus != 0, ("document", row.Number),
                    ("date", row.Date), ("invoice", Invoice(row)), ("customer", row.CustomerName), ("delivered", row.Delivered),
                    ("unit", row.Unit)))));

    /// <summary>INVREPCONDUCES003: grupo por cliente; mismas cuentas por grupo que 002.</summary>
    private InventoryReport ByCustomer(InventoryReportFilter filter, IReadOnlyList<DeliveryNoteReportRow> rows) =>
        Build(Header(filter, "byCustomer", "Listado de conduces por cliente"),
            [Text("document", "Conduce"), Date("date", "Fecha"), Text("invoice", "Factura"), Text("product", "Producto"),
                Quantity("delivered", "Entregado", true), Text("unit", "Unidad")],
            Lines(rows).OrderBy(row => row.CustomerName, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.CustomerId)
                .ThenBy(row => row.Date).ThenBy(row => row.Number, StringComparer.Ordinal)
                .Select(row => ($"[{row.CustomerId}] {row.CustomerName}", Row(row.RawStatus != 0, ("document", row.Number),
                    ("date", row.Date), ("invoice", Invoice(row)), ("product", $"{row.ProductId} · {row.ProductName}"),
                    ("delivered", row.Delivered), ("unit", row.Unit)))));

    /// <summary>
    /// INVREPCONDUCES004: grupos factura → producto; acumulado = cantidad facturada − Σ cantidad del conduce
    /// (variable «acumulado», reinicio por grupo de producto). Los anulados se listan con acumulado sin descontar.
    /// </summary>
    private InventoryReport ByInvoice(InventoryReportFilter filter, IReadOnlyList<DeliveryNoteReportRow> rows)
    {
        var ordered = Lines(rows).OrderBy(row => Invoice(row), StringComparer.Ordinal).ThenBy(row => row.ProductId)
            .ThenBy(row => row.Date).ThenBy(row => row.Number, StringComparer.Ordinal).ToArray();
        var output = new List<(string, Dictionary<string, object?>)>();
        foreach (var group in ordered.GroupBy(row => (Invoice: Invoice(row), row.ProductId)))
        {
            var first = group.First();
            var pending = first.Invoiced;
            var title = $"Factura {group.Key.Invoice} · {(first.InvoiceDate is { } date ? DateText(date) : "sin fecha")} · {first.CustomerName}"
                + $" · Producto [{first.ProductId:000000}] {first.ProductName}";
            foreach (var row in group)
            {
                if (row.RawStatus == 0) pending -= row.Quantity;
                output.Add((title, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date), ("invoiced", row.Invoiced),
                    ("quantity", row.Quantity), ("pending", pending))));
            }
        }
        return Build(Header(filter, "byInvoice", "Detalle de conduces por factura"),
            [Text("document", "Conduce"), Date("date", "Fecha"), Quantity("invoiced", "Cantidad facturada"),
                Quantity("quantity", "Cantidad conduce", true), Quantity("pending", "Acumulado")], output);
    }

    private static IEnumerable<DeliveryNoteReportRow> Lines(IReadOnlyList<DeliveryNoteReportRow> rows) => rows.Where(row => row.ProductId > 0);

    /// <summary>Defecto heredado: pa_inv_conduces no guarda numfac en la cabecera; se usa la referencia del conduce.</summary>
    private static string Invoice(DeliveryNoteReportRow row) => row.InvoiceNumber.Length > 0 ? row.InvoiceNumber : row.Reference;

    private ReportHeader Header(InventoryReportFilter filter, string format, string title)
    {
        var criteria = new List<string> { $"Desde {DateText(filter.From!.Value)} hasta {DateText(filter.To!.Value)}" };
        criteria.Add(filter.Status switch
        {
            "active" => "Solo documentos activos",
            "cancelled" => "Solo documentos anulados",
            _ => "Activos y anulados (los anulados no suman)",
        });
        return new("deliveryNotes", format, title, "portrait", timeProvider.GetUtcNow().UtcDateTime, criteria);
    }
}
