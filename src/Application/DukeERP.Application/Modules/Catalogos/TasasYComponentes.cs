using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

/// <summary>Período de dbo.invdbfitbis (programa 707 invmanitbis). Tasa1 general, Tasa2 reducida (inferido).</summary>
public sealed record TasaItbisPeriodo(int Numero, DateTime Desde, DateTime Hasta, decimal Tasa1, decimal Tasa2);

public sealed record TasaItbisEntrada(DateTime Desde, DateTime Hasta, decimal Tasa1, decimal Tasa2);

public interface ITasaItbisStore
{
    Task<IReadOnlyList<TasaItbisPeriodo>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserta (numero = null) o actualiza el período. <paramref name="validar"/> se ejecuta bajo bloqueo
    /// con los períodos vigentes en la base para impedir solapes concurrentes.
    /// </summary>
    Task<Result<TasaItbisPeriodo>> GuardarAsync(int? numero, TasaItbisEntrada entrada,
        Func<IReadOnlyList<TasaItbisPeriodo>, Error?> validar, CancellationToken cancellationToken = default);
}

public static class TasaItbisErrors
{
    public static Error RangoInvalido { get; } =
        Error.Validation("TasaItbis.RangoInvalido", "La fecha inicial debe ser anterior o igual a la final.");
    public static Error TasaInvalida { get; } =
        Error.Validation("TasaItbis.TasaInvalida", "Las tasas deben estar entre 0 y 100.");
    public static Error Solapado(int numero) =>
        Error.Conflict("TasaItbis.Solapado", $"El período se solapa con el período {numero}.");
    public static Error NoEncontrado(int numero) =>
        Error.NotFound("TasaItbis.NoEncontrado", $"No existe el período {numero}.");
}

public sealed class TasaItbisService(ITasaItbisStore store)
{
    public Task<IReadOnlyList<TasaItbisPeriodo>> ListarAsync(CancellationToken cancellationToken = default) =>
        store.ListarAsync(cancellationToken);

    public Task<Result<TasaItbisPeriodo>> CrearAsync(TasaItbisEntrada entrada, CancellationToken cancellationToken = default) =>
        GuardarAsync(null, entrada, cancellationToken);

    public Task<Result<TasaItbisPeriodo>> ActualizarAsync(int numero, TasaItbisEntrada entrada,
        CancellationToken cancellationToken = default) => GuardarAsync(numero, entrada, cancellationToken);

    public static Error? Validar(int? numero, TasaItbisEntrada entrada, IReadOnlyList<TasaItbisPeriodo> existentes)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(existentes);
        if (entrada.Desde.Date > entrada.Hasta.Date) return TasaItbisErrors.RangoInvalido;
        if (entrada.Tasa1 is < 0 or > 100 || entrada.Tasa2 is < 0 or > 100) return TasaItbisErrors.TasaInvalida;
        if (numero is { } propio && existentes.All(item => item.Numero != propio)) return TasaItbisErrors.NoEncontrado(propio);
        var solape = existentes.FirstOrDefault(item => item.Numero != numero &&
            item.Desde.Date <= entrada.Hasta.Date && entrada.Desde.Date <= item.Hasta.Date);
        return solape is null ? null : TasaItbisErrors.Solapado(solape.Numero);
    }

    private Task<Result<TasaItbisPeriodo>> GuardarAsync(int? numero, TasaItbisEntrada entrada,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var limpia = new TasaItbisEntrada(entrada.Desde.Date, entrada.Hasta.Date,
            decimal.Round(entrada.Tasa1, 2, MidpointRounding.AwayFromZero),
            decimal.Round(entrada.Tasa2, 2, MidpointRounding.AwayFromZero));
        var previa = Validar(numero, limpia, []);
        if (previa is not null && previa.Type != ErrorType.NotFound) return Task.FromResult(Result<TasaItbisPeriodo>.Failure(previa));
        return store.GuardarAsync(numero, limpia, existentes => Validar(numero, limpia, existentes), cancellationToken);
    }
}

/// <summary>Componente de un producto (programa 6 invmancomponentes → dbo.invdbfcomponentes).</summary>
public sealed record ComponenteProducto(int Producto, int Componente, string? Descripcion, string? Referencia,
    decimal Cantidad);

public interface IComponenteStore
{
    Task<IReadOnlyList<ComponenteProducto>> ListarAsync(int producto, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpcionReferencia>> BuscarProductosAsync(string? search, CancellationToken cancellationToken = default);

    /// <summary>Crea (crear = true) o actualiza la cantidad; valida productos, duplicados y ciclos bajo bloqueo.</summary>
    Task<Result<ComponenteProducto>> GuardarAsync(int producto, int componente, decimal cantidad, bool crear,
        CancellationToken cancellationToken = default);

    /// <summary>La tabla no tiene columna nulo: quitar un componente elimina la fila (paridad con la estructura legacy).</summary>
    Task<Result> EliminarAsync(int producto, int componente, CancellationToken cancellationToken = default);
}

public static class ComponenteErrors
{
    public static Error CantidadInvalida { get; } =
        Error.Validation("Componente.CantidadInvalida", "La cantidad debe ser mayor que cero y menor que 1,000,000.");
    public static Error MismoProducto { get; } =
        Error.Validation("Componente.MismoProducto", "Un producto no puede ser componente de sí mismo.");
    public static Error ProductoInvalido(int codigo) =>
        Error.Validation("Componente.ProductoInvalido", $"El producto {codigo} no existe o está anulado.");
    public static Error Duplicado { get; } =
        Error.Conflict("Componente.Duplicado", "El componente ya está registrado para este producto.");
    public static Error Ciclo { get; } = Error.Conflict("Componente.Ciclo",
        "El componente ya contiene a este producto; se formaría una composición circular.");
    public static Error NoEncontrado { get; } =
        Error.NotFound("Componente.NoEncontrado", "El componente no está registrado para este producto.");
}

public sealed class ComponenteService(IComponenteStore store)
{
    public Task<IReadOnlyList<ComponenteProducto>> ListarAsync(int producto, CancellationToken cancellationToken = default) =>
        store.ListarAsync(producto, cancellationToken);

    public Task<IReadOnlyList<OpcionReferencia>> BuscarProductosAsync(string? search, CancellationToken cancellationToken = default) =>
        store.BuscarProductosAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), cancellationToken);

    public Task<Result<ComponenteProducto>> GuardarAsync(int producto, int componente, decimal cantidad, bool crear,
        CancellationToken cancellationToken = default)
    {
        if (producto <= 0) return Task.FromResult(Result<ComponenteProducto>.Failure(ComponenteErrors.ProductoInvalido(producto)));
        if (componente <= 0) return Task.FromResult(Result<ComponenteProducto>.Failure(ComponenteErrors.ProductoInvalido(componente)));
        if (producto == componente) return Task.FromResult(Result<ComponenteProducto>.Failure(ComponenteErrors.MismoProducto));
        if (cantidad <= 0 || cantidad >= 1_000_000m)
            return Task.FromResult(Result<ComponenteProducto>.Failure(ComponenteErrors.CantidadInvalida));
        return store.GuardarAsync(producto, componente, decimal.Round(cantidad, 2, MidpointRounding.AwayFromZero), crear,
            cancellationToken);
    }

    public Task<Result> EliminarAsync(int producto, int componente, CancellationToken cancellationToken = default) =>
        store.EliminarAsync(producto, componente, cancellationToken);
}
