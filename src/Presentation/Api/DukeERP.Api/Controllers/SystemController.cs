using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Modules.System.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.System;

[ApiController]
[Route("")]
public sealed class SystemController(IHostEnvironment environment) : ControllerBase
{
    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("health/live", Name = "HealthLive")]
    [ProducesResponseType<ApiHealthResponse>(StatusCodes.Status200OK)]
    public ActionResult<ApiHealthResponse> HealthLive() => Ok(new ApiHealthResponse("ok"));

    [RequireAccess(17, Capability.Consultar)]
    [HttpGet("api/system/info", Name = "SystemInfo")]
    [ProducesResponseType<ApiInfoResponse>(StatusCodes.Status200OK)]
    public ActionResult<ApiInfoResponse> Info()
    {
        var version = typeof(ApiInfoResponse).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        return Ok(new ApiInfoResponse("DukeERP API", version, environment.EnvironmentName, DateTime.UtcNow));
    }
}
