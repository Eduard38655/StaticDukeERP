using System.Globalization;
using System.Xml.Linq;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

/// <summary>Fila cruda de dbo.invdbfconfiguracion.</summary>
public sealed record ConfiguracionRegistro(int Numero, string Descripcion, string? TipoDato, int? Modulo, int? Ver,
    decimal Valor1, string Valor2, DateTime Valor3, string? TextoCombo);

public sealed record ConfiguracionItem(int Numero, string Descripcion, string Tipo, int Modulo, decimal Valor1,
    string? Valor2, DateTime? Valor3, IReadOnlyList<string> Opciones, bool Secreto, bool Editable);

public sealed record CambioConfiguracion(int Numero, decimal? Valor1, string? Valor2, DateTime? Valor3);

public sealed record TasaDolarHistorial(int Id, DateTime Fecha, string Hora, decimal Tasa, string Fuente);

public sealed record FechaTasa(DateTime? FechaProcesos, decimal TasaDolar, IReadOnlyList<TasaDolarHistorial> Historial);

public interface IConfiguracionStore
{
    Task<IReadOnlyList<ConfiguracionRegistro>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Ejecuta dbo.pa_gen_configuracion con el XML indicado (el procedimiento maneja su transacción).</summary>
    Task<Result> GuardarAsync(XElement detalle, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TasaDolarHistorial>> ListarTasasDolarAsync(int maximo, CancellationToken cancellationToken = default);
}

public static class ConfiguracionErrors
{
    public static Error SinCambios { get; } = Error.Validation("Configuracion.SinCambios", "No se indicó ningún cambio.");
    public static Error DemasiadosCambios { get; } =
        Error.Validation("Configuracion.DemasiadosCambios", "Se permiten hasta 300 cambios por solicitud.");
    public static Error Duplicado(int numero) =>
        Error.Validation("Configuracion.Duplicado", $"La opción {numero} aparece más de una vez.");
    public static Error NoEncontrada(int numero) =>
        Error.NotFound("Configuracion.NoEncontrada", $"No existe la opción de configuración {numero}.");
    public static Error NoEditable(int numero) =>
        Error.Validation("Configuracion.NoEditable", $"La opción {numero} no es editable desde la web.");
    public static Error ValorInvalido(int numero, string detalle) =>
        Error.Validation("Configuracion.ValorInvalido", $"Opción {numero}: {detalle}.");
    public static Error ProcedimientoFallo(string detalle) =>
        Error.Failure("Configuracion.ProcedimientoFallo", detalle);
}

public sealed class ConfiguracionService(IConfiguracionStore store)
{
    public const int NumeroFechaProcesos = 9;
    public const int NumeroTasaDolar = 10;

    private static readonly string[] PalabrasSecretas = ["CLAVE", "CONTRASE", "PASSWORD", "TOKEN"];

    public async Task<IReadOnlyList<ConfiguracionItem>> ListarAsync(int? modulo, string? search,
        CancellationToken cancellationToken = default)
    {
        var filtro = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var registros = await store.ListarAsync(cancellationToken);
        return registros.Where(Visible)
            .Where(item => modulo is null || (item.Modulo ?? 0) == modulo)
            .Where(item => filtro is null || item.Descripcion.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
                item.Numero.ToString(CultureInfo.InvariantCulture) == filtro)
            .OrderBy(item => item.Modulo ?? 0).ThenBy(item => item.Numero)
            .Select(ToItem).ToArray();
    }

    public async Task<Result> GuardarAsync(IReadOnlyList<CambioConfiguracion> cambios,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cambios);
        if (cambios.Count == 0) return Result.Failure(ConfiguracionErrors.SinCambios);
        if (cambios.Count > 300) return Result.Failure(ConfiguracionErrors.DemasiadosCambios);
        var duplicado = cambios.GroupBy(item => item.Numero).FirstOrDefault(group => group.Count() > 1);
        if (duplicado is not null) return Result.Failure(ConfiguracionErrors.Duplicado(duplicado.Key));

        var registros = (await store.ListarAsync(cancellationToken)).GroupBy(item => item.Numero)
            .ToDictionary(group => group.Key, group => group.First());
        var detalles = new List<ConfiguracionRegistro>();
        foreach (var cambio in cambios)
        {
            if (!registros.TryGetValue(cambio.Numero, out var actual)) return Result.Failure(ConfiguracionErrors.NoEncontrada(cambio.Numero));
            var nuevo = Aplicar(actual, cambio);
            if (nuevo.IsFailure) return Result.Failure(nuevo.Error);
            detalles.Add(nuevo.Value!);
        }
        return await store.GuardarAsync(ConstruirXml(detalles), cancellationToken);
    }

    public async Task<FechaTasa> ObtenerFechaTasaAsync(CancellationToken cancellationToken = default)
    {
        var registros = await store.ListarAsync(cancellationToken);
        var fecha = registros.FirstOrDefault(item => item.Numero == NumeroFechaProcesos);
        var tasa = registros.FirstOrDefault(item => item.Numero == NumeroTasaDolar);
        var historial = await store.ListarTasasDolarAsync(30, cancellationToken);
        return new(fecha is null || fecha.Valor3.Year <= 1900 ? null : fecha.Valor3.Date, tasa?.Valor1 ?? 0m, historial);
    }

    public async Task<Result> GuardarFechaTasaAsync(DateTime fechaProcesos, decimal tasaDolar,
        CancellationToken cancellationToken = default)
    {
        if (tasaDolar <= 0 || tasaDolar >= 10_000)
            return Result.Failure(ConfiguracionErrors.ValorInvalido(NumeroTasaDolar, "la tasa debe ser mayor que cero y menor que 10,000"));
        var registros = (await store.ListarAsync(cancellationToken)).GroupBy(item => item.Numero)
            .ToDictionary(group => group.Key, group => group.First());
        if (!registros.TryGetValue(NumeroFechaProcesos, out var fecha))
            return Result.Failure(ConfiguracionErrors.NoEncontrada(NumeroFechaProcesos));
        if (!registros.TryGetValue(NumeroTasaDolar, out var tasa))
            return Result.Failure(ConfiguracionErrors.NoEncontrada(NumeroTasaDolar));
        var nuevaFecha = Aplicar(fecha, new(NumeroFechaProcesos, null, null, fechaProcesos));
        if (nuevaFecha.IsFailure) return Result.Failure(nuevaFecha.Error);
        var nuevaTasa = Aplicar(tasa, new(NumeroTasaDolar, tasaDolar, null, null));
        if (nuevaTasa.IsFailure) return Result.Failure(nuevaTasa.Error);
        return await store.GuardarAsync(ConstruirXml([nuevaFecha.Value!, nuevaTasa.Value!]), cancellationToken);
    }

    /// <summary>
    /// XML de dbo.pa_gen_configuracion: Encabezado/Detallelist/Detalle con Numero, Valor1, Valor2 y Valor3.
    /// El procedimiento sobrescribe las tres columnas, por eso siempre se envían los tres valores.
    /// </summary>
    public static XElement ConstruirXml(IEnumerable<ConfiguracionRegistro> registros)
    {
        ArgumentNullException.ThrowIfNull(registros);
        return new XElement("Encabezado", new XElement("Detallelist", registros.Select(item => new XElement("Detalle",
            new XElement("Numero", item.Numero.ToString(CultureInfo.InvariantCulture)),
            new XElement("Valor1", item.Valor1.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Valor2", item.Valor2),
            new XElement("Valor3", item.Valor3.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture))))));
    }

    public static bool EsSecreto(ConfiguracionRegistro registro)
    {
        ArgumentNullException.ThrowIfNull(registro);
        var tipo = Tipo(registro);
        return tipo is "CHARACTER" or "TEXTO" &&
            PalabrasSecretas.Any(word => registro.Descripcion.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<string> Opciones(ConfiguracionRegistro registro)
    {
        ArgumentNullException.ThrowIfNull(registro);
        return string.IsNullOrWhiteSpace(registro.TextoCombo)
            ? []
            : registro.TextoCombo.Split(',').Select(item => item.Trim()).ToArray();
    }

    public static Result<ConfiguracionRegistro> Aplicar(ConfiguracionRegistro actual, CambioConfiguracion cambio)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(cambio);
        var numero = actual.Numero;
        if (!Visible(actual) || !Editable(actual)) return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.NoEditable(numero));
        switch (Tipo(actual))
        {
            case "BOLEAN":
                if (cambio.Valor1 is not (0m or 1m))
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "el valor debe ser 0 o 1"));
                return Result<ConfiguracionRegistro>.Success(actual with { Valor1 = cambio.Valor1.Value });
            case "INTEGER" or "INT":
                if (cambio.Valor1 is not { } entero || decimal.Truncate(entero) != entero || Math.Abs(entero) > 999_999_999m)
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "el valor debe ser un número entero"));
                var opciones = Opciones(actual);
                // Las listas FoxPro guardan la posición elegida (1..n); 0 conserva "sin selección" (inferido de los datos).
                if (opciones.Count > 0 && (entero < 0 || entero > opciones.Count))
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, $"elige una opción entre 1 y {opciones.Count}"));
                return Result<ConfiguracionRegistro>.Success(actual with { Valor1 = entero });
            case "NUMERIC":
                if (cambio.Valor1 is not { } valor || Math.Abs(valor) >= 10_000_000_000_000_000m)
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "el valor numérico no es válido"));
                return Result<ConfiguracionRegistro>.Success(actual with { Valor1 = decimal.Round(valor, 2, MidpointRounding.AwayFromZero) });
            case "CHARACTER" or "TEXTO":
                if (cambio.Valor2 is null)
                {
                    return EsSecreto(actual)
                        ? Result<ConfiguracionRegistro>.Success(actual)
                        : Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "indica el texto"));
                }
                if (cambio.Valor2.Length > 200)
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "el texto no puede exceder 200 caracteres"));
                return Result<ConfiguracionRegistro>.Success(actual with { Valor2 = cambio.Valor2 });
            case "DATE":
                if (cambio.Valor3 is not { } fecha || fecha.Year < 1901 || fecha.Year > 2999)
                    return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.ValorInvalido(numero, "la fecha no es válida"));
                return Result<ConfiguracionRegistro>.Success(actual with { Valor3 = fecha.Date });
            default:
                return Result<ConfiguracionRegistro>.Failure(ConfiguracionErrors.NoEditable(numero));
        }
    }

    // ver = 0 identifica opciones ocultas en el legacy (inferido: 7 de 669 filas).
    private static bool Visible(ConfiguracionRegistro registro) => registro.Ver is null || registro.Ver != 0;

    private static bool Editable(ConfiguracionRegistro registro) =>
        Tipo(registro) is "BOLEAN" or "INTEGER" or "INT" or "NUMERIC" or "CHARACTER" or "TEXTO" or "DATE";

    private static string Tipo(ConfiguracionRegistro registro) => (registro.TipoDato ?? string.Empty).Trim().ToUpperInvariant();

    private static ConfiguracionItem ToItem(ConfiguracionRegistro registro)
    {
        var secreto = EsSecreto(registro);
        var tipo = Tipo(registro);
        return new(registro.Numero, registro.Descripcion.Trim(), tipo.Length == 0 ? "SIN TIPO" : tipo, registro.Modulo ?? 0,
            registro.Valor1, secreto ? null : registro.Valor2.TrimEnd(),
            registro.Valor3.Year <= 1900 ? null : registro.Valor3, Opciones(registro), secreto, Editable(registro));
    }
}
