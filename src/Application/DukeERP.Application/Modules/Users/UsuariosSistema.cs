using System.Text.RegularExpressions;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Users;

/// <summary>
/// Empleado de dbo.nomdbfempleados con su cuenta web opcional de dbo.nomdbfautenticacion.
/// Nunca expone password_hash, version_seguridad ni la clave heredada claemp.
/// </summary>
public sealed record UsuarioSistema(
    int Codigo,
    string Nombre,
    string? UsuarioLegacy,
    bool EmpleadoActivo,
    bool TieneCuenta,
    string? Usuario,
    bool Bloqueado,
    bool DebeCambiarClave,
    int IntentosFallidos,
    DateTime? ClaveCambiadaUtc,
    DateTime? BloqueadoUtc,
    DateTime? ActualizadoUtc,
    int? ActualizadoPor,
    DateTime? UltimoAccesoUtc,
    bool EsAdministrador);

/// <summary>Fila de dbo.nomdbfautenticacion_auditoria con los nombres del empleado afectado y del actor.</summary>
public sealed record EventoAutenticacion(
    long Id,
    int? Codigo,
    string? Nombre,
    int? Actor,
    string? ActorNombre,
    string Evento,
    string? DireccionIp,
    DateTime FechaUtc);

public enum EstadoUsuarioFiltro
{
    Todos,
    ConCuenta,
    SinCuenta,
    Bloqueados,
    CambioPendiente
}

public sealed record FiltroUsuariosSistema(string? Search, EstadoUsuarioFiltro Estado);

public sealed record FiltroAuditoriaAutenticacion(int? Codigo, string? Evento, DateTime? DesdeUtc, DateTime? HastaUtc,
    int Page, int PageSize);

/// <summary>Resultado de una escritura sobre la cuenta, decidido dentro de la transacción del store.</summary>
public enum ResultadoCuenta
{
    Correcto,
    NoExiste,
    YaExiste,
    UsuarioDuplicado
}

public static class EventosAutenticacion
{
    public const string CuentaCreada = "AccountCreatedByAdmin";
    public const string ClaveRestablecida = "PasswordResetByAdmin";
    public const string CuentaBloqueada = "AccountLockedByAdmin";
    public const string CuentaDesbloqueada = "AccountUnlockedByAdmin";
    public const string SesionesRevocadas = "SessionsRevokedByAdmin";
}

public interface IUsuariosSistemaStore
{
    Task<IReadOnlyList<UsuarioSistema>> ListarAsync(FiltroUsuariosSistema filtro, CancellationToken cancellationToken = default);
    Task<UsuarioSistema?> ObtenerAsync(int codigo, CancellationToken cancellationToken = default);

    /// <summary>True si el nombre (sin distinguir mayúsculas) ya es una cuenta o el nomusu legacy de otro empleado.</summary>
    Task<bool> NombreEnUsoAsync(string usuario, int codigoExcluido, CancellationToken cancellationToken = default);

    /// <summary>Inserta la cuenta con debe_cambiar_clave = 1 y audita en la misma transacción.</summary>
    Task<ResultadoCuenta> CrearAsync(int codigo, string usuario, string hash, int actor, string? direccion,
        CancellationToken cancellationToken = default);

    /// <summary>Nuevo hash, debe_cambiar_clave = 1, intentos = 0 y nueva version_seguridad (revoca sesiones).</summary>
    Task<ResultadoCuenta> RestablecerClaveAsync(int codigo, string hash, int actor, string? direccion,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Bloquea (nueva version_seguridad: invalida las sesiones abiertas) o desbloquea (intentos = 0).
    /// Como el actor no puede bloquearse y necesita el programa 16 con modificar, siempre queda al menos
    /// un administrador activo: el propio actor.
    /// </summary>
    Task<ResultadoCuenta> CambiarBloqueoAsync(int codigo, bool bloquear, int actor, string? direccion,
        CancellationToken cancellationToken = default);

    Task<ResultadoCuenta> RevocarSesionesAsync(int codigo, int actor, string? direccion,
        CancellationToken cancellationToken = default);

    Task<PagedResult<EventoAutenticacion>> ListarAuditoriaAsync(FiltroAuditoriaAutenticacion filtro,
        CancellationToken cancellationToken = default);
}

public static class UsuariosSistemaErrors
{
    public static Error NoEncontrado(int codigo) =>
        Error.NotFound("Usuarios.NoEncontrado", $"No existe el empleado {codigo}.");
    public static Error SinCuenta(int codigo) =>
        Error.NotFound("Usuarios.SinCuenta", $"El empleado {codigo} no tiene usuario del sistema.");
    public static Error EmpleadoInactivo { get; } =
        Error.Conflict("Usuarios.EmpleadoInactivo", "El empleado está inactivo; actívalo antes de crearle un usuario.");
    public static Error YaTieneCuenta { get; } =
        Error.Conflict("Usuarios.YaTieneCuenta", "El empleado ya tiene usuario del sistema.");
    public static Error UsuarioInvalido { get; } = Error.Validation("Usuarios.UsuarioInvalido",
        "El usuario debe tener de 2 a 15 caracteres: letras sin acento, números, punto, guion o guion bajo.");
    public static Error UsuarioLegacyDistinto(string legacy) => Error.Validation("Usuarios.UsuarioLegacyDistinto",
        $"El empleado tiene el usuario heredado {legacy}; la cuenta debe usar ese mismo nombre.");
    public static Error UsuarioDuplicado { get; } =
        Error.Conflict("Usuarios.UsuarioDuplicado", "Ese nombre de usuario ya pertenece a otro empleado.");
    public static Error ClaveInvalida { get; } = Error.Validation("Usuarios.ClaveInvalida",
        "La clave temporal debe tener entre 4 y 128 caracteres y coincidir con la confirmación.");
    public static Error AccionSobreSiMismo { get; } = Error.Conflict("Usuarios.AccionSobreSiMismo",
        "No puedes bloquear ni restablecer tu propia cuenta desde la administración; usa Cambiar clave.");
    public static Error EstadoCambio { get; } =
        Error.Conflict("Usuarios.EstadoCambio", "La cuenta cambió durante la solicitud. Actualiza e intenta de nuevo.");
    public static Error FiltroInvalido { get; } =
        Error.Validation("Usuarios.FiltroInvalido", "El rango de fechas de la auditoría no es válido.");
}

/// <summary>
/// Administración de usuarios del sistema (programa 16 PERMISOS A USUARIOS). Solo la API crea cuentas y
/// restablece claves: el hash usa el mismo <see cref="ICredentialHasher"/> del inicio de sesión y toda
/// clave asignada por un administrador obliga a cambiarla en el siguiente inicio.
/// </summary>
public sealed partial class UsuariosSistemaService(IUsuariosSistemaStore store, ICredentialHasher hasher)
{
    public const int CodigoPrograma = 16;
    public const int LongitudUsuario = 15;

    public Task<IReadOnlyList<UsuarioSistema>> ListarAsync(string? search, EstadoUsuarioFiltro estado,
        CancellationToken cancellationToken = default) =>
        store.ListarAsync(new(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), estado), cancellationToken);

    public async Task<Result<UsuarioSistema>> ObtenerAsync(int codigo, CancellationToken cancellationToken = default)
    {
        var usuario = await store.ObtenerAsync(codigo, cancellationToken);
        return usuario is null
            ? Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.NoEncontrado(codigo))
            : Result<UsuarioSistema>.Success(usuario);
    }

    /// <summary>
    /// Nombre de cuenta: el nomusu heredado cuando existe (obligatorio, para que coincida con lo que ve el
    /// legacy); si no, el indicado o CW + código (misma convención que sql/usuarios/reset-claves.ps1).
    /// Se guarda en mayúsculas como las cuentas existentes; la comparación de inicio de sesión no distingue.
    /// </summary>
    public static Result<string> NormalizarUsuario(int codigo, string? solicitado, string? legacy)
    {
        var heredado = string.IsNullOrWhiteSpace(legacy) ? null : legacy.Trim().ToUpperInvariant();
        var pedido = string.IsNullOrWhiteSpace(solicitado) ? null : solicitado.Trim().ToUpperInvariant();
        if (heredado is not null && pedido is not null && pedido != heredado)
            return Result<string>.Failure(UsuariosSistemaErrors.UsuarioLegacyDistinto(heredado));
        var usuario = heredado ?? pedido ?? $"CW{codigo}";
        return PatronUsuario().IsMatch(usuario)
            ? Result<string>.Success(usuario)
            : Result<string>.Failure(UsuariosSistemaErrors.UsuarioInvalido);
    }

    /// <summary>Misma política que el cambio de clave: 4 a 128 caracteres, no solo espacios, igual a la confirmación.</summary>
    public static bool ClaveValida(string? clave, string? confirmacion) =>
        clave is { Length: >= 4 and <= 128 } && !string.IsNullOrWhiteSpace(clave) && clave == confirmacion;

    public async Task<Result<UsuarioSistema>> CrearAsync(int codigo, string? usuario, string? clave, string? confirmacion,
        int actor, string? direccion, CancellationToken cancellationToken = default)
    {
        if (!ClaveValida(clave, confirmacion)) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.ClaveInvalida);
        var empleado = await store.ObtenerAsync(codigo, cancellationToken);
        if (empleado is null) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.NoEncontrado(codigo));
        if (empleado.TieneCuenta) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.YaTieneCuenta);
        if (!empleado.EmpleadoActivo) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.EmpleadoInactivo);
        var nombre = NormalizarUsuario(codigo, usuario, empleado.UsuarioLegacy);
        if (nombre.IsFailure) return Result<UsuarioSistema>.Failure(nombre.Error);
        if (await store.NombreEnUsoAsync(nombre.Value!, codigo, cancellationToken))
            return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.UsuarioDuplicado);

        var resultado = await store.CrearAsync(codigo, nombre.Value!, hasher.Hash(clave!), actor, direccion, cancellationToken);
        return await TrasEscrituraAsync(codigo, resultado, cancellationToken);
    }

    public async Task<Result<UsuarioSistema>> RestablecerClaveAsync(int codigo, string? clave, string? confirmacion,
        int actor, string? direccion, CancellationToken cancellationToken = default)
    {
        if (codigo == actor) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.AccionSobreSiMismo);
        if (!ClaveValida(clave, confirmacion)) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.ClaveInvalida);
        var resultado = await store.RestablecerClaveAsync(codigo, hasher.Hash(clave!), actor, direccion, cancellationToken);
        return await TrasEscrituraAsync(codigo, resultado, cancellationToken);
    }

    public async Task<Result<UsuarioSistema>> CambiarBloqueoAsync(int codigo, bool bloquear, int actor, string? direccion,
        CancellationToken cancellationToken = default)
    {
        if (bloquear && codigo == actor) return Result<UsuarioSistema>.Failure(UsuariosSistemaErrors.AccionSobreSiMismo);
        var resultado = await store.CambiarBloqueoAsync(codigo, bloquear, actor, direccion, cancellationToken);
        return await TrasEscrituraAsync(codigo, resultado, cancellationToken);
    }

    /// <summary>Revocar las propias sesiones está permitido: equivale a cerrar sesión en todos los equipos.</summary>
    public async Task<Result<UsuarioSistema>> RevocarSesionesAsync(int codigo, int actor, string? direccion,
        CancellationToken cancellationToken = default)
    {
        var resultado = await store.RevocarSesionesAsync(codigo, actor, direccion, cancellationToken);
        return await TrasEscrituraAsync(codigo, resultado, cancellationToken);
    }

    public async Task<Result<PagedResult<EventoAutenticacion>>> ListarAuditoriaAsync(int? codigo, string? evento,
        DateTime? desdeUtc, DateTime? hastaUtc, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (desdeUtc is not null && hastaUtc is not null && desdeUtc > hastaUtc)
            return Result<PagedResult<EventoAutenticacion>>.Failure(UsuariosSistemaErrors.FiltroInvalido);
        var filtro = new FiltroAuditoriaAutenticacion(codigo, string.IsNullOrWhiteSpace(evento) ? null : evento.Trim(),
            desdeUtc, hastaUtc, Math.Max(page, 1), Math.Clamp(pageSize, 1, 200));
        return Result<PagedResult<EventoAutenticacion>>.Success(await store.ListarAuditoriaAsync(filtro, cancellationToken));
    }

    private async Task<Result<UsuarioSistema>> TrasEscrituraAsync(int codigo, ResultadoCuenta resultado,
        CancellationToken cancellationToken)
    {
        var error = resultado switch
        {
            ResultadoCuenta.Correcto => null,
            ResultadoCuenta.NoExiste => UsuariosSistemaErrors.SinCuenta(codigo),
            ResultadoCuenta.YaExiste => UsuariosSistemaErrors.YaTieneCuenta,
            ResultadoCuenta.UsuarioDuplicado => UsuariosSistemaErrors.UsuarioDuplicado,
            _ => UsuariosSistemaErrors.EstadoCambio
        };
        if (error is not null) return Result<UsuarioSistema>.Failure(error);
        return await ObtenerAsync(codigo, cancellationToken);
    }

    [GeneratedRegex("^[A-Z0-9._-]{2,15}$", RegexOptions.CultureInvariant)]
    private static partial Regex PatronUsuario();
}
