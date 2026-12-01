using System.Xml.Linq;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

public sealed record OpeningLineInput
{
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public decimal Quantity { get; init; }
    public decimal Cost { get; init; }
}

public sealed record OpeningCommand
{
    public DateOnly Date { get; init; }
    public int WarehouseId { get; init; } = 1;
    public string Reference { get; init; } = "";
    public IReadOnlyList<OpeningLineInput> Lines { get; init; } = [];
}

public sealed record OpeningLine(
    int Position, int ProductId, int UnitId, string Description, string UnitName, decimal Quantity, decimal PreviousQuantity,
    decimal Factor, decimal PreviousFactor, decimal Cost);

public sealed record StoredOpening(
    string Number, DateOnly Date, int WarehouseId, int? BranchId, string Reference, int RawStatus, bool Processed,
    string AccountingEntry, IReadOnlyList<OpeningLine> Lines, int HeaderCount);

public sealed record EditableOpening(
    string Number, DateOnly Date, int WarehouseId, string Reference, int RawStatus, bool Processed, bool CanEdit,
    bool CanProcess, string? Reason, IReadOnlyList<OpeningLine> Lines);

public sealed record OpeningSaved(string Number, IReadOnlyList<OpeningLine> Lines);

/// <summary>Movimiento calculado al procesar: diferencia entre el conteo (unidades base) y la existencia actual.</summary>
public sealed record OpeningMovement(int ProductId, int BaseUnitId, decimal Quantity, decimal UnitCost, bool IsEntry);

public sealed record OpeningProcessed(string Number, int Entries, int Exits);

public interface IOpeningInventoryProcessStore
{
    Task<IReadOnlyDictionary<int, decimal>> GetStocksAsync(IReadOnlyCollection<int> productIds, int warehouseId, CancellationToken cancellationToken = default);
    Task<StoredOpening?> GetOpeningAsync(string number, CancellationToken cancellationToken = default);
    /// <summary>
    /// Procesa (cierra) un inventario inicial: bajo bloqueo recalcula los movimientos con
    /// <see cref="OpeningInventoryRules.Movements"/>, los registra con pa_inv_registros y marca Procesado.
    /// </summary>
    Task<Result<OpeningProcessed>> ProcessAsync(string number, ProcessActor actor, CancellationToken cancellationToken = default);
}

public static class OpeningInventoryRules
{
    public const string MovementType = "INVENTARIO INICIAL";

    /// <summary>
    /// Regla inferida (sin SP legacy de cierre; configuración 233 "USAR METODO XML EN CIERRE INVENTARIO INICIAL"):
    /// la existencia final por producto/almacén debe igualar el conteo Σ(Canpro × Conpro). Se registra la diferencia
    /// contra el último acumulado: entrada si es positiva, salida si es negativa, al costo unitario capturado ÷ factor.
    /// </summary>
    public static IReadOnlyList<OpeningMovement> Movements(IReadOnlyList<OpeningLine> lines, IReadOnlyDictionary<int, decimal> stocks,
        IReadOnlyDictionary<int, int> baseUnits)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(stocks);
        ArgumentNullException.ThrowIfNull(baseUnits);
        return lines.GroupBy(line => line.ProductId).Select(group =>
        {
            var counted = group.Sum(line => line.Quantity * (line.Factor <= 0 ? 1 : line.Factor));
            var current = stocks.TryGetValue(group.Key, out var stock) ? stock : 0m;
            var difference = ProcessRules.Round(counted - current);
            var weighted = group.Where(line => line.Quantity > 0).ToArray();
            var cost = weighted.Length == 0 ? group.First().Cost / Math.Max(1, group.First().Factor)
                : weighted.Sum(line => line.Cost * line.Quantity) / weighted.Sum(line => line.Quantity * Math.Max(1, line.Factor));
            return new OpeningMovement(group.Key, baseUnits.TryGetValue(group.Key, out var unit) ? unit : group.First().UnitId,
                Math.Abs(difference), ProcessRules.Round(cost, 6), difference > 0);
        }).Where(movement => movement.Quantity != 0).ToArray();
    }

    public static string RegistryXml(IEnumerable<OpeningMovement> movements) => new XElement("Encabezado",
        movements.Select(movement => new XElement("Detalle",
            new XElement("Codpro", movement.ProductId),
            new XElement("Coduni", movement.BaseUnitId),
            new XElement("Cantidad", movement.Quantity),
            new XElement("Precio", ProcessRules.Round(movement.UnitCost)),
            new XElement("Tasa_itbis", 0),
            new XElement("Contenido", 1))))
        .ToString(SaveOptions.DisableFormatting);

    public static string? LockReason(StoredOpening opening)
    {
        ArgumentNullException.ThrowIfNull(opening);
        return opening.RawStatus != 0 ? "El inventario inicial está anulado."
            : opening.Processed ? "El inventario inicial ya fue procesado."
            : opening.AccountingEntry.Length != 0 ? "El inventario inicial tiene asiento contable asociado."
            : null;
    }
}

public sealed class OpeningInventoryProcessService(
    IOpeningInventoryProcessStore store,
    IPurchasingProcessStore catalog,
    IProcedureExecutor executor,
    IOperationalContextAccessor contextAccessor)
{
    public async Task<Result<EditableOpening>> GetEditableAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(number)) return Result<EditableOpening>.Failure(Invalid("El número no es válido."));
        var opening = await store.GetOpeningAsync(number.Trim(), cancellationToken);
        if (PurchasingProcessService.IdentityError(opening?.HeaderCount ?? 0, "OpeningInventory", "el inventario inicial") is { } error)
            return Result<EditableOpening>.Failure(error);
        var reason = OpeningInventoryRules.LockReason(opening!);
        return Result<EditableOpening>.Success(new(opening!.Number, opening.Date, opening.WarehouseId, opening.Reference,
            opening.RawStatus, opening.Processed, reason is null, reason is null && opening.Lines.Count > 0, reason, opening.Lines));
    }

    public Task<Result<OpeningSaved>> CreateAsync(OpeningCommand command, CancellationToken cancellationToken = default) =>
        SaveAsync(null, command, cancellationToken);

    public Task<Result<OpeningSaved>> UpdateAsync(string number, OpeningCommand command, CancellationToken cancellationToken = default) =>
        ProcessRules.ValidNumber(number) ? SaveAsync(number.Trim(), command, cancellationToken)
            : Task.FromResult(Result<OpeningSaved>.Failure(Invalid("El número no es válido.")));

    private async Task<Result<OpeningSaved>> SaveAsync(string? number, OpeningCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || command.WarehouseId is < 1 or > 255 || !ProcessRules.ValidText(command.Reference, 50)
            || command.Lines is null || command.Lines.Count is 0 or > 2000
            || command.Lines.Any(line => line is null || line.ProductId <= 0 || line.UnitId <= 0 || line.Quantity < 0 || line.Cost < 0
                || !ProcessRules.HasScale(line.Quantity, 4) || !ProcessRules.HasScale(line.Cost, 6) || line.Quantity > 99_999_999m)
            || command.Lines.GroupBy(line => (line.ProductId, line.UnitId)).Any(group => group.Count() > 1))
            return Result<OpeningSaved>.Failure(Invalid("Revise fecha, almacén, referencia (50) y renglones (cantidad 4 decimales, costo 6, sin repetir producto/unidad)."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<OpeningSaved>.Failure(actor.Error);
        if (number is not null)
        {
            var current = await store.GetOpeningAsync(number, cancellationToken);
            if (PurchasingProcessService.IdentityError(current?.HeaderCount ?? 0, "OpeningInventory", "el inventario inicial") is { } identity)
                return Result<OpeningSaved>.Failure(identity);
            // El SP MODIFICAR no valida estado y vuelve a poner Procesado en blanco: la API bloquea documentos cerrados.
            if (OpeningInventoryRules.LockReason(current!) is { } locked)
                return Result<OpeningSaved>.Failure(Error.Conflict("OpeningInventory.NotEditable", locked));
        }
        var productIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var units = await catalog.GetUnitsAsync(productIds, cancellationToken);
        var stocks = await store.GetStocksAsync(productIds, command.WarehouseId, cancellationToken);
        var lines = new List<OpeningLine>(command.Lines.Count);
        foreach (var (input, index) in command.Lines.Select((line, index) => (line, index)))
        {
            var unit = units.FirstOrDefault(item => item.ProductId == input.ProductId && item.UnitId == input.UnitId);
            if (unit is null || !unit.IsActive || unit.Factor <= 0)
                return Result<OpeningSaved>.Failure(Error.Validation("OpeningInventory.InvalidProduct",
                    $"El producto {input.ProductId} o su unidad {input.UnitId} no existe o está inactivo."));
            // Inferido: Canant = existencia actual del almacén en unidades base (Conant = 1); Conpro = factor de la unidad contada.
            lines.Add(new(index + 1, input.ProductId, input.UnitId, unit.ProductName, unit.UnitName, input.Quantity,
                ProcessRules.Round(stocks.TryGetValue(input.ProductId, out var stock) ? stock : 0m, 4), ProcessRules.Round(unit.Factor, 4), 1m, input.Cost));
        }
        var xml = new XElement("Encabezado",
            new XElement("Numero", number ?? ""),
            new XElement("Proceso", number is null ? "INSERTAR" : "MODIFICAR"),
            new XElement("Fecha", ProcessRules.Date(command.Date)),
            new XElement("Codemp", actor.Value!.UserId),
            new XElement("Codalm", command.WarehouseId),
            new XElement("Sucursal", actor.Value.Branch),
            new XElement("Refreg", command.Reference.Trim()),
            lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId), new XElement("Coduni", line.UnitId),
                new XElement("Canpro", line.Quantity), new XElement("Canant", line.PreviousQuantity),
                new XElement("Conpro", line.Factor), new XElement("Conant", line.PreviousFactor),
                new XElement("Orden", line.Position), new XElement("Costo", line.Cost))))
            .ToString(SaveOptions.DisableFormatting);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_Inv_inventario_inicial",
            [ProcedureParameter.Xml("cDetalle_xml", xml)], "DukeERP:opening-inventory",
            "SELECT COUNT(*) FROM Duke_comun.dbo.Invdbfinventarioinicial WHERE Numero = @Number AND Nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "OpeningInventory", number);
        return saved.IsSuccess ? Result<OpeningSaved>.Success(new(saved.Value!, lines)) : Result<OpeningSaved>.Failure(saved.Error);
    }

    public async Task<Result<OpeningProcessed>> ProcessAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(number)) return Result<OpeningProcessed>.Failure(Invalid("El número no es válido."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<OpeningProcessed>.Failure(actor.Error);
        return await store.ProcessAsync(number.Trim(), actor.Value!, cancellationToken);
    }

    private static Error Invalid(string message) => Error.Validation("OpeningInventory.InvalidRequest", message);
}
