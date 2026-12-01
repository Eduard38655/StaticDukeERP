using DukeERP.Api.Common;
using DukeERP.Api.Modules.Catalogos.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Menú Utilitarios (MenUti): 700 Empresa, 704 Cambio de precio, 705 Fecha y tasa, 707 ITBIS, 708 Acerca de.</summary>
[ApiController]
[Route("api/utilitarios")]
public sealed class UtilitiesController(EmpresaService empresas, CambioPrecioService precios,
    ConfiguracionService configuracion, TasaItbisService tasas, IHostEnvironment environment) : ControllerBase
{
    [RequireAccess(700)]
    [HttpGet("empresa")]
    public async Task<IActionResult> GetCompany(CancellationToken cancellationToken)
    {
        var empresa = await empresas.ObtenerAsync(cancellationToken);
        return empresa is null ? EmpresaErrors.NoEncontrada.ToProblemResult(HttpContext) : Ok(empresa);
    }

    [RequireAccess(700, Capability.Modificar)]
    [HttpPut("empresa")]
    public async Task<IActionResult> UpdateCompany([FromBody] EmpresaDatos request, CancellationToken cancellationToken)
    {
        var result = await empresas.ActualizarAsync(request, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(704)]
    [HttpGet("cambio-precio/productos")]
    public async Task<IActionResult> GetPrices([FromQuery] int? departamento, [FromQuery] int? marca, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await precios.ListarAsync(new(departamento, marca, search, null), page, pageSize, cancellationToken));

    [RequireAccess(704)]
    [HttpGet("cambio-precio/departamentos")]
    public async Task<IActionResult> GetPriceDepartments(CancellationToken cancellationToken) =>
        Ok(await precios.ListarDepartamentosAsync(cancellationToken));

    [RequireAccess(704)]
    [HttpGet("cambio-precio/marcas")]
    public async Task<IActionResult> GetPriceBrands(CancellationToken cancellationToken) =>
        Ok(await precios.ListarMarcasAsync(cancellationToken));

    // POST de solo lectura: el cuerpo lleva el filtro y la regla; no escribe nada.
    [RequireAccess(704)]
    [HttpPost("cambio-precio/vista-previa")]
    public async Task<IActionResult> PreviewPriceChange([FromBody] CambioPrecioRequest request, CancellationToken cancellationToken)
    {
        var cambio = request.ToCambio();
        if (cambio.IsFailure) return cambio.Error.ToProblemResult(HttpContext);
        var result = await precios.PrevisualizarAsync(cambio.Value!, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(704, Capability.Modificar)]
    [HttpPost("cambio-precio/aplicar")]
    public async Task<IActionResult> ApplyPriceChange([FromBody] CambioPrecioRequest request, CancellationToken cancellationToken)
    {
        var cambio = request.ToCambio();
        if (cambio.IsFailure) return cambio.Error.ToProblemResult(HttpContext);
        var result = await precios.AplicarAsync(cambio.Value!, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(704, Capability.Modificar)]
    [HttpPut("cambio-precio/productos/{codigo:int}")]
    public async Task<IActionResult> UpdateProductPrice(int codigo, [FromBody] PreciosProducto request, CancellationToken cancellationToken)
    {
        var result = await precios.ActualizarProductoAsync(codigo, request, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(705)]
    [HttpGet("fecha-tasa")]
    public async Task<IActionResult> GetDateAndRate(CancellationToken cancellationToken) =>
        Ok(await configuracion.ObtenerFechaTasaAsync(cancellationToken));

    [RequireAccess(705, Capability.Modificar)]
    [HttpPut("fecha-tasa")]
    public async Task<IActionResult> UpdateDateAndRate([FromBody] FechaTasaRequest request, CancellationToken cancellationToken)
    {
        var result = await configuracion.GuardarFechaTasaAsync(request.FechaProcesos, request.TasaDolar, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(await configuracion.ObtenerFechaTasaAsync(cancellationToken));
    }

    [RequireAccess(707)]
    [HttpGet("tasas-itbis")]
    public async Task<IActionResult> GetTaxRates(CancellationToken cancellationToken) => Ok(await tasas.ListarAsync(cancellationToken));

    [RequireAccess(707, Capability.Crear)]
    [HttpPost("tasas-itbis")]
    public async Task<IActionResult> CreateTaxRate([FromBody] TasaItbisEntrada request, CancellationToken cancellationToken)
    {
        var result = await tasas.CrearAsync(request, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [RequireAccess(707, Capability.Modificar)]
    [HttpPut("tasas-itbis/{numero:int}")]
    public async Task<IActionResult> UpdateTaxRate(int numero, [FromBody] TasaItbisEntrada request, CancellationToken cancellationToken)
    {
        var result = await tasas.ActualizarAsync(numero, request, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(708)]
    [HttpGet("acerca-de")]
    public IActionResult GetAbout() => Ok(new AcercaDeResponse("DukeERP",
        typeof(UtilitiesController).Assembly.GetName().Version?.ToString(3) ?? "0.0.0", environment.EnvironmentName,
        DateTime.UtcNow, "Migración web del sistema SPS (Duke) sobre .NET y React."));
}
