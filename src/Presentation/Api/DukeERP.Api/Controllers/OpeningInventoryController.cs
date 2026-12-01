using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.OperationalDocuments;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/inventory/opening-balances")]
public sealed class OpeningInventoryController(IOperationalDocumentQueries queries) : ControllerBase
{
    [RequireAccess(15)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] OperationalDocumentFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetAllAsync(OperationalDocumentKind.OpeningInventory, filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(15)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(OperationalDocumentKind.OpeningInventory, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
