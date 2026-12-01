using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

public sealed record DeliveryNoteFilter
{
    public string? Search { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? RawStatus { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record DeliveryNoteSummary(
    string Number, DateTime Date, string Reference, int CustomerId, string CustomerName, string InvoiceNumber,
    decimal Total, int RawStatus, int? BranchId);

public sealed record DeliveryNoteLine(
    int Position, int ProductId, string Description, string UnitName, decimal Quantity, decimal UnitPrice, decimal Discount,
    decimal Tax, decimal Amount);

public sealed record DeliveryNoteDocument(
    DeliveryNoteSummary Header, string DeliveredBy, string Comment, int WarehouseId, int SellerId, decimal Subtotal,
    decimal Discount, decimal Tax, string ShipName, string ShipAddress, string ShipSector, string ShipPhone,
    DateTime? CanceledAt, string CancellationReason, IReadOnlyList<DeliveryNoteLine> Lines);

public sealed record DeliverableLine(
    int Position, int ProductId, int UnitId, string Description, decimal Invoiced, decimal Pending, decimal UnitPrice,
    decimal DiscountPercent, decimal Amount, decimal Tax, decimal Factor, decimal UnitCost, decimal TaxRate);

public sealed record DeliverableInvoice(
    string Number, DateTime Date, int CustomerId, string CustomerName, int SellerId, int WarehouseId, int RawStatus,
    IReadOnlyList<DeliverableLine> Lines, int HeaderCount);

public sealed record DeliveryNoteLineInput
{
    public int Position { get; init; }
    public decimal Quantity { get; init; }
}

public sealed record DeliveryNoteCommand
{
    public DateOnly Date { get; init; }
    public string InvoiceNumber { get; init; } = "";
    public string Reference { get; init; } = "";
    public string DeliveredBy { get; init; } = "";
    public string Comment { get; init; } = "";
    public string ShipName { get; init; } = "";
    public string ShipAddress { get; init; } = "";
    public string ShipSector { get; init; } = "";
    public string ShipPhone { get; init; } = "";
    public IReadOnlyList<DeliveryNoteLineInput> Lines { get; init; } = [];
}

public sealed record DeliveryNoteLineCalculation(
    int Position, int InvoicePosition, int ProductId, int UnitId, string Description, decimal Quantity, decimal UnitPrice,
    decimal Discount, decimal DiscountPercent, decimal Base, decimal Tax, decimal TaxRate, decimal Factor, decimal UnitCost);

public sealed record DeliveryNoteSaved(string Number, decimal Subtotal, decimal Tax, decimal Total);

public interface IDeliveryNoteStore
{
    Task<PagedResult<DeliveryNoteSummary>> GetAllAsync(DeliveryNoteFilter filter, CancellationToken cancellationToken = default);
    Task<DeliveryNoteDocument?> GetAsync(string number, CancellationToken cancellationToken = default);
    Task<DeliverableInvoice?> GetDeliverableInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default);
}

public static class DeliveryNoteRules
{
    /// <summary>
    /// Inferido: el conduce copia el renglón de factura proporcionalmente a la cantidad entregada (Monimp/Monitb
    /// guardados en invdbfdetventas son base sin ITBIS e impuesto); el precio de venta incluye ITBIS.
    /// </summary>
    public static DeliveryNoteLineCalculation FromInvoice(int position, DeliverableLine line, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(line);
        var ratio = line.Invoiced == 0 ? 0 : quantity / line.Invoiced;
        var gross = ProcessRules.Round(quantity * line.UnitPrice);
        var discount = ProcessRules.Round(gross * line.DiscountPercent / 100m);
        return new(position, line.Position, line.ProductId, line.UnitId, line.Description, quantity, line.UnitPrice, discount,
            line.DiscountPercent, ProcessRules.Round(line.Amount * ratio), ProcessRules.Round(line.Tax * ratio), line.TaxRate,
            line.Factor, line.UnitCost);
    }

    public static string Xml(DeliveryNoteCommand command, DeliverableInvoice invoice, ProcessActor actor, IReadOnlyList<DeliveryNoteLineCalculation> lines)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(lines);
        var subtotal = lines.Sum(line => line.Base);
        var tax = lines.Sum(line => line.Tax);
        return new XElement("Encabezado",
            new XElement("Numcon", ""),
            new XElement("Numfac", invoice.Number),
            new XElement("Feccon", ProcessRules.Date(command.Date)),
            new XElement("Refcon", command.Reference.Trim()),
            new XElement("Codcli", invoice.CustomerId),
            new XElement("Nomcli", PurchasingXml.Truncate(invoice.CustomerName, 100)),
            new XElement("Entpor", command.DeliveredBy.Trim()),
            new XElement("Codusu", actor.UserId),
            new XElement("Comcon", command.Comment.Trim()),
            new XElement("Totcon", subtotal + tax),
            new XElement("Totdes", lines.Sum(line => line.Discount)),
            new XElement("Codcon", 0),
            new XElement("Tipcon", 0),
            new XElement("Vencon", ProcessRules.Date(command.Date)),
            new XElement("Totitb", tax),
            new XElement("Totfle", 0),
            new XElement("Totcos", lines.Sum(line => ProcessRules.Round(line.UnitCost * line.Quantity))),
            new XElement("Subtot", subtotal),
            new XElement("Codven", invoice.SellerId),
            new XElement("Sucursal", actor.Branch),
            new XElement("Codalm", invoice.WarehouseId),
            new XElement("Procesado", 0),
            new XElement("Envio_nombre", command.ShipName.Trim()),
            new XElement("Envio_direccion", command.ShipAddress.Trim()),
            new XElement("Envio_sector", command.ShipSector.Trim()),
            new XElement("Envio_telefono", command.ShipPhone.Trim()),
            lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Canpro", line.Quantity),
                new XElement("Coduni", line.UnitId),
                new XElement("Numord", line.Position),
                new XElement("Posicion", line.InvoicePosition),
                new XElement("Canven", line.Quantity),
                new XElement("Canent", line.Quantity),
                new XElement("Moncos", line.UnitCost),
                new XElement("Contenido", ProcessRules.Round(line.Quantity * line.Factor, 4)),
                new XElement("Conuni", line.Factor),
                new XElement("Preven", line.UnitPrice),
                new XElement("Despro", PurchasingXml.Truncate(line.Description, 200)),
                new XElement("Mondes", line.Discount),
                new XElement("Monitb", line.Tax),
                new XElement("Monimp", line.Base),
                new XElement("Pordes", line.DiscountPercent),
                new XElement("Mongraesp", 0),
                new XElement("Tasa_itbis", line.TaxRate),
                new XElement("Cantidad", line.Quantity),
                new XElement("Precio", line.UnitPrice))))
            .ToString(SaveOptions.DisableFormatting);
    }
}

public sealed class DeliveryNoteService(IDeliveryNoteStore store, IProcedureExecutor executor, IOperationalContextAccessor contextAccessor)
{
    public async Task<Result<PagedResult<DeliveryNoteSummary>>> GetAllAsync(DeliveryNoteFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Page is < 1 or > 1_000_000 || filter.PageSize is < 1 or > 100 || (filter.Search?.Length ?? 0) > 100
            || (filter.From is { } from && filter.To is { } to && from > to))
            return Result<PagedResult<DeliveryNoteSummary>>.Failure(Error.Validation("DeliveryNotes.InvalidFilter", "Revise los filtros de búsqueda."));
        return Result<PagedResult<DeliveryNoteSummary>>.Success(await store.GetAllAsync(filter, cancellationToken));
    }

    public async Task<Result<DeliveryNoteDocument>> GetAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(number)) return Result<DeliveryNoteDocument>.Failure(Error.Validation("DeliveryNotes.InvalidNumber", "El número no es válido."));
        var document = await store.GetAsync(number.Trim(), cancellationToken);
        return document is null
            ? Result<DeliveryNoteDocument>.Failure(Error.NotFound("DeliveryNotes.NotFound", "No se encontró el conduce."))
            : Result<DeliveryNoteDocument>.Success(document);
    }

    public async Task<Result<DeliverableInvoice>> GetDeliverableAsync(string invoiceNumber, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(invoiceNumber)) return Result<DeliverableInvoice>.Failure(Error.Validation("DeliveryNotes.InvalidNumber", "El número de factura no es válido."));
        var invoice = await store.GetDeliverableInvoiceAsync(invoiceNumber.Trim(), cancellationToken);
        if (PurchasingProcessService.IdentityError(invoice?.HeaderCount ?? 0, "DeliveryNotes", "la factura") is { } error)
            return Result<DeliverableInvoice>.Failure(error);
        return Result<DeliverableInvoice>.Success(invoice!);
    }

    public async Task<Result<DeliveryNoteSaved>> CreateAsync(DeliveryNoteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || !ProcessRules.ValidNumber(command.InvoiceNumber)
            || !ProcessRules.ValidText(command.Reference, 15) || !ProcessRules.ValidText(command.DeliveredBy, 100)
            || !ProcessRules.ValidText(command.Comment, 200) || !ProcessRules.ValidText(command.ShipName, 200)
            || !ProcessRules.ValidText(command.ShipAddress, 200) || !ProcessRules.ValidText(command.ShipSector, 200)
            || !ProcessRules.ValidText(command.ShipPhone, 40) || command.Lines is null || command.Lines.Count is 0 or > 300
            || command.Lines.Any(line => line is null || line.Position <= 0 || line.Quantity <= 0 || !ProcessRules.HasScale(line.Quantity, 2))
            || command.Lines.GroupBy(line => line.Position).Any(group => group.Count() > 1))
            return Result<DeliveryNoteSaved>.Failure(Error.Validation("DeliveryNotes.InvalidRequest",
                "Revise factura, fecha, textos (referencia 15, entregado por 100, comentario 200) y cantidades (dos decimales, sin repetir renglón)."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<DeliveryNoteSaved>.Failure(actor.Error);
        var invoice = await store.GetDeliverableInvoiceAsync(command.InvoiceNumber.Trim(), cancellationToken);
        if (PurchasingProcessService.IdentityError(invoice?.HeaderCount ?? 0, "DeliveryNotes", "la factura") is { } identity)
            return Result<DeliveryNoteSaved>.Failure(identity);
        if (invoice!.RawStatus != 0)
            return Result<DeliveryNoteSaved>.Failure(Error.Conflict("DeliveryNotes.InvoiceCanceled", "La factura está anulada."));
        var calculated = new List<DeliveryNoteLineCalculation>();
        foreach (var (input, index) in command.Lines.Select((line, index) => (line, index)))
        {
            var source = invoice.Lines.Where(line => line.Position == input.Position).ToArray();
            if (source.Length != 1)
                return Result<DeliveryNoteSaved>.Failure(Error.Conflict("DeliveryNotes.LineNotFound", $"El renglón {input.Position} no existe en la factura."));
            if (input.Quantity > source[0].Pending)
                return Result<DeliveryNoteSaved>.Failure(Error.Conflict("DeliveryNotes.QuantityExceeded",
                    $"La cantidad de {source[0].Description} supera el pendiente por entregar ({source[0].Pending})."));
            calculated.Add(DeliveryNoteRules.FromInvoice(index + 1, source[0], input.Quantity));
        }
        var xml = DeliveryNoteRules.Xml(command, invoice, actor.Value!, calculated);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_inv_conduces",
            [ProcedureParameter.Xml("cDetalle_xml", xml)], "DukeERP:delivery-notes",
            "SELECT COUNT(*) FROM dbo.invdbfconduces WHERE numcon = @Number AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "DeliveryNotes");
        var subtotal = calculated.Sum(line => line.Base);
        var tax = calculated.Sum(line => line.Tax);
        return saved.IsSuccess ? Result<DeliveryNoteSaved>.Success(new(saved.Value!, subtotal, tax, subtotal + tax))
            : Result<DeliveryNoteSaved>.Failure(saved.Error);
    }
}

public sealed record SalesStatisticsFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string GroupBy { get; init; } = "product";
    public string? Search { get; init; }
    public int Top { get; init; } = 100;
}

public sealed record SalesStatisticsRow(
    string Key, string Label, int Documents, decimal Quantity, decimal Sales, decimal Discount, decimal Tax, decimal Cost, decimal Margin);

public sealed record SalesStatistics(
    DateOnly From, DateOnly To, string GroupBy, IReadOnlyList<SalesStatisticsRow> Rows, SalesStatisticsRow Totals);

public interface ISalesStatisticsQueries
{
    Task<IReadOnlyList<SalesStatisticsRow>> GetAsync(SalesStatisticsFilter filter, CancellationToken cancellationToken = default);
}

public sealed class SalesStatisticsService(ISalesStatisticsQueries queries)
{
    public static readonly string[] Groups = ["product", "customer", "month", "day"];

    public async Task<Result<SalesStatistics>> GetAsync(SalesStatisticsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.From < new DateOnly(1753, 1, 1) || filter.To < filter.From || filter.To.DayNumber - filter.From.DayNumber > 3660
            || !Groups.Contains(filter.GroupBy) || filter.Top is < 1 or > 1000 || (filter.Search?.Length ?? 0) > 100)
            return Result<SalesStatistics>.Failure(Error.Validation("SalesStatistics.InvalidFilter",
                "Revise el rango de fechas (máximo 10 años), la agrupación y el límite (1 a 1000)."));
        var rows = await queries.GetAsync(filter with { Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim() }, cancellationToken);
        var totals = new SalesStatisticsRow("", "Total", rows.Sum(row => row.Documents), rows.Sum(row => row.Quantity), rows.Sum(row => row.Sales),
            rows.Sum(row => row.Discount), rows.Sum(row => row.Tax), rows.Sum(row => row.Cost), rows.Sum(row => row.Margin));
        return Result<SalesStatistics>.Success(new(filter.From, filter.To, filter.GroupBy, rows, totals));
    }
}
