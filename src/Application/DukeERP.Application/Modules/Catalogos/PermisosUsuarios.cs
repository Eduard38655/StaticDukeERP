using System.Globalization;
using System.Xml.Linq;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

public sealed record UsuarioPermisos(int Codigo, string Nombre, string? Usuario, bool Activo);

/// <summary>Programa legacy de dbo.invdbfprogramas.</summary>
public sealed record ProgramaLegacy(int Codigo, string Descripcion, string Menu, int Tipo, int Modulo, int Orden);

/// <summary>Fila cruda de dbo.nomdbfpermisos (puede haber duplicados por código).</summary>
public sealed record PermisoRegistro(int Codigo, string Descripcion, bool Consultar, bool Crear, bool Modificar, bool Cancelar,
    bool Imprimir, int Percod);

/// <summary>Fila de dbo.nomdbfpermisos2 ("otros permisos"; valor 0/1).</summary>
public sealed record OtroPermisoRegistro(int Numero, string Descripcion, int Valor);

public sealed record PermisoPrograma(int Codigo, string Descripcion, string Menu, int Tipo, int Modulo, int Orden,
    bool Consultar, bool Crear, bool Modificar, bool Cancelar, bool Imprimir, bool Asignado);

public sealed record PermisosDeUsuario(UsuarioPermisos Usuario, IReadOnlyList<PermisoPrograma> Programas,
    IReadOnlyList<OtroPermisoRegistro> Otros);

public sealed record CambioPermiso(int Codigo, bool Consultar, bool Crear, bool Modificar, bool Cancelar, bool Imprimir);

public sealed record CambioOtroPermiso(int Numero, bool Valor);

public interface IPermisosUsuarioStore
{
    Task<IReadOnlyList<UsuarioPermisos>> ListarUsuariosAsync(string? search, CancellationToken cancellationToken = default);
    Task<UsuarioPermisos?> ObtenerUsuarioAsync(int codigo, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProgramaLegacy>> ListarProgramasAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermisoRegistro>> ListarPermisosAsync(int usuario, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OtroPermisoRegistro>> ListarOtrosPermisosAsync(int usuario, CancellationToken cancellationToken = default);

    /// <summary>Catálogo de "otros permisos": números y descripciones distintos de dbo.nomdbfpermisos2.</summary>
    Task<IReadOnlyList<OtroPermisoRegistro>> ListarCatalogoOtrosPermisosAsync(CancellationToken cancellationToken = default);

    /// <summary>Ejecuta dbo.pa_gen_permisos_usuarios (reemplaza todos los permisos del usuario).</summary>
    Task<Result> GuardarAsync(int usuario, XElement detalle, CancellationToken cancellationToken = default);
}

public static class PermisosErrors
{
    public static Error UsuarioNoEncontrado(int codigo) =>
        Error.NotFound("Permisos.UsuarioNoEncontrado", $"No existe el usuario {codigo}.");
    public static Error ProgramaInexistente(int codigo) =>
        Error.Validation("Permisos.ProgramaInexistente", $"El programa {codigo} no existe en invdbfprogramas.");
    public static Error OtroPermisoInexistente(int numero) =>
        Error.Validation("Permisos.OtroPermisoInexistente", $"El permiso adicional {numero} no existe.");
    public static Error Duplicado { get; } =
        Error.Validation("Permisos.Duplicado", "Un programa o permiso aparece más de una vez.");
    public static Error SinOtrosPermisos { get; } = Error.Conflict("Permisos.SinOtrosPermisos",
        "pa_gen_permisos_usuarios exige al menos un permiso adicional (nomdbfpermisos2) y no hay catálogo disponible.");
    public static Error AutoBloqueo { get; } = Error.Conflict("Permisos.AutoBloqueo",
        "No puedes quitarte a ti mismo el permiso para consultar y modificar permisos de usuarios (16).");
    public static Error ProcedimientoFallo(string detalle) => Error.Failure("Permisos.ProcedimientoFallo", detalle);
}

public sealed class PermisosUsuarioService(IPermisosUsuarioStore store)
{
    public const int CodigoPermisos = 16;

    public Task<IReadOnlyList<UsuarioPermisos>> ListarUsuariosAsync(string? search, CancellationToken cancellationToken = default) =>
        store.ListarUsuariosAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), cancellationToken);

    public async Task<Result<PermisosDeUsuario>> ObtenerAsync(int usuario, CancellationToken cancellationToken = default)
    {
        var cuenta = await store.ObtenerUsuarioAsync(usuario, cancellationToken);
        if (cuenta is null) return Result<PermisosDeUsuario>.Failure(PermisosErrors.UsuarioNoEncontrado(usuario));
        var programas = await store.ListarProgramasAsync(cancellationToken);
        var permisos = Consolidar(await store.ListarPermisosAsync(usuario, cancellationToken));
        var otros = CombinarOtros(await store.ListarCatalogoOtrosPermisosAsync(cancellationToken),
            await store.ListarOtrosPermisosAsync(usuario, cancellationToken));
        return Result<PermisosDeUsuario>.Success(new(cuenta, Combinar(programas, permisos), otros));
    }

    public async Task<Result> GuardarAsync(int usuario, int actor, IReadOnlyList<CambioPermiso> cambios,
        IReadOnlyList<CambioOtroPermiso> otrosCambios, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cambios);
        ArgumentNullException.ThrowIfNull(otrosCambios);
        if (cambios.GroupBy(item => item.Codigo).Any(group => group.Count() > 1) ||
            otrosCambios.GroupBy(item => item.Numero).Any(group => group.Count() > 1))
            return Result.Failure(PermisosErrors.Duplicado);
        var cuenta = await store.ObtenerUsuarioAsync(usuario, cancellationToken);
        if (cuenta is null) return Result.Failure(PermisosErrors.UsuarioNoEncontrado(usuario));

        var programas = await store.ListarProgramasAsync(cancellationToken);
        var codigos = programas.Select(item => item.Codigo).ToHashSet();
        var inexistente = cambios.FirstOrDefault(item => !codigos.Contains(item.Codigo));
        if (inexistente is not null) return Result.Failure(PermisosErrors.ProgramaInexistente(inexistente.Codigo));

        // Se conservan las filas actuales tal cual (descripción, Percod y duplicados legacy): solo cambian
        // las banderas de los programas pedidos y se agregan filas para programas que no tenían permiso.
        var filas = await store.ListarPermisosAsync(usuario, cancellationToken);
        var otrosUsuario = await store.ListarOtrosPermisosAsync(usuario, cancellationToken);
        var catalogoOtros = await store.ListarCatalogoOtrosPermisosAsync(cancellationToken);
        var otroInexistente = otrosCambios.FirstOrDefault(item =>
            catalogoOtros.All(otro => otro.Numero != item.Numero) && otrosUsuario.All(otro => otro.Numero != item.Numero));
        if (otroInexistente is not null) return Result.Failure(PermisosErrors.OtroPermisoInexistente(otroInexistente.Numero));

        var porCodigo = cambios.ToDictionary(item => item.Codigo);
        var descripciones = programas.ToDictionary(item => item.Codigo, item => item.Descripcion);
        var matriz = filas.Select(fila => porCodigo.TryGetValue(fila.Codigo, out var cambio)
                ? fila with
                {
                    Consultar = cambio.Consultar, Crear = cambio.Crear, Modificar = cambio.Modificar,
                    Cancelar = cambio.Cancelar, Imprimir = cambio.Imprimir
                }
                : fila)
            .Concat(cambios.Where(cambio => filas.All(fila => fila.Codigo != cambio.Codigo))
                .Select(cambio => new PermisoRegistro(cambio.Codigo, descripciones[cambio.Codigo], cambio.Consultar,
                    cambio.Crear, cambio.Modificar, cambio.Cancelar, cambio.Imprimir, 0)))
            .ToArray();

        var propio = Consolidar(matriz).GetValueOrDefault(CodigoPermisos);
        if (usuario == actor && (propio is null || !propio.Consultar || !propio.Modificar))
            return Result.Failure(PermisosErrors.AutoBloqueo);

        var otrosFinales = otrosUsuario
            .Select(otro => otrosCambios.FirstOrDefault(item => item.Numero == otro.Numero) is { } cambio
                ? otro with { Valor = cambio.Valor ? 1 : 0 } : otro)
            .Concat(otrosCambios.Where(cambio => otrosUsuario.All(otro => otro.Numero != cambio.Numero))
                .Select(cambio => catalogoOtros.First(otro => otro.Numero == cambio.Numero) with { Valor = cambio.Valor ? 1 : 0 }))
            .ToArray();
        // Defecto heredado: el procedimiento revierte todo si no recibe ningún "otro permiso" (Tipreg 5).
        if (otrosFinales.Length == 0) return Result.Failure(PermisosErrors.SinOtrosPermisos);

        return await store.GuardarAsync(usuario, ConstruirXml(usuario, programas, matriz, otrosFinales), cancellationToken);
    }

    /// <summary>
    /// Mismo criterio que AuthenticationRepository.GetPermissionsAsync: si un código está repetido,
    /// cada bandera se concede solo cuando todas las filas la conceden.
    /// </summary>
    public static IReadOnlyDictionary<int, PermisoRegistro> Consolidar(IEnumerable<PermisoRegistro> registros)
    {
        ArgumentNullException.ThrowIfNull(registros);
        return registros.GroupBy(item => item.Codigo).ToDictionary(group => group.Key, group => new PermisoRegistro(group.Key,
            group.First().Descripcion,
            group.All(item => item.Consultar), group.All(item => item.Crear), group.All(item => item.Modificar),
            group.All(item => item.Cancelar), group.All(item => item.Imprimir), group.Max(item => item.Percod)));
    }

    /// <summary>
    /// XML de dbo.pa_gen_permisos_usuarios: Encabezado/Codusu y un Detalle por programa (Tipreg ≠ 5 →
    /// nomdbfpermisos) y por permiso adicional (Tipreg = 5 → nomdbfpermisos2, Perusu = valor).
    /// Se envían las filas que deben quedar (el procedimiento borra todas las del usuario).
    /// Desreg se recorta a 50 porque las columnas destino son nvarchar(50) aunque el procedimiento lee 70.
    /// </summary>
    public static XElement ConstruirXml(int usuario, IReadOnlyList<ProgramaLegacy> programas,
        IReadOnlyList<PermisoRegistro> matriz, IReadOnlyList<OtroPermisoRegistro> otros)
    {
        ArgumentNullException.ThrowIfNull(programas);
        ArgumentNullException.ThrowIfNull(matriz);
        ArgumentNullException.ThrowIfNull(otros);
        var tipos = programas.ToDictionary(item => item.Codigo, item => item.Tipo);
        var encabezado = new XElement("Encabezado", new XElement("Codusu", usuario.ToString(CultureInfo.InvariantCulture)));
        foreach (var item in matriz)
        {
            var tipo = tipos.GetValueOrDefault(item.Codigo, 1);
            encabezado.Add(Detalle(item.Codigo, item.Descripcion, tipo == 5 ? 0 : tipo,
                item.Consultar, item.Crear, item.Modificar, item.Cancelar, item.Imprimir, item.Percod));
        }
        foreach (var otro in otros)
        {
            encabezado.Add(Detalle(otro.Numero, otro.Descripcion, 5, otro.Valor == 1, false, false, false, false, 0));
        }
        return encabezado;
    }

    private static XElement Detalle(int numero, string descripcion, int tipo, bool consultar, bool crear, bool modificar,
        bool cancelar, bool imprimir, int percod)
    {
        var texto = descripcion.Trim();
        return new XElement("Detalle",
            new XElement("Numreg", numero.ToString(CultureInfo.InvariantCulture)),
            new XElement("Desreg", texto.Length > 50 ? texto[..50] : texto),
            new XElement("Tipreg", tipo.ToString(CultureInfo.InvariantCulture)),
            new XElement("Perusu", consultar ? 1 : 0),
            new XElement("Percre", crear ? 1 : 0),
            new XElement("Permod", modificar ? 1 : 0),
            new XElement("Percan", cancelar ? 1 : 0),
            new XElement("Perimp", imprimir ? 1 : 0),
            new XElement("Percod", percod.ToString(CultureInfo.InvariantCulture)));
    }

    private static PermisoPrograma[] Combinar(IReadOnlyList<ProgramaLegacy> programas,
        IReadOnlyDictionary<int, PermisoRegistro> permisos) =>
        programas.Select(programa => permisos.TryGetValue(programa.Codigo, out var permiso)
            ? new PermisoPrograma(programa.Codigo, programa.Descripcion, programa.Menu, programa.Tipo, programa.Modulo,
                programa.Orden, permiso.Consultar, permiso.Crear, permiso.Modificar, permiso.Cancelar, permiso.Imprimir, true)
            : new PermisoPrograma(programa.Codigo, programa.Descripcion, programa.Menu, programa.Tipo, programa.Modulo,
                programa.Orden, false, false, false, false, false, false)).ToArray();

    private static OtroPermisoRegistro[] CombinarOtros(IReadOnlyList<OtroPermisoRegistro> catalogo,
        IReadOnlyList<OtroPermisoRegistro> usuario)
    {
        var valores = usuario.GroupBy(item => item.Numero).ToDictionary(group => group.Key, group => group.First());
        return catalogo.GroupBy(item => item.Numero).Select(group => group.First())
            .Select(item => valores.TryGetValue(item.Numero, out var propio)
                ? item with { Descripcion = propio.Descripcion.Trim(), Valor = propio.Valor == 1 ? 1 : 0 }
                : item with { Valor = 0 })
            .Concat(usuario.Where(item => catalogo.All(otro => otro.Numero != item.Numero))
                .GroupBy(item => item.Numero).Select(group => group.First()))
            .OrderBy(item => item.Numero).ToArray();
    }
}
