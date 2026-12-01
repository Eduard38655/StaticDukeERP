using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Facturacion;

public sealed record PriceListSummary(int Number, DateTime Date, string Description, bool IsCanceled, int Products);

public sealed record PriceListLine(int ProductId, int UnitId, decimal Price, int Order, string ProductDescription, string UnitDescription);

public sealed record PriceListDetail(int Number, DateTime Date, string Description, bool IsCanceled, IReadOnlyList<PriceListLine> Lines);

public sealed record PriceListLineInput
{
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public decimal Price { get; init; }
}

public sealed record SavePriceListCommand
{
    public DateOnly Date { get; init; }
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<PriceListLineInput> Lines { get; init; } = [];
}

/// <summary>Precios por producto y unidad (Duke_Comun.dbo.invdbfproductosunidad): contado, crédito y especiales 1-4.</summary>
public sealed record ProductUnitPrices(int ProductId, string ProductDescription, int UnitId, string UnitDescription, bool IsBaseUnit,
    decimal CashPrice, decimal CreditPrice, decimal Special1, decimal Special2, decimal Special3, decimal Special4);

public sealed record SpecialPriceChange
{
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public decimal Special1 { get; init; }
    public decimal Special2 { get; init; }
    public decimal Special3 { get; init; }
    public decimal Special4 { get; init; }

    /// <summary>Valores leídos al cargar; si cambiaron entretanto el cambio se rechaza.</summary>
    public decimal PreviousSpecial1 { get; init; }
    public decimal PreviousSpecial2 { get; init; }
    public decimal PreviousSpecial3 { get; init; }
    public decimal PreviousSpecial4 { get; init; }
}

public sealed record PriceResolution(int ProductId, int UnitId, int CustomerPriceLevel, decimal CashPrice, decimal CreditPrice,
    decimal Special1, decimal Special2, decimal Special3, decimal Special4, decimal? ListPrice, decimal SuggestedPrice, string Rule);

public sealed record PriceLookup(int CustomerPriceLevel, ProductUnitPrices Prices, decimal? ListPrice);

public interface IPriceListStore
{
    Task<PagedResult<PriceListSummary>> ListAsync(string? search, bool includeCanceled, int page, int pageSize, CancellationToken cancellationToken);
    Task<PriceListDetail?> GetAsync(int number, CancellationToken cancellationToken);
    Task<bool> ProductUnitsExistAsync(IReadOnlyList<(int ProductId, int UnitId)> pairs, CancellationToken cancellationToken);
    Task<Result<int>> CreateAsync(SavePriceListCommand command, CancellationToken cancellationToken);
    Task<Result<int>> UpdateAsync(int number, SavePriceListCommand command, CancellationToken cancellationToken);
    Task<Result<int>> CancelAsync(int number, CancellationToken cancellationToken);
    Task<PagedResult<ProductUnitPrices>> ListUnitPricesAsync(string? search, bool onlySpecial, int page, int pageSize, CancellationToken cancellationToken);
    Task<Result<int>> UpdateSpecialPricesAsync(IReadOnlyList<SpecialPriceChange> changes, CancellationToken cancellationToken);
    Task<PriceLookup?> LookupAsync(int customerId, int productId, int unitId, int? listNumber, CancellationToken cancellationToken);
}

public static class PriceListErrors
{
    public static readonly Error NotFound = Error.NotFound("PriceList.NotFound", "La lista de precios no existe.");
    public static readonly Error Canceled = Error.Conflict("PriceList.Canceled", "La lista de precios está anulada.");
    public static readonly Error Concurrency = Error.Conflict("PriceList.Concurrency", "Los precios cambiaron desde que se cargaron. Vuelva a consultarlos.");
    public static readonly Error ProductNotFound = Error.NotFound("PriceList.ProductNotFound", "El producto, la unidad o el cliente no existe.");
    public static Error Invalid(string message) => Error.Validation("PriceList.Invalid", message);
}

/// <summary>
/// Mantenimiento de listas de precios (Duke_Comun.dbo.invdbflistaprecios / invdbfdetlistaprecios) y de los precios
/// especiales por unidad. No existe procedimiento pa_* para estas tablas ni ninguna rutina SQL de ventas que las lea.
/// </summary>
public sealed class PriceListService(IPriceListStore store)
{
    public const int MaxLines = 2000;

    public Task<PagedResult<PriceListSummary>> ListAsync(string? search, bool includeCanceled, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        store.ListAsync(Normalize(search), includeCanceled, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);

    public async Task<Result<PriceListDetail>> GetAsync(int number, CancellationToken cancellationToken = default)
    {
        var detail = number > 0 ? await store.GetAsync(number, cancellationToken) : null;
        return detail is null ? Result<PriceListDetail>.Failure(PriceListErrors.NotFound) : Result<PriceListDetail>.Success(detail);
    }

    public async Task<Result<int>> CreateAsync(SavePriceListCommand command, CancellationToken cancellationToken = default)
    {
        var error = await ValidateAsync(command, cancellationToken);
        return error is not null ? Result<int>.Failure(error) : await store.CreateAsync(command, cancellationToken);
    }

    public async Task<Result<int>> UpdateAsync(int number, SavePriceListCommand command, CancellationToken cancellationToken = default)
    {
        if (number <= 0) return Result<int>.Failure(PriceListErrors.NotFound);
        var error = await ValidateAsync(command, cancellationToken);
        return error is not null ? Result<int>.Failure(error) : await store.UpdateAsync(number, command, cancellationToken);
    }

    public Task<Result<int>> CancelAsync(int number, CancellationToken cancellationToken = default) =>
        number <= 0 ? Task.FromResult(Result<int>.Failure(PriceListErrors.NotFound)) : store.CancelAsync(number, cancellationToken);

    public Task<PagedResult<ProductUnitPrices>> ListUnitPricesAsync(string? search, bool onlySpecial, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        store.ListUnitPricesAsync(Normalize(search), onlySpecial, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);

    public async Task<Result<int>> UpdateSpecialPricesAsync(IReadOnlyList<SpecialPriceChange> changes, CancellationToken cancellationToken = default)
    {
        if (changes is null || changes.Count is 0 or > 500) return Result<int>.Failure(PriceListErrors.Invalid("Indique entre 1 y 500 precios a cambiar."));
        if (changes.Any(change => change is null || change.ProductId <= 0 || change.UnitId <= 0
                || !IsPrice(change.Special1) || !IsPrice(change.Special2) || !IsPrice(change.Special3) || !IsPrice(change.Special4)))
            return Result<int>.Failure(PriceListErrors.Invalid("Los precios deben ser montos de 0 a 999,999,999.99 con dos decimales."));
        if (changes.Select(change => (change.ProductId, change.UnitId)).Distinct().Count() != changes.Count)
            return Result<int>.Failure(PriceListErrors.Invalid("Cada producto y unidad sólo puede aparecer una vez."));
        return await store.UpdateSpecialPricesAsync(changes, cancellationToken);
    }

    public async Task<Result<PriceResolution>> ResolveAsync(int customerId, int productId, int unitId, int invoiceKind, int? listNumber,
        CancellationToken cancellationToken = default)
    {
        if (customerId <= 0 || productId <= 0 || unitId <= 0 || invoiceKind is not (0 or 1) || listNumber is <= 0)
            return Result<PriceResolution>.Failure(PriceListErrors.Invalid("Cliente, producto, unidad o condición no válidos."));
        var lookup = await store.LookupAsync(customerId, productId, unitId, listNumber, cancellationToken);
        return lookup is null
            ? Result<PriceResolution>.Failure(PriceListErrors.ProductNotFound)
            : Result<PriceResolution>.Success(PriceResolver.Resolve(lookup, invoiceKind));
    }

    private async Task<Error?> ValidateAsync(SavePriceListCommand command, CancellationToken cancellationToken)
    {
        if (command is null) return PriceListErrors.Invalid("Indique los datos de la lista.");
        if (command.Date == default || command.Date.Year < 1990) return PriceListErrors.Invalid("La fecha no es válida.");
        var description = command.Description?.Trim() ?? string.Empty;
        if (description.Length is 0 or > 150) return PriceListErrors.Invalid("La descripción es obligatoria (máximo 150 caracteres).");
        if (command.Lines is null || command.Lines.Count is 0 or > MaxLines) return PriceListErrors.Invalid($"Agregue entre 1 y {MaxLines} productos.");
        if (command.Lines.Any(line => line is null || line.ProductId <= 0 || line.UnitId <= 0 || !IsPrice(line.Price)))
            return PriceListErrors.Invalid("Cada producto debe tener unidad y un precio de 0 a 999,999,999.99 con dos decimales.");
        var pairs = command.Lines.Select(line => (line.ProductId, line.UnitId)).ToArray();
        if (pairs.Distinct().Count() != pairs.Length) return PriceListErrors.Invalid("Un producto con la misma unidad no puede repetirse en la lista.");
        return await store.ProductUnitsExistAsync(pairs, cancellationToken) ? null : PriceListErrors.ProductNotFound;
    }

    private static bool IsPrice(decimal value) => value is >= 0 and <= 999_999_999.99m && decimal.Round(value, 2) == value;

    private static string? Normalize(string? search) => string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)];
}

/// <summary>
/// Precio sugerido [inferido]: ninguna rutina SQL de ventas lee niveles ni listas; los clientes tienen tippre = 0 y las listas
/// están vacías. Regla documentada: lista elegida con precio para el producto/unidad → ese precio; nivel del cliente 2 → crédito,
/// 3 → especial, 4-6 → especial 2-4; en otro caso contado (o crédito si la condición es crédito).
/// </summary>
public static class PriceResolver
{
    public static PriceResolution Resolve(PriceLookup lookup, int invoiceKind)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        var prices = lookup.Prices;
        var (price, rule) = lookup.ListPrice is { } listPrice
            ? (listPrice, "Lista de precios")
            : lookup.CustomerPriceLevel switch
            {
                2 => (prices.CreditPrice, "Nivel del cliente: crédito"),
                3 => (prices.Special1, "Nivel del cliente: especial"),
                4 => (prices.Special2, "Nivel del cliente: especial 2"),
                5 => (prices.Special3, "Nivel del cliente: especial 3"),
                6 => (prices.Special4, "Nivel del cliente: especial 4"),
                _ => invoiceKind == 1 ? (prices.CreditPrice, "Condición crédito") : (prices.CashPrice, "Condición contado")
            };
        if (price <= 0 && lookup.ListPrice is null && prices.CashPrice > 0) (price, rule) = (prices.CashPrice, rule + " (sin precio; se usa contado)");
        return new PriceResolution(prices.ProductId, prices.UnitId, lookup.CustomerPriceLevel, prices.CashPrice, prices.CreditPrice,
            prices.Special1, prices.Special2, prices.Special3, prices.Special4, lookup.ListPrice, price, rule);
    }
}
