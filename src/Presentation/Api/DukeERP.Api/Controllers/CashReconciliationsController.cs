using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.OperationalDocuments;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/cash-reconciliations")]
public sealed class CashReconciliationsController(IOperationalDocumentQueries queries) : ControllerBase
{
    [RequireAccess(101)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] OperationalDocumentFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetAllAsync(OperationalDocumentKind.CashReconciliation, filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(101)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(OperationalDocumentKind.CashReconciliation, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
