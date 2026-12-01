using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Suplidores;
using DukeERP.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/suplidores")]
public sealed class SuppliersController(ISuplidorQueries queries) : ControllerBase
{
    [RequireAccess(64, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] bool includeInactive = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        Ok(await queries.GetAllAsync(search, includeInactive, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));

    [RequireAccess(64, Capability.Consultar)]
    [HttpGet("catalogos")]
    public async Task<IActionResult> GetCatalogs(CancellationToken cancellationToken = default) =>
        Ok(await queries.GetCatalogsAsync(cancellationToken));

    [RequireAccess(64, Capability.Consultar)]
    [HttpGet("{supplierId:int}")]
    public async Task<IActionResult> GetById(int supplierId, CancellationToken cancellationToken = default)
    {
        var supplier = await queries.GetByIdAsync(supplierId, cancellationToken);
        return supplier is null ? SuplidorErrors.NotFound(supplierId).ToProblemResult(HttpContext) : Ok(supplier);
    }

    [RequireAccess(64, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SuplidorRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.CreateAsync(request.ToEntity(), cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { supplierId = result.Value!.CodSup }, result.Value);
    }

    [RequireAccess(64, Capability.Modificar)]
    [HttpPut("{supplierId:int}")]
    public async Task<IActionResult> Update(int supplierId, [FromBody] SuplidorRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateAsync(supplierId, request.ToEntity(), cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(64, Capability.Cancelar)]
    [HttpDelete("{supplierId:int}")]
    public async Task<IActionResult> Delete(int supplierId, CancellationToken cancellationToken = default)
    {
        var result = await queries.DeleteAsync(supplierId, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}

public sealed record SuplidorRequest(
    string NomSup,
    string DirSup,
    string TelSup,
    int CodCiu,
    int CodTip,
    int CodCon,
    string RncSup,
    string CelSup,
    string FaxSup,
    string EmaSup,
    string RepSup,
    int NoItbi,
    int CodGas,
    int Nulo,
    string CueCon,
    string CueGas,
    int? RetIsr,
    int? RetItbis,
    string? RefSup,
    int? CodTipRet,
    int? SupTar,
    string? ObsSup)
{
    public Suplidor ToEntity() => new()
    {
        NomSup = NomSup,
        DirSup = DirSup,
        TelSup = TelSup,
        CodCiu = CodCiu,
        CodTip = CodTip,
        CodCon = CodCon,
        RncSup = RncSup,
        CelSup = CelSup,
        FaxSup = FaxSup,
        EmaSup = EmaSup,
        RepSup = RepSup,
        NoItbi = NoItbi,
        CodGas = CodGas,
        Nulo = Nulo,
        CueCon = CueCon,
        CueGas = CueGas,
        RetIsr = RetIsr,
        RetItbis = RetItbis,
        RefSup = RefSup,
        CodTipRet = CodTipRet,
        SupTar = SupTar,
        ObsSup = ObsSup
    };
}
