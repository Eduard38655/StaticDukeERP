using System.Text.Json;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Api.Modules.Catalogos.Contracts;

public sealed record CatalogoRequest(string? Descripcion, int? Nulo, Dictionary<string, JsonElement>? Campos)
{
    /// <summary>Convierte los valores JSON a decimal o string; cualquier otro tipo se rechaza.</summary>
    public Result<CatalogoEntrada> ToEntrada()
    {
        var campos = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (nombre, valor) in Campos ?? [])
        {
            switch (valor.ValueKind)
            {
                case JsonValueKind.Null or JsonValueKind.Undefined:
                    campos[nombre] = null;
                    break;
                case JsonValueKind.String:
                    campos[nombre] = valor.GetString();
                    break;
                case JsonValueKind.Number when valor.TryGetDecimal(out var numero):
                    campos[nombre] = numero;
                    break;
                default:
                    return Result<CatalogoEntrada>.Failure(Error.Validation("Catalogo.TipoNoAdmitido",
                        $"El campo '{nombre}' debe ser un número o un texto."));
            }
        }
        return Result<CatalogoEntrada>.Success(new(Descripcion, Nulo, campos));
    }
}

public sealed record ComponenteRequest(int Producto, int Componente, decimal Cantidad);

public sealed record CantidadComponenteRequest(decimal Cantidad);

public sealed record CambiosConfiguracionRequest(IReadOnlyList<CambioConfiguracion>? Cambios);

public sealed record FechaTasaRequest(DateTime FechaProcesos, decimal TasaDolar);

public sealed record PermisosUsuarioRequest(IReadOnlyList<CambioPermiso>? Programas, IReadOnlyList<CambioOtroPermiso>? Otros);

public sealed record CambioPrecioRequest(int? Departamento, int? Marca, string? Search, IReadOnlyList<int>? Productos,
    bool Contado, bool Credito, bool Especial, string? Tipo, decimal Valor)
{
    public Result<CambioPrecioMasivo> ToCambio()
    {
        TipoAjustePrecio? tipo = Tipo?.Trim().ToUpperInvariant() switch
        {
            "PORCENTAJE" => TipoAjustePrecio.Porcentaje,
            "MONTO" => TipoAjustePrecio.Monto,
            _ => null
        };
        return tipo is null
            ? Result<CambioPrecioMasivo>.Failure(CambioPrecioErrors.ValorInvalido("El tipo debe ser 'porcentaje' o 'monto'."))
            : Result<CambioPrecioMasivo>.Success(new(new(Departamento, Marca, Search, Productos), Contado, Credito, Especial,
                tipo.Value, Valor));
    }
}

public sealed record AcercaDeResponse(string Sistema, string Version, string Entorno, DateTime FechaServidorUtc,
    string Descripcion);
