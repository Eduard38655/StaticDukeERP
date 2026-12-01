using System.Net.Mail;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Catalogos;

/// <summary>Datos de Duke_Comun.dbo.invdbfempresas (compartidos por duke y duke2).</summary>
public sealed record EmpresaDatos(string Nombre, string Direccion, string Telefono, string Correo, string Rnc,
    string? RazonSocial, string? NombreComercial, string? ActividadEconomica, string? TelefonoEmisor,
    string? TelefonoEmisor2, string? SitioWeb);

public sealed record Empresa(decimal Codigo, EmpresaDatos Datos, int Nulo);

public interface IEmpresaStore
{
    Task<Empresa?> ObtenerAsync(CancellationToken cancellationToken = default);
    Task<Result<Empresa>> ActualizarAsync(decimal codigo, EmpresaDatos datos, CancellationToken cancellationToken = default);
}

public static class EmpresaErrors
{
    public static Error NoEncontrada { get; } = Error.NotFound("Empresa.NoEncontrada", "No hay empresa registrada en Duke_Comun.");
    public static Error CampoInvalido(string campo, string detalle) =>
        Error.Validation("Empresa.CampoInvalido", $"{campo}: {detalle}.");
}

public sealed class EmpresaService(IEmpresaStore store)
{
    public Task<Empresa?> ObtenerAsync(CancellationToken cancellationToken = default) => store.ObtenerAsync(cancellationToken);

    public async Task<Result<Empresa>> ActualizarAsync(EmpresaDatos datos, CancellationToken cancellationToken = default)
    {
        var validos = Validar(datos);
        if (validos.IsFailure) return Result<Empresa>.Failure(validos.Error);
        var actual = await store.ObtenerAsync(cancellationToken);
        return actual is null
            ? Result<Empresa>.Failure(EmpresaErrors.NoEncontrada)
            : await store.ActualizarAsync(actual.Codigo, validos.Value!, cancellationToken);
    }

    public static Result<EmpresaDatos> Validar(EmpresaDatos datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        var nombre = (datos.Nombre ?? string.Empty).Trim();
        if (nombre.Length is 0 or > 100) return Falla("Nombre", "es obligatorio y admite hasta 100 caracteres");
        var rnc = (datos.Rnc ?? string.Empty).Trim();
        var digitos = rnc.Replace("-", string.Empty, StringComparison.Ordinal);
        // RNC dominicano: 9 dígitos (persona jurídica) u 11 (cédula). El legacy lo guarda como texto (char 30).
        if (rnc.Length > 30 || (digitos.Length > 0 && (!digitos.All(char.IsAsciiDigit) || digitos.Length is not (9 or 11))))
            return Falla("RNC", "debe tener 9 u 11 dígitos");
        var correo = (datos.Correo ?? string.Empty).Trim();
        if (correo.Length > 100 || (correo.Length > 0 && !MailAddress.TryCreate(correo, out _)))
            return Falla("Correo", "no es una dirección válida");
        var limpio = new EmpresaDatos(nombre, Texto(datos.Direccion), Texto(datos.Telefono), correo, rnc,
            Opcional(datos.RazonSocial), Opcional(datos.NombreComercial), Opcional(datos.ActividadEconomica),
            Opcional(datos.TelefonoEmisor), Opcional(datos.TelefonoEmisor2), Opcional(datos.SitioWeb));
        if (limpio.Direccion.Length > 150) return Falla("Dirección", "admite hasta 150 caracteres");
        if (limpio.Telefono.Length > 100) return Falla("Teléfono", "admite hasta 100 caracteres");
        if ((limpio.RazonSocial?.Length ?? 0) > 200) return Falla("Razón social", "admite hasta 200 caracteres");
        if ((limpio.NombreComercial?.Length ?? 0) > 200) return Falla("Nombre comercial", "admite hasta 200 caracteres");
        if ((limpio.ActividadEconomica?.Length ?? 0) > 200) return Falla("Actividad económica", "admite hasta 200 caracteres");
        if ((limpio.TelefonoEmisor?.Length ?? 0) > 20 || (limpio.TelefonoEmisor2?.Length ?? 0) > 20)
            return Falla("Teléfono del emisor", "admite hasta 20 caracteres");
        if ((limpio.SitioWeb?.Length ?? 0) > 200) return Falla("Sitio web", "admite hasta 200 caracteres");
        return Result<EmpresaDatos>.Success(limpio);
    }

    private static Result<EmpresaDatos> Falla(string campo, string detalle) =>
        Result<EmpresaDatos>.Failure(EmpresaErrors.CampoInvalido(campo, detalle));

    private static string Texto(string? value) => (value ?? string.Empty).Trim();

    // NULL y cadena vacía son distintos en las columnas opcionales: se conserva lo que llegue.
    private static string? Opcional(string? value) => value?.Trim();
}
