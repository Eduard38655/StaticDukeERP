using System.Globalization;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

public sealed record CatalogoItem(int Codigo, string Descripcion, int Nulo, IReadOnlyDictionary<string, object?> Campos);

public sealed record CatalogoFiltro(string? Search, bool IncluirAnulados, int Page, int PageSize);

/// <summary>Valores ya validados y normalizados (decimal, int o string según el tipo del campo).</summary>
public sealed record CatalogoValores(string Descripcion, IReadOnlyDictionary<string, object?> Campos);

/// <summary>Entrada cruda: los números llegan como <see cref="decimal"/> y el texto como <see cref="string"/>.</summary>
public sealed record CatalogoEntrada(string? Descripcion, int? Nulo, IReadOnlyDictionary<string, object?>? Campos);

public sealed record OpcionReferencia(string Valor, string Texto);

public interface ICatalogoStore
{
    Task<PagedResult<CatalogoItem>> ListarAsync(CatalogoDefinicion definicion, CatalogoFiltro filtro,
        CancellationToken cancellationToken = default);

    Task<Result<CatalogoItem>> CrearAsync(CatalogoDefinicion definicion, CatalogoValores valores,
        CancellationToken cancellationToken = default);

    Task<Result<CatalogoItem>> ActualizarAsync(CatalogoDefinicion definicion, int codigo, CatalogoValores valores,
        int nulo, CancellationToken cancellationToken = default);

    Task<Result> AnularAsync(CatalogoDefinicion definicion, int codigo, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OpcionReferencia>> ListarReferenciaAsync(string referencia, string? search,
        CancellationToken cancellationToken = default);
}

public static class CatalogoErrors
{
    public static Error DescripcionRequerida { get; } =
        Error.Validation("Catalogo.DescripcionRequerida", "La descripción es obligatoria.");

    public static Error DescripcionLarga(int longitud) =>
        Error.Validation("Catalogo.DescripcionLarga", $"La descripción no puede exceder {longitud} caracteres.");

    public static Error EstadoInvalido { get; } =
        Error.Validation("Catalogo.EstadoInvalido", "El estado nulo debe ser 0 (activo) o 1 (anulado).");

    public static Error CampoDesconocido(string campo) =>
        Error.Validation("Catalogo.CampoDesconocido", $"El campo '{campo}' no pertenece a este catálogo.");

    public static Error CampoRequerido(string etiqueta) =>
        Error.Validation("Catalogo.CampoRequerido", $"El campo '{etiqueta}' es obligatorio.");

    public static Error CampoInvalido(string etiqueta, string detalle) =>
        Error.Validation("Catalogo.CampoInvalido", $"El campo '{etiqueta}' {detalle}.");

    public static Error Protegido(int codigo) =>
        Error.Conflict("Catalogo.Protegido", $"El registro {codigo} lo usa el sistema y no puede modificarse ni anularse.");

    public static Error DescripcionDuplicada { get; } =
        Error.Conflict("Catalogo.DescripcionDuplicada", "Ya existe un registro con esa descripción.");

    public static Error ReferenciaInexistente(string etiqueta) =>
        Error.Validation("Catalogo.ReferenciaInexistente", $"El valor de '{etiqueta}' no existe o está anulado.");

    public static Error BloqueadoConMovimientos(string etiqueta) =>
        Error.Conflict("Catalogo.BloqueadoConMovimientos",
            $"No se puede cambiar '{etiqueta}' porque el registro ya tiene movimientos.");

    public static Error NoEncontrado(int codigo) =>
        Error.NotFound("Catalogo.NoEncontrado", $"No existe el registro con código {codigo}.");

    public static Error YaAnulado(int codigo) =>
        Error.Conflict("Catalogo.YaAnulado", $"El registro {codigo} ya está anulado.");
}

public sealed class CatalogoService(ICatalogoStore store)
{
    public Task<PagedResult<CatalogoItem>> ListarAsync(CatalogoDefinicion definicion, string? search,
        bool incluirAnulados, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definicion);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        return store.ListarAsync(definicion,
            new(normalizedSearch, incluirAnulados, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100)), cancellationToken);
    }

    public async Task<Result<CatalogoItem>> CrearAsync(CatalogoDefinicion definicion, CatalogoEntrada entrada,
        CancellationToken cancellationToken = default)
    {
        var valores = Validar(definicion, entrada);
        return valores.IsFailure
            ? Result<CatalogoItem>.Failure(valores.Error)
            : await store.CrearAsync(definicion, valores.Value!, cancellationToken);
    }

    public async Task<Result<CatalogoItem>> ActualizarAsync(CatalogoDefinicion definicion, int codigo,
        CatalogoEntrada entrada, CancellationToken cancellationToken = default)
    {
        if (definicion.CodigosProtegidos.Contains(codigo)) return Result<CatalogoItem>.Failure(CatalogoErrors.Protegido(codigo));
        var nulo = entrada.Nulo ?? 0;
        if (nulo is not 0 and not 1) return Result<CatalogoItem>.Failure(CatalogoErrors.EstadoInvalido);
        var valores = Validar(definicion, entrada);
        return valores.IsFailure
            ? Result<CatalogoItem>.Failure(valores.Error)
            : await store.ActualizarAsync(definicion, codigo, valores.Value!, nulo, cancellationToken);
    }

    public async Task<Result> AnularAsync(CatalogoDefinicion definicion, int codigo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definicion);
        return definicion.CodigosProtegidos.Contains(codigo)
            ? Result.Failure(CatalogoErrors.Protegido(codigo))
            : await store.AnularAsync(definicion, codigo, cancellationToken);
    }

    public Task<IReadOnlyList<OpcionReferencia>> ListarReferenciaAsync(string referencia, string? search,
        CancellationToken cancellationToken = default) =>
        store.ListarReferenciaAsync(referencia, string.IsNullOrWhiteSpace(search) ? null : search.Trim(), cancellationToken);

    public static Result<CatalogoValores> Validar(CatalogoDefinicion definicion, CatalogoEntrada entrada)
    {
        ArgumentNullException.ThrowIfNull(definicion);
        ArgumentNullException.ThrowIfNull(entrada);
        var descripcion = entrada.Descripcion?.Trim() ?? string.Empty;
        if (descripcion.Length == 0) return Result<CatalogoValores>.Failure(CatalogoErrors.DescripcionRequerida);
        if (descripcion.Length > definicion.LongitudDescripcion)
            return Result<CatalogoValores>.Failure(CatalogoErrors.DescripcionLarga(definicion.LongitudDescripcion));

        var crudos = entrada.Campos ?? new Dictionary<string, object?>();
        var desconocido = crudos.Keys.FirstOrDefault(key =>
            definicion.Campos.All(campo => !string.Equals(campo.Nombre, key, StringComparison.OrdinalIgnoreCase)));
        if (desconocido is not null) return Result<CatalogoValores>.Failure(CatalogoErrors.CampoDesconocido(desconocido));

        var campos = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var campo in definicion.Campos)
        {
            var crudo = crudos.FirstOrDefault(pair => string.Equals(pair.Key, campo.Nombre, StringComparison.OrdinalIgnoreCase)).Value;
            var valor = Normalizar(campo, crudo);
            if (valor.IsFailure) return Result<CatalogoValores>.Failure(valor.Error);
            campos[campo.Nombre] = valor.Value;
        }
        return Result<CatalogoValores>.Success(new(descripcion, campos));
    }

    private static Result<object?> Normalizar(CampoCatalogo campo, object? crudo)
    {
        if (campo.Tipo == TipoCampoCatalogo.Texto)
        {
            if (crudo is not null and not string)
                return Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta, "debe ser texto"));
            var texto = ((string?)crudo)?.Trim() ?? string.Empty;
            if (texto.Length == 0)
            {
                return campo.Requerido
                    ? Result<object?>.Failure(CatalogoErrors.CampoRequerido(campo.Etiqueta))
                    : Result<object?>.Success(campo.AdmiteNulo ? null : string.Empty);
            }
            return campo.Longitud is { } longitud && texto.Length > longitud
                ? Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta, $"no puede exceder {longitud} caracteres"))
                : Result<object?>.Success(texto);
        }

        if (crudo is null || crudo is string { Length: 0 })
        {
            if (campo.Requerido) return Result<object?>.Failure(CatalogoErrors.CampoRequerido(campo.Etiqueta));
            return Result<object?>.Success(campo.AdmiteNulo ? null : 0m);
        }
        decimal numero;
        switch (crudo)
        {
            case decimal value: numero = value; break;
            case int value: numero = value; break;
            case long value: numero = value; break;
            case string value when decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed):
                numero = parsed; break;
            default:
                return Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta, "debe ser numérico"));
        }
        if (campo.Minimo is { } minimo && numero < minimo)
            return Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta,
                $"debe ser mayor o igual a {minimo.ToString(CultureInfo.InvariantCulture)}"));
        if (campo.Maximo is { } maximo && numero > maximo)
            return Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta,
                $"debe ser menor o igual a {maximo.ToString(CultureInfo.InvariantCulture)}"));
        if (campo.Tipo == TipoCampoCatalogo.Entero)
        {
            return decimal.Truncate(numero) != numero || numero > int.MaxValue || numero < int.MinValue
                ? Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta, "debe ser un número entero"))
                : Result<object?>.Success((int)numero);
        }
        return Math.Abs(numero) >= 10_000_000_000_000_000m
            ? Result<object?>.Failure(CatalogoErrors.CampoInvalido(campo.Etiqueta, "excede el máximo permitido"))
            : Result<object?>.Success(decimal.Round(numero, 2, MidpointRounding.AwayFromZero));
    }
}
