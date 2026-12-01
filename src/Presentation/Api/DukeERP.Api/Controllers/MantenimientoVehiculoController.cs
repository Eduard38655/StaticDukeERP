using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Errors;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Compatibilidades por modelo y año (dbo.vehdbfaceites). Una ruta por pantalla legacy para que cada acción
/// lleve su código estático: 121 aceites, 122 filtros de aire, 123 filtros de aceite. Cada ruta solo acepta
/// departamentos de su categoría, así un permiso no habilita escribir en otra.
/// </summary>
[ApiController]
[Route("api/vehiculos/mantenimientos")]
public sealed class MantenimientoVehiculoController(IMantenimientoVehiculoQueries queries) : ControllerBase
{
    private const string Key = "{codMod:int}/{anio:int}/{anioFin:int}/{codPro:int}/{codDep:int}";

    // 121 Aceites por modelo y año
    [RequireAccess(121)][HttpGet("aceites/productos")]
    public Task<IActionResult> GetOilProducts(CancellationToken cancellationToken) => Products(MantenimientoVehiculoCategorias.Aceite, cancellationToken);
    [RequireAccess(121)][HttpGet("aceites")]
    public Task<IActionResult> GetOils([FromQuery] string? search, [FromQuery] int? codMod, [FromQuery] int? anio, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) => List(MantenimientoVehiculoCategorias.Aceite, search, codMod, anio, page, pageSize, cancellationToken);
    [RequireAccess(121)][HttpGet("aceites/" + Key)]
    public Task<IActionResult> GetOil(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Get(MantenimientoVehiculoCategorias.Aceite, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);
    [RequireAccess(121, Capability.Crear)][HttpPost("aceites")]
    public Task<IActionResult> CreateOil([FromBody] MantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Create(MantenimientoVehiculoCategorias.Aceite, request, cancellationToken);
    [RequireAccess(121, Capability.Modificar)][HttpPut("aceites")]
    public Task<IActionResult> UpdateOil([FromBody] ActualizarMantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Update(MantenimientoVehiculoCategorias.Aceite, request, cancellationToken);
    [RequireAccess(121, Capability.Cancelar)][HttpDelete("aceites/" + Key)]
    public Task<IActionResult> DeleteOil(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Delete(MantenimientoVehiculoCategorias.Aceite, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);

    // 122 Filtro de aire por modelo y año
    [RequireAccess(122)][HttpGet("filtros-aire/productos")]
    public Task<IActionResult> GetAirFilterProducts(CancellationToken cancellationToken) => Products(MantenimientoVehiculoCategorias.FiltroAire, cancellationToken);
    [RequireAccess(122)][HttpGet("filtros-aire")]
    public Task<IActionResult> GetAirFilters([FromQuery] string? search, [FromQuery] int? codMod, [FromQuery] int? anio, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) => List(MantenimientoVehiculoCategorias.FiltroAire, search, codMod, anio, page, pageSize, cancellationToken);
    [RequireAccess(122)][HttpGet("filtros-aire/" + Key)]
    public Task<IActionResult> GetAirFilter(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Get(MantenimientoVehiculoCategorias.FiltroAire, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);
    [RequireAccess(122, Capability.Crear)][HttpPost("filtros-aire")]
    public Task<IActionResult> CreateAirFilter([FromBody] MantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Create(MantenimientoVehiculoCategorias.FiltroAire, request, cancellationToken);
    [RequireAccess(122, Capability.Modificar)][HttpPut("filtros-aire")]
    public Task<IActionResult> UpdateAirFilter([FromBody] ActualizarMantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Update(MantenimientoVehiculoCategorias.FiltroAire, request, cancellationToken);
    [RequireAccess(122, Capability.Cancelar)][HttpDelete("filtros-aire/" + Key)]
    public Task<IActionResult> DeleteAirFilter(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Delete(MantenimientoVehiculoCategorias.FiltroAire, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);

    // 123 Filtro de aceite por modelo y año
    [RequireAccess(123)][HttpGet("filtros-aceite/productos")]
    public Task<IActionResult> GetOilFilterProducts(CancellationToken cancellationToken) => Products(MantenimientoVehiculoCategorias.FiltroAceite, cancellationToken);
    [RequireAccess(123)][HttpGet("filtros-aceite")]
    public Task<IActionResult> GetOilFilters([FromQuery] string? search, [FromQuery] int? codMod, [FromQuery] int? anio, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) => List(MantenimientoVehiculoCategorias.FiltroAceite, search, codMod, anio, page, pageSize, cancellationToken);
    [RequireAccess(123)][HttpGet("filtros-aceite/" + Key)]
    public Task<IActionResult> GetOilFilter(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Get(MantenimientoVehiculoCategorias.FiltroAceite, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);
    [RequireAccess(123, Capability.Crear)][HttpPost("filtros-aceite")]
    public Task<IActionResult> CreateOilFilter([FromBody] MantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Create(MantenimientoVehiculoCategorias.FiltroAceite, request, cancellationToken);
    [RequireAccess(123, Capability.Modificar)][HttpPut("filtros-aceite")]
    public Task<IActionResult> UpdateOilFilter([FromBody] ActualizarMantenimientoVehiculoRequest request, CancellationToken cancellationToken) => Update(MantenimientoVehiculoCategorias.FiltroAceite, request, cancellationToken);
    [RequireAccess(123, Capability.Cancelar)][HttpDelete("filtros-aceite/" + Key)]
    public Task<IActionResult> DeleteOilFilter(int codMod, int anio, int anioFin, int codPro, int codDep, CancellationToken cancellationToken) => Delete(MantenimientoVehiculoCategorias.FiltroAceite, ToKey(codMod, anio, anioFin, codPro, codDep), cancellationToken);

    private async Task<IActionResult> Products(string category, CancellationToken cancellationToken) =>
        Ok(await queries.GetProductsAsync(category, cancellationToken));

    private async Task<IActionResult> List(string category, string? search, int? codMod, int? anio, int page, int pageSize,
        CancellationToken cancellationToken) =>
        Ok(await queries.GetAllAsync(category, search, codMod, anio, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));

    private async Task<IActionResult> Get(string category, MantenimientoVehiculoKey key, CancellationToken cancellationToken)
    {
        if (!MantenimientoVehiculoCategorias.Pertenece(category, key.CodDep)) return OtraCategoria();
        var item = await queries.GetByIdAsync(key, cancellationToken);
        return item is null ? VehiculoErrors.MaintenanceNotFound.ToProblemResult(HttpContext) : Ok(item);
    }

    private async Task<IActionResult> Create(string category, MantenimientoVehiculoRequest request, CancellationToken cancellationToken)
    {
        if (!MantenimientoVehiculoCategorias.Pertenece(category, request.CodDep)) return OtraCategoria();
        var result = await queries.CreateAsync(request.ToInput(), cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    private async Task<IActionResult> Update(string category, ActualizarMantenimientoVehiculoRequest request, CancellationToken cancellationToken)
    {
        if (!MantenimientoVehiculoCategorias.Pertenece(category, request.CodDepOriginal) ||
            !MantenimientoVehiculoCategorias.Pertenece(category, request.CodDep)) return OtraCategoria();
        var result = await queries.UpdateAsync(request.ToKey(), request.ToInput(), cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    private async Task<IActionResult> Delete(string category, MantenimientoVehiculoKey key, CancellationToken cancellationToken)
    {
        if (!MantenimientoVehiculoCategorias.Pertenece(category, key.CodDep)) return OtraCategoria();
        var result = await queries.DeleteAsync(key, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }

    private IActionResult OtraCategoria() => Error.Validation("Vehiculos.CategoriaIncorrecta",
        "El departamento del producto no corresponde a esta pantalla de mantenimiento.").ToProblemResult(HttpContext);

    private static MantenimientoVehiculoKey ToKey(int codMod, int anio, int anioFin, int codPro, int codDep) =>
        new() { CodMod = codMod, AnoVeh = anio, AnoFin = anioFin, CodPro = codPro, CodDep = codDep };
}

public record MantenimientoVehiculoRequest(int CodMod, int Anio, int AnioFin, int CodPro, int CanPro, int CodDep)
{
    public MantenimientoVehiculoInput ToInput() => new() { CodMod = CodMod, AnoVeh = Anio, AnoFin = AnioFin, CodPro = CodPro, CanPro = CanPro, CodDep = CodDep };
}

public sealed record ActualizarMantenimientoVehiculoRequest(
    int CodModOriginal,
    int AnioOriginal,
    int AnioFinOriginal,
    int CodProOriginal,
    int CodDepOriginal,
    int CodMod,
    int Anio,
    int AnioFin,
    int CodPro,
    int CanPro,
    int CodDep) : MantenimientoVehiculoRequest(CodMod, Anio, AnioFin, CodPro, CanPro, CodDep)
{
    public MantenimientoVehiculoKey ToKey() => new() { CodMod = CodModOriginal, AnoVeh = AnioOriginal, AnoFin = AnioFinOriginal, CodPro = CodProOriginal, CodDep = CodDepOriginal };
}
