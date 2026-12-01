using DukeERP.Api.Common;
using DukeERP.Api.Modules.Catalogos.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Catálogos simples legacy. Cada acción declara su propio código de invdbfprogramas para que
/// AccessMiddleware lo aplique sin resolución dinámica; todas delegan en <see cref="CatalogoService"/>.
/// </summary>
[ApiController]
[Route("api/catalogos")]
public sealed class CatalogsController(CatalogoService service) : ControllerBase
{
    // 5 TIPOS DE AJUSTES
    [RequireAccess(5)][HttpGet("tipos-ajuste")]
    public Task<IActionResult> GetAdjustmentTypes([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.TiposAjuste, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(5, Capability.Crear)][HttpPost("tipos-ajuste")]
    public Task<IActionResult> CreateAdjustmentType([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.TiposAjuste, request, cancellationToken);
    [RequireAccess(5, Capability.Modificar)][HttpPut("tipos-ajuste/{codigo:int}")]
    public Task<IActionResult> UpdateAdjustmentType(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.TiposAjuste, codigo, request, cancellationToken);
    [RequireAccess(5, Capability.Cancelar)][HttpDelete("tipos-ajuste/{codigo:int}")]
    public Task<IActionResult> CancelAdjustmentType(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.TiposAjuste, codigo, cancellationToken);

    // 40 CONDICIONES
    [RequireAccess(40)][HttpGet("condiciones")]
    public Task<IActionResult> GetPaymentTerms([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.Condiciones, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(40, Capability.Crear)][HttpPost("condiciones")]
    public Task<IActionResult> CreatePaymentTerm([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.Condiciones, request, cancellationToken);
    [RequireAccess(40, Capability.Modificar)][HttpPut("condiciones/{codigo:int}")]
    public Task<IActionResult> UpdatePaymentTerm(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.Condiciones, codigo, request, cancellationToken);
    [RequireAccess(40, Capability.Cancelar)][HttpDelete("condiciones/{codigo:int}")]
    public Task<IActionResult> CancelPaymentTerm(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.Condiciones, codigo, cancellationToken);

    // 41 CONCEPTOS (CxC)
    [RequireAccess(41)][HttpGet("conceptos-cxc")]
    public Task<IActionResult> GetReceivableConcepts([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.ConceptosCxc, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(41, Capability.Crear)][HttpPost("conceptos-cxc")]
    public Task<IActionResult> CreateReceivableConcept([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.ConceptosCxc, request, cancellationToken);
    [RequireAccess(41, Capability.Modificar)][HttpPut("conceptos-cxc/{codigo:int}")]
    public Task<IActionResult> UpdateReceivableConcept(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.ConceptosCxc, codigo, request, cancellationToken);
    [RequireAccess(41, Capability.Cancelar)][HttpDelete("conceptos-cxc/{codigo:int}")]
    public Task<IActionResult> CancelReceivableConcept(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.ConceptosCxc, codigo, cancellationToken);

    // 42 TIPOS DE CLIENTES
    [RequireAccess(42)][HttpGet("tipos-cliente")]
    public Task<IActionResult> GetCustomerTypes([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.TiposCliente, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(42, Capability.Crear)][HttpPost("tipos-cliente")]
    public Task<IActionResult> CreateCustomerType([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.TiposCliente, request, cancellationToken);
    [RequireAccess(42, Capability.Modificar)][HttpPut("tipos-cliente/{codigo:int}")]
    public Task<IActionResult> UpdateCustomerType(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.TiposCliente, codigo, request, cancellationToken);
    [RequireAccess(42, Capability.Cancelar)][HttpDelete("tipos-cliente/{codigo:int}")]
    public Task<IActionResult> CancelCustomerType(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.TiposCliente, codigo, cancellationToken);

    // 43 CIUDADES
    [RequireAccess(43)][HttpGet("ciudades")]
    public Task<IActionResult> GetCities([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.Ciudades, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(43, Capability.Crear)][HttpPost("ciudades")]
    public Task<IActionResult> CreateCity([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.Ciudades, request, cancellationToken);
    [RequireAccess(43, Capability.Modificar)][HttpPut("ciudades/{codigo:int}")]
    public Task<IActionResult> UpdateCity(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.Ciudades, codigo, request, cancellationToken);
    [RequireAccess(43, Capability.Cancelar)][HttpDelete("ciudades/{codigo:int}")]
    public Task<IActionResult> CancelCity(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.Ciudades, codigo, cancellationToken);

    // 44 RUTAS
    [RequireAccess(44)][HttpGet("rutas")]
    public Task<IActionResult> GetRoutes([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.Rutas, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(44, Capability.Crear)][HttpPost("rutas")]
    public Task<IActionResult> CreateRoute([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.Rutas, request, cancellationToken);
    [RequireAccess(44, Capability.Modificar)][HttpPut("rutas/{codigo:int}")]
    public Task<IActionResult> UpdateRoute(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.Rutas, codigo, request, cancellationToken);
    [RequireAccess(44, Capability.Cancelar)][HttpDelete("rutas/{codigo:int}")]
    public Task<IActionResult> CancelRoute(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.Rutas, codigo, cancellationToken);

    // 65 TIPOS DE SUPLIDORES
    [RequireAccess(65)][HttpGet("tipos-suplidor")]
    public Task<IActionResult> GetSupplierTypes([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.TiposSuplidor, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(65, Capability.Crear)][HttpPost("tipos-suplidor")]
    public Task<IActionResult> CreateSupplierType([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.TiposSuplidor, request, cancellationToken);
    [RequireAccess(65, Capability.Modificar)][HttpPut("tipos-suplidor/{codigo:int}")]
    public Task<IActionResult> UpdateSupplierType(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.TiposSuplidor, codigo, request, cancellationToken);
    [RequireAccess(65, Capability.Cancelar)][HttpDelete("tipos-suplidor/{codigo:int}")]
    public Task<IActionResult> CancelSupplierType(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.TiposSuplidor, codigo, cancellationToken);

    // 18 CONFIGURACION CTAS CONTABLES
    [RequireAccess(18)][HttpGet("cuentas-inventario")]
    public Task<IActionResult> GetInventoryAccounts([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.CuentasInventario, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(18, Capability.Crear)][HttpPost("cuentas-inventario")]
    public Task<IActionResult> CreateInventoryAccount([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.CuentasInventario, request, cancellationToken);
    [RequireAccess(18, Capability.Modificar)][HttpPut("cuentas-inventario/{codigo:int}")]
    public Task<IActionResult> UpdateInventoryAccount(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.CuentasInventario, codigo, request, cancellationToken);
    [RequireAccess(18, Capability.Cancelar)][HttpDelete("cuentas-inventario/{codigo:int}")]
    public Task<IActionResult> CancelInventoryAccount(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.CuentasInventario, codigo, cancellationToken);

    // 700 EMPRESA → sucursales
    [RequireAccess(700)][HttpGet("sucursales")]
    public Task<IActionResult> GetBranches([FromQuery] string? search, [FromQuery] bool incluirAnulados = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => List(CatalogosDefinidos.Sucursales, search, incluirAnulados, page, pageSize, cancellationToken);
    [RequireAccess(700, Capability.Crear)][HttpPost("sucursales")]
    public Task<IActionResult> CreateBranch([FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Create(CatalogosDefinidos.Sucursales, request, cancellationToken);
    [RequireAccess(700, Capability.Modificar)][HttpPut("sucursales/{codigo:int}")]
    public Task<IActionResult> UpdateBranch(int codigo, [FromBody] CatalogoRequest request, CancellationToken cancellationToken) => Update(CatalogosDefinidos.Sucursales, codigo, request, cancellationToken);
    [RequireAccess(700, Capability.Cancelar)][HttpDelete("sucursales/{codigo:int}")]
    public Task<IActionResult> CancelBranch(int codigo, CancellationToken cancellationToken) => Cancel(CatalogosDefinidos.Sucursales, codigo, cancellationToken);

    // Opciones de referencia para los selectores del formulario de cada catálogo.
    [RequireAccess(44)][HttpGet("referencias/vendedores")]
    public async Task<IActionResult> GetSalespeople([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.ListarReferenciaAsync(CatalogosDefinidos.ReferenciaVendedor, search, cancellationToken));

    [RequireAccess(18)][HttpGet("referencias/cuentas-contables")]
    public async Task<IActionResult> GetLedgerAccounts([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.ListarReferenciaAsync(CatalogosDefinidos.ReferenciaCuentaContable, search, cancellationToken));

    [RequireAccess(41)][HttpGet("referencias/tasas-itbis-cxc")]
    public async Task<IActionResult> GetReceivableTaxRates([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.ListarReferenciaAsync(CatalogosDefinidos.ReferenciaTasaItbisCxc, search, cancellationToken));

    private async Task<IActionResult> List(CatalogoDefinicion definicion, string? search, bool incluirAnulados, int page,
        int pageSize, CancellationToken cancellationToken) =>
        Ok(await service.ListarAsync(definicion, search, incluirAnulados, page, pageSize, cancellationToken));

    private async Task<IActionResult> Create(CatalogoDefinicion definicion, CatalogoRequest request, CancellationToken cancellationToken)
    {
        var entrada = request.ToEntrada();
        if (entrada.IsFailure) return entrada.Error.ToProblemResult(HttpContext);
        var result = await service.CrearAsync(definicion, entrada.Value!, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    private async Task<IActionResult> Update(CatalogoDefinicion definicion, int codigo, CatalogoRequest request,
        CancellationToken cancellationToken)
    {
        var entrada = request.ToEntrada();
        if (entrada.IsFailure) return entrada.Error.ToProblemResult(HttpContext);
        var result = await service.ActualizarAsync(definicion, codigo, entrada.Value!, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    private async Task<IActionResult> Cancel(CatalogoDefinicion definicion, int codigo, CancellationToken cancellationToken)
    {
        var result = await service.AnularAsync(definicion, codigo, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}
