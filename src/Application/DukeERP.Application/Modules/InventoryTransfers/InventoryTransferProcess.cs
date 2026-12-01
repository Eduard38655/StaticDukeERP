using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryTransfers;

/// <summary>
/// Transferencias entre almacenes (programa legacy INVPROTRANSFERENCIAS, sin código en invdbfprogramas). Escritura con
/// los procedimientos existentes pa_Inv_transferencias y pa_Inv_transferencias_cancelacion, llamados tal cual.
/// Defecto heredado: el procedimiento solo registra la SALIDA del almacén de origen; no hay SP de recepción (Esttra/Usurec).
/// </summary>
public sealed record TransferFilter
{
    public string? Search { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? RawStatus { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record TransferSummary(
    string Number, DateTime Date, int OriginId, string OriginName, int DestinationId, string DestinationName, string Note,
    decimal Total, int RawStatus, int ReceptionStatus, int? BranchId);

public sealed record TransferLine(
    int Position, int ProductId, string Description, int UnitId, string UnitName, decimal Quantity, decimal UnitCost, decimal Factor, decimal Amount);

public sealed record TransferDocument(
    TransferSummary Header, int UserId, string UserName, DateTime? CanceledAt, string CancellationReason, IReadOnlyList<TransferLine> Lines);

public sealed record TransferLineInput
{
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public decimal Quantity { get; init; }
}

public sealed record TransferCommand
{
    public DateOnly Date { get; init; }
    public int OriginId { get; init; }
    public int DestinationId { get; init; }
    public string Note { get; init; } = "";
    public IReadOnlyList<TransferLineInput> Lines { get; init; } = [];
}

public sealed record TransferLineCalculation(
    int Position, int ProductId, int UnitId, string Description, decimal Quantity, decimal UnitCost, decimal Factor, decimal Amount);

public sealed record TransferSaved(string Number, decimal Total, IReadOnlyList<TransferLineCalculation> Lines);

/// <summary>Cabecera mínima para validar la anulación antes de llamar al procedimiento.</summary>
public sealed record TransferCancellationHeader(int Count, int RawStatus, int ReceptionStatus, int? BranchId);

public interface IInventoryTransferStore
{
    Task<PagedResult<TransferSummary>> GetAllAsync(TransferFilter filter, CancellationToken cancellationToken = default);
    Task<TransferDocument?> GetAsync(string number, CancellationToken cancellationToken = default);
    Task<TransferCancellationHeader?> GetCancellationHeaderAsync(string number, CancellationToken cancellationToken = default);
}

public static class TransferRules
{
    public const int MaximumLines = 300;

    /// <summary>
    /// Inferido: el precio de transferencia es el costo de la unidad (invdbfproductosunidad.cospro), igual que Moncos;
    /// importe = R(cantidad × costo); total = Σ importes. Sin ITBIS (Monitb = 0, Tasa_itbis = 0).
    /// </summary>
    public static TransferLineCalculation Calculate(int position, ProductUnitInfo unit, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var cost = ProcessRules.Round(unit.Cost);
        return new(position, unit.ProductId, unit.UnitId, unit.ProductName, quantity, cost, unit.Factor, ProcessRules.Round(quantity * cost));
    }

    /// <summary>
    /// XML de pa_Inv_transferencias. El INSERT del detalle lee Cantra/Pretra y pa_inv_registros lee Cantidad/Precio del
    /// mismo nodo Detalle: se envían ambos. Los nodos que el SP lee como Int van sin decimales.
    /// </summary>
    public static string Xml(TransferCommand command, ProcessActor actor, IReadOnlyList<TransferLineCalculation> lines)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(lines);
        return new XElement("Encabezado",
            new XElement("Numtra", ""),
            new XElement("Fectra", ProcessRules.Date(command.Date)),
            new XElement("Almori", command.OriginId),
            new XElement("Almdes", command.DestinationId),
            new XElement("Tottra", ProcessRules.Number(lines.Sum(line => line.Amount))),
            new XElement("Codusu", actor.UserId),
            new XElement("Esttra", 0),
            new XElement("Nottra", PurchasingXml.Truncate(command.Note.Trim(), 100)),
            new XElement("Usurec", 0),
            new XElement("Fecrec", "1900-01-01"),
            new XElement("Horrec", ""),
            new XElement("Sucursal", actor.Branch),
            new XElement("Codtra", ""),
            lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Cantra", ProcessRules.Number(line.Quantity)),
                new XElement("Pretra", ProcessRules.Number(line.UnitCost)),
                new XElement("Coduni", line.UnitId),
                new XElement("Numord", line.Position),
                new XElement("Contenido", ProcessRules.Number(ProcessRules.Round(line.Quantity * line.Factor, 4))),
                new XElement("Conuni", ProcessRules.Number(ProcessRules.Round(line.Factor, 4))),
                new XElement("Moncos", ProcessRules.Number(line.UnitCost)),
                new XElement("Monitb", 0),
                new XElement("Tasa_itbis", 0),
                new XElement("Cantidad", ProcessRules.Number(line.Quantity)),
                new XElement("Precio", ProcessRules.Number(line.UnitCost)))))
            .ToString(SaveOptions.DisableFormatting);
    }
}

public sealed class InventoryTransferService(
    IInventoryTransferStore store,
    IPurchasingProcessStore lookups,
    IProcedureExecutor executor,
    IOperationalContextAccessor contextAccessor)
{
    private const string Prefix = "Transfers";

    public async Task<Result<PagedResult<TransferSummary>>> GetAllAsync(TransferFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Page is < 1 or > 1_000_000 || filter.PageSize is < 1 or > 100 || (filter.Search?.Length ?? 0) > 100
            || filter.RawStatus is < 0 or > 1 || (filter.From is { } from && filter.To is { } to && from > to))
            return Result<PagedResult<TransferSummary>>.Failure(Error.Validation("Transfers.InvalidFilter", "Revise los filtros de búsqueda."));
        return Result<PagedResult<TransferSummary>>.Success(await store.GetAllAsync(
            filter with { Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim() }, cancellationToken));
    }

    public async Task<Result<TransferDocument>> GetAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(number)) return Result<TransferDocument>.Failure(Error.Validation("Transfers.InvalidNumber", "El número no es válido."));
        var document = await store.GetAsync(number.Trim(), cancellationToken);
        return document is null
            ? Result<TransferDocument>.Failure(Error.NotFound("Transfers.NotFound", "No se encontró la transferencia."))
            : Result<TransferDocument>.Success(document);
    }

    public Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default) =>
        lookups.SearchProductsAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)],
            warehouseId is > 0 and <= 255 ? warehouseId : null, cancellationToken);

    public async Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(int productId, CancellationToken cancellationToken = default) =>
        productId <= 0 ? [] : (await lookups.GetUnitsAsync([productId], cancellationToken)).Where(unit => unit.IsActive).ToArray();

    public Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default) =>
        lookups.GetWarehousesAsync(cancellationToken);

    public async Task<Result<TransferSaved>> CreateAsync(TransferCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || command.Date.Year > 9998 || command.OriginId is < 1 or > 255
            || command.DestinationId is < 1 or > 255 || !ProcessRules.ValidText(command.Note, 100)
            || command.Lines is null || command.Lines.Count is 0 or > TransferRules.MaximumLines
            || command.Lines.Any(line => line is null || line.ProductId <= 0 || line.UnitId <= 0 || line.Quantity <= 0
                || line.Quantity > 9_999_999_999m || !ProcessRules.HasScale(line.Quantity, 2)))
            return Result<TransferSaved>.Failure(Error.Validation("Transfers.InvalidRequest",
                "Revise fecha, almacenes, nota (máximo 100) y renglones (1 a 300, cantidades positivas con dos decimales)."));
        // Inferido: el SP no lo valida; una transferencia al mismo almacén solo rebajaría existencia.
        if (command.OriginId == command.DestinationId)
            return Result<TransferSaved>.Failure(Error.Validation("Transfers.SameWarehouse", "El almacén de destino debe ser distinto del de origen."));
        if (command.Lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1))
            return Result<TransferSaved>.Failure(Error.Validation("Transfers.DuplicateProduct", "Cada producto debe aparecer una sola vez."));

        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<TransferSaved>.Failure(actor.Error);

        var warehouses = await lookups.GetWarehousesAsync(cancellationToken);
        if (warehouses.All(item => item.Id != command.OriginId) || warehouses.All(item => item.Id != command.DestinationId))
            return Result<TransferSaved>.Failure(Error.Validation("Transfers.InvalidWarehouse", "El almacén de origen o de destino no existe o está inactivo."));

        var units = await lookups.GetUnitsAsync(command.Lines.Select(line => line.ProductId).Distinct().ToArray(), cancellationToken);
        var calculated = new List<TransferLineCalculation>();
        foreach (var (input, index) in command.Lines.Select((line, index) => (line, index)))
        {
            var unit = units.Where(item => item.ProductId == input.ProductId && item.UnitId == input.UnitId).ToArray();
            if (unit.Length != 1 || !unit[0].IsActive || unit[0].Factor <= 0)
                return Result<TransferSaved>.Failure(Error.Validation("Transfers.InvalidUnit",
                    $"El producto {input.ProductId} no tiene la unidad {input.UnitId} activa."));
            calculated.Add(TransferRules.Calculate(index + 1, unit[0], input.Quantity));
        }

        var xml = TransferRules.Xml(command, actor.Value!, calculated);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_Inv_transferencias",
            [ProcedureParameter.Xml("cDetalle_xml", xml)], "DukeERP:inventory-transfers",
            "SELECT COUNT(*) FROM dbo.Invdbftransferencia WHERE numtra = @Number AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, Prefix);
        return saved.IsSuccess
            ? Result<TransferSaved>.Success(new(saved.Value!, calculated.Sum(line => line.Amount), calculated))
            : Result<TransferSaved>.Failure(saved.Error);
    }

    /// <summary>
    /// pa_Inv_transferencias_cancelacion tal cual: devuelve la mercancía al almacén de origen ('CANC. TRANSF.'), exige período
    /// contable abierto y permiso 9 de nomdbfpermisos2 para fechas anteriores; rechaza transferencias recibidas (Esttra = 1).
    /// </summary>
    public async Task<Result<DocumentCanceled>> CancelAsync(string number, CancelDocumentCommand command, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidCancellation(number, command))
            return Result<DocumentCanceled>.Failure(Error.Validation("Transfers.InvalidCancellation",
                "Revise número, fecha y motivo obligatorio (máximo 100 caracteres)."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<DocumentCanceled>.Failure(actor.Error);
        number = number.Trim();
        var header = await store.GetCancellationHeaderAsync(number, cancellationToken);
        if (PurchasingProcessService.IdentityError(header?.Count ?? 0, Prefix, "la transferencia") is { } identity)
            return Result<DocumentCanceled>.Failure(identity);
        if (header!.RawStatus != 0)
            return Result<DocumentCanceled>.Failure(Error.Conflict("Transfers.AlreadyCanceled", "La transferencia ya está anulada."));
        if (header.ReceptionStatus == 1)
            return Result<DocumentCanceled>.Failure(Error.Conflict("Transfers.Received", "La transferencia fue recibida, no se puede anular."));
        var branch = header.BranchId is > 0 and <= 255 ? header.BranchId.Value : actor.Value!.Branch;
        var reason = command.Reason.Trim();
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_Inv_transferencias_cancelacion",
        [
            ProcedureParameter.Text("Numtra", number, 10),
            ProcedureParameter.Text("Notcan", reason, 100),
            ProcedureParameter.Date("Feccan", command.Date),
            ProcedureParameter.WholeNumber("Usucan", actor.Value!.UserId),
            ProcedureParameter.TinyInt("Codanu", command.CancellationTypeId),
            ProcedureParameter.TinyInt("Sucursal", branch),
        ], "DukeERP:cancel:Transfers", "SELECT COUNT(*) FROM dbo.Invdbftransferencia WHERE numtra = @Number AND nulo = 1;", null), cancellationToken);
        var result = ProcessRules.Interpret(outcome, Prefix, number);
        return result.IsSuccess
            ? Result<DocumentCanceled>.Success(new(number, command.Date, reason))
            : Result<DocumentCanceled>.Failure(result.Error);
    }
}
