using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

public sealed record ProductoPrecio(int Codigo, string Descripcion, string? Referencia, int Departamento,
    string? DepartamentoDescripcion, int Marca, string? MarcaDescripcion, decimal Costo, decimal PrecioContado,
    decimal PrecioCredito, decimal PrecioEspecial);

public sealed record FiltroPrecios(int? Departamento, int? Marca, string? Search, IReadOnlyList<int>? Productos);

public enum TipoAjustePrecio
{
    Porcentaje,
    Monto
}

public sealed record CambioPrecioMasivo(FiltroPrecios Filtro, bool Contado, bool Credito, bool Especial,
    TipoAjustePrecio Tipo, decimal Valor);

public sealed record PreciosProducto(decimal PrecioContado, decimal PrecioCredito, decimal PrecioEspecial);

public sealed record NuevoPrecio(int Codigo, string Descripcion, decimal Costo, PreciosProducto Anterior, PreciosProducto Nuevo)
{
    public bool BajoCosto => Costo > 0 && (Nuevo.PrecioContado < Costo || Nuevo.PrecioCredito < Costo ||
        Nuevo.PrecioEspecial < Costo);
}

public sealed record ResumenCambioPrecio(int Total, int BajoCosto, IReadOnlyList<NuevoPrecio> Muestra);

public interface ICambioPrecioStore
{
    Task<PagedResult<ProductoPrecio>> ListarAsync(FiltroPrecios filtro, int page, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Productos activos que cumplen el filtro (como máximo <paramref name="maximo"/> + 1).</summary>
    Task<IReadOnlyList<ProductoPrecio>> SeleccionarAsync(FiltroPrecios filtro, int maximo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Actualiza InvdbfProductos y su unidad base en invdbfproductosunidad dentro de una transacción.
    /// Falla con conflicto si algún precio cambió desde la lectura (concurrencia optimista).
    /// </summary>
    Task<Result<int>> AplicarAsync(IReadOnlyList<NuevoPrecio> cambios, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OpcionReferencia>> ListarDepartamentosAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpcionReferencia>> ListarMarcasAsync(CancellationToken cancellationToken = default);
}

public static class CambioPrecioErrors
{
    public const int MaximoProductos = 2000;
    public const int MaximoProductosExplicitos = 500;

    public static Error SinCampos { get; } =
        Error.Validation("CambioPrecio.SinCampos", "Elige al menos un precio (contado, crédito o especial).");
    public static Error SinFiltro { get; } = Error.Validation("CambioPrecio.SinFiltro",
        "Indica un departamento, una marca, una búsqueda o productos concretos.");
    public static Error ValorInvalido(string detalle) => Error.Validation("CambioPrecio.ValorInvalido", detalle);
    public static Error DemasiadosProductosExplicitos { get; } = Error.Validation("CambioPrecio.DemasiadosProductosExplicitos",
        $"Se pueden elegir hasta {MaximoProductosExplicitos} productos concretos por operación.");
    public static Error SinProductos { get; } =
        Error.Validation("CambioPrecio.SinProductos", "Ningún producto activo cumple el filtro.");
    public static Error DemasiadosProductos { get; } = Error.Validation("CambioPrecio.DemasiadosProductos",
        $"El filtro abarca más de {MaximoProductos} productos. Refina la selección.");
    public static Error PrecioNegativo(int codigo) =>
        Error.Validation("CambioPrecio.PrecioNegativo", $"El producto {codigo} quedaría con un precio negativo.");
    public static Error ProductoNoEncontrado(int codigo) =>
        Error.NotFound("CambioPrecio.ProductoNoEncontrado", $"El producto {codigo} no existe o está anulado.");
    public static Error Concurrencia { get; } = Error.Conflict("CambioPrecio.Concurrencia",
        "Otro usuario cambió precios de la selección. Vuelve a calcular la vista previa.");
}

public sealed class CambioPrecioService(ICambioPrecioStore store)
{
    public Task<PagedResult<ProductoPrecio>> ListarAsync(FiltroPrecios filtro, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        store.ListarAsync(Normalizar(filtro), Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);

    public async Task<Result<ResumenCambioPrecio>> PrevisualizarAsync(CambioPrecioMasivo cambio,
        CancellationToken cancellationToken = default)
    {
        var calculo = await CalcularAsync(cambio, cancellationToken);
        return calculo.IsFailure
            ? Result<ResumenCambioPrecio>.Failure(calculo.Error)
            : Result<ResumenCambioPrecio>.Success(Resumir(calculo.Value!));
    }

    public async Task<Result<ResumenCambioPrecio>> AplicarAsync(CambioPrecioMasivo cambio,
        CancellationToken cancellationToken = default)
    {
        var calculo = await CalcularAsync(cambio, cancellationToken);
        if (calculo.IsFailure) return Result<ResumenCambioPrecio>.Failure(calculo.Error);
        var aplicado = await store.AplicarAsync(calculo.Value!, cancellationToken);
        return aplicado.IsFailure
            ? Result<ResumenCambioPrecio>.Failure(aplicado.Error)
            : Result<ResumenCambioPrecio>.Success(Resumir(calculo.Value!));
    }

    public async Task<Result<NuevoPrecio>> ActualizarProductoAsync(int codigo, PreciosProducto precios,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(precios);
        if (precios.PrecioContado < 0 || precios.PrecioCredito < 0 || precios.PrecioEspecial < 0)
            return Result<NuevoPrecio>.Failure(CambioPrecioErrors.PrecioNegativo(codigo));
        if (new[] { precios.PrecioContado, precios.PrecioCredito, precios.PrecioEspecial }.Any(value => value >= 10_000_000_000m))
            return Result<NuevoPrecio>.Failure(CambioPrecioErrors.ValorInvalido("El precio excede el máximo permitido."));
        var productos = await store.SeleccionarAsync(new(null, null, null, [codigo]), 1, cancellationToken);
        var producto = productos.FirstOrDefault(item => item.Codigo == codigo);
        if (producto is null) return Result<NuevoPrecio>.Failure(CambioPrecioErrors.ProductoNoEncontrado(codigo));
        var nuevo = new NuevoPrecio(codigo, producto.Descripcion, producto.Costo, Precios(producto), new(
            Redondear(precios.PrecioContado), Redondear(precios.PrecioCredito), Redondear(precios.PrecioEspecial)));
        var aplicado = await store.AplicarAsync([nuevo], cancellationToken);
        return aplicado.IsFailure ? Result<NuevoPrecio>.Failure(aplicado.Error) : Result<NuevoPrecio>.Success(nuevo);
    }

    public Task<IReadOnlyList<OpcionReferencia>> ListarDepartamentosAsync(CancellationToken cancellationToken = default) =>
        store.ListarDepartamentosAsync(cancellationToken);

    public Task<IReadOnlyList<OpcionReferencia>> ListarMarcasAsync(CancellationToken cancellationToken = default) =>
        store.ListarMarcasAsync(cancellationToken);

    /// <summary>
    /// Regla inferida (sin código FoxPro): porcentaje → precio × (1 + valor/100); monto → precio + valor;
    /// redondeo a 2 decimales (numeric(18,2)). Los márgenes bencon/bencre/benesp no se recalculan.
    /// </summary>
    public static decimal Calcular(decimal precio, TipoAjustePrecio tipo, decimal valor) => Redondear(tipo switch
    {
        TipoAjustePrecio.Porcentaje => precio * (1 + valor / 100m),
        _ => precio + valor
    });

    private async Task<Result<IReadOnlyList<NuevoPrecio>>> CalcularAsync(CambioPrecioMasivo cambio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cambio);
        if (!cambio.Contado && !cambio.Credito && !cambio.Especial)
            return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.SinCampos);
        var valido = cambio.Tipo switch
        {
            TipoAjustePrecio.Porcentaje => cambio.Valor is > -100m and <= 1000m && cambio.Valor != 0,
            TipoAjustePrecio.Monto => Math.Abs(cambio.Valor) <= 1_000_000_000m && cambio.Valor != 0,
            _ => false
        };
        if (!valido)
        {
            return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.ValorInvalido(cambio.Tipo == TipoAjustePrecio.Porcentaje
                ? "El porcentaje debe ser distinto de cero, mayor que -100 y menor o igual a 1000."
                : "El monto debe ser distinto de cero y no superar 1,000,000,000."));
        }
        if (cambio.Filtro?.Productos is { Count: > CambioPrecioErrors.MaximoProductosExplicitos })
            return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.DemasiadosProductosExplicitos);
        var filtro = Normalizar(cambio.Filtro);
        if (filtro.Departamento is null && filtro.Marca is null && filtro.Search is null && filtro.Productos is not { Count: > 0 })
            return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.SinFiltro);

        var productos = await store.SeleccionarAsync(filtro, CambioPrecioErrors.MaximoProductos, cancellationToken);
        if (productos.Count == 0) return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.SinProductos);
        if (productos.Count > CambioPrecioErrors.MaximoProductos)
            return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.DemasiadosProductos);

        var resultado = new List<NuevoPrecio>(productos.Count);
        foreach (var producto in productos)
        {
            var nuevo = new PreciosProducto(
                cambio.Contado ? Calcular(producto.PrecioContado, cambio.Tipo, cambio.Valor) : producto.PrecioContado,
                cambio.Credito ? Calcular(producto.PrecioCredito, cambio.Tipo, cambio.Valor) : producto.PrecioCredito,
                cambio.Especial ? Calcular(producto.PrecioEspecial, cambio.Tipo, cambio.Valor) : producto.PrecioEspecial);
            if (nuevo.PrecioContado < 0 || nuevo.PrecioCredito < 0 || nuevo.PrecioEspecial < 0)
                return Result<IReadOnlyList<NuevoPrecio>>.Failure(CambioPrecioErrors.PrecioNegativo(producto.Codigo));
            resultado.Add(new(producto.Codigo, producto.Descripcion, producto.Costo, Precios(producto), nuevo));
        }
        return Result<IReadOnlyList<NuevoPrecio>>.Success(resultado);
    }

    private static ResumenCambioPrecio Resumir(IReadOnlyList<NuevoPrecio> cambios) =>
        new(cambios.Count, cambios.Count(item => item.BajoCosto), cambios.Take(100).ToArray());

    private static PreciosProducto Precios(ProductoPrecio producto) =>
        new(producto.PrecioContado, producto.PrecioCredito, producto.PrecioEspecial);

    private static decimal Redondear(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static FiltroPrecios Normalizar(FiltroPrecios? filtro) => new(
        filtro?.Departamento is > 0 ? filtro.Departamento : null,
        filtro?.Marca is > 0 ? filtro.Marca : null,
        string.IsNullOrWhiteSpace(filtro?.Search) ? null : filtro.Search.Trim(),
        filtro?.Productos is { Count: > 0 } productos ? productos.Where(item => item > 0).Distinct().Take(CambioPrecioErrors.MaximoProductosExplicitos).ToArray() : null);
}
