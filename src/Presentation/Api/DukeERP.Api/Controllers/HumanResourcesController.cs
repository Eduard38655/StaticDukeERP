using System.Globalization;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Recursos humanos (amplía Nómina). Ningún proceso tiene código propio en dbo.invdbfprogramas: se usan los
/// códigos padre 500 (empleados), 525 (crear nómina), 526/576 (préstamos) y 550/551 (reportes).
/// Ver specs/migration/rrhh-spec.md.
/// </summary>
[ApiController]
[Route("api/payroll/hr")]
[Produces("application/json")]
public sealed class HumanResourcesController(INominaRrhh rrhh) : ControllerBase
{
    private static readonly Dictionary<string, NovedadRrhhTipo> Novedades = new(StringComparer.OrdinalIgnoreCase)
    {
        ["licencias"] = NovedadRrhhTipo.Licencia,
        ["permisos"] = NovedadRrhhTipo.Permiso,
        ["ausencias"] = NovedadRrhhTipo.Ausencia,
        ["capacitaciones"] = NovedadRrhhTipo.Capacitacion,
    };

    [RequireAccess(500, Capability.Consultar, AlternativeCodes = [525, 526, 550, 551, 576])]
    [HttpGet("availability")]
    public async Task<IActionResult> GetAvailability(CancellationToken cancellationToken) =>
        Ok(await rrhh.DisponibilidadAsync(cancellationToken));

    // ---------------------------------------------------------------- Vacaciones

    [RequireAccess(500, Capability.Consultar, AlternativeCodes = [525])]
    [HttpGet("vacations/entitlement/{codigoEmpleado:int}")]
    public async Task<IActionResult> GetVacationEntitlement(int codigoEmpleado, [FromQuery] DateTime? aLaFecha, CancellationToken cancellationToken)
    {
        var derecho = await rrhh.DerechoVacacionesAsync(codigoEmpleado, (aLaFecha ?? DateTime.Today).Date, cancellationToken);
        return derecho is null ? RrhhErrors.EmpleadoNoEncontrado(codigoEmpleado).ToProblemResult(HttpContext) : Ok(derecho);
    }

    [RequireAccess(500, Capability.Consultar, AlternativeCodes = [525])]
    [HttpGet("vacations/requests")]
    public async Task<IActionResult> GetVacationRequests([FromQuery] int? codigoEmpleado, [FromQuery] bool soloPendientes = false, CancellationToken cancellationToken = default) =>
        Ok(await rrhh.SolicitudesAsync(codigoEmpleado, soloPendientes, cancellationToken));

    [RequireAccess(500, Capability.Crear)]
    [HttpPost("vacations/requests")]
    public async Task<IActionResult> CreateVacationRequest([FromBody] SolicitudVacacionesCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.GuardarSolicitudAsync(null, command, cancellationToken));

    [RequireAccess(500, Capability.Modificar)]
    [HttpPut("vacations/requests/{registro:int}")]
    public async Task<IActionResult> UpdateVacationRequest(int registro, [FromBody] SolicitudVacacionesCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.GuardarSolicitudAsync(registro, command, cancellationToken));

    [RequireAccess(500, Capability.Modificar)]
    [HttpPost("vacations/requests/{registro:int}/approve")]
    public async Task<IActionResult> ApproveVacationRequest(int registro, [FromBody] AprobacionVacacionesCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.AprobarSolicitudAsync(registro, command, cancellationToken));

    [RequireAccess(525, Capability.Consultar, AlternativeCodes = [500, 551])]
    [HttpGet("vacations/records")]
    public async Task<IActionResult> GetVacationRecords([FromQuery] int? codigoEmpleado, CancellationToken cancellationToken) =>
        Ok(await rrhh.RegistrosVacacionesAsync(codigoEmpleado, cancellationToken));

    [RequireAccess(525, Capability.Crear)]
    [HttpPost("vacations/records")]
    public async Task<IActionResult> CreateVacationRecord([FromBody] RegistroVacacionesCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.GuardarRegistroVacacionesAsync(null, command, cancellationToken));

    [RequireAccess(525, Capability.Modificar)]
    [HttpPut("vacations/records/{registro:int}")]
    public async Task<IActionResult> UpdateVacationRecord(int registro, [FromBody] RegistroVacacionesCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.GuardarRegistroVacacionesAsync(registro, command, cancellationToken));

    // ---------------------------------------------------------------- Licencias, permisos, ausencias, capacitación

    [RequireAccess(500, Capability.Consultar)]
    [HttpGet("leaves/{tipo}")]
    public async Task<IActionResult> GetLeaves(string tipo, [FromQuery] int? codigoEmpleado, CancellationToken cancellationToken) =>
        Novedades.TryGetValue(tipo, out var novedad)
            ? Ok(await rrhh.NovedadesAsync(novedad, codigoEmpleado, cancellationToken))
            : TipoInvalido();

    [RequireAccess(500, Capability.Crear)]
    [HttpPost("leaves/{tipo}")]
    public async Task<IActionResult> CreateLeave(string tipo, [FromBody] NovedadRrhhCommand command, CancellationToken cancellationToken) =>
        Novedades.TryGetValue(tipo, out var novedad)
            ? Respond(await rrhh.GuardarNovedadAsync(novedad, null, command, cancellationToken))
            : TipoInvalido();

    [RequireAccess(500, Capability.Modificar)]
    [HttpPut("leaves/{tipo}/{registro:int}")]
    public async Task<IActionResult> UpdateLeave(string tipo, int registro, [FromBody] NovedadRrhhCommand command, CancellationToken cancellationToken) =>
        Novedades.TryGetValue(tipo, out var novedad)
            ? Respond(await rrhh.GuardarNovedadAsync(novedad, registro, command, cancellationToken))
            : TipoInvalido();

    // ---------------------------------------------------------------- Cambio de sueldo

    [RequireAccess(500, Capability.Consultar)]
    [HttpGet("salary-changes")]
    public async Task<IActionResult> GetSalaryChanges([FromQuery] int? codigoEmpleado, CancellationToken cancellationToken) =>
        Ok(await rrhh.CambiosSueldoAsync(codigoEmpleado, cancellationToken));

    [RequireAccess(500, Capability.Modificar)]
    [HttpPost("salary-changes")]
    public async Task<IActionResult> CreateSalaryChange([FromBody] CambioSueldoCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.CambiarSueldoAsync(command, cancellationToken));

    // ---------------------------------------------------------------- Salida / despido

    [RequireAccess(500, Capability.Consultar, AlternativeCodes = [550])]
    [HttpGet("separations")]
    public async Task<IActionResult> GetSeparations([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int? codigoEmpleado, CancellationToken cancellationToken) =>
        desde > hasta
            ? NominaErrors.PeriodoInvalido.ToProblemResult(HttpContext)
            : Ok(await rrhh.SalidasAsync(desde, hasta, codigoEmpleado, cancellationToken));

    [RequireAccess(500, Capability.Modificar)]
    [HttpPost("employees/{codigo:int}/separation")]
    public async Task<IActionResult> RegisterSeparation(int codigo, [FromBody] SalidaEmpleadoCommand command, CancellationToken cancellationToken)
    {
        var resultado = await rrhh.RegistrarSalidaAsync(codigo, command, cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.Error.ToProblemResult(HttpContext);
    }

    // ---------------------------------------------------------------- Balance y cobros de préstamos

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [500, 526])]
    [HttpGet("employees/{codigo:int}/balance")]
    public async Task<IActionResult> GetBalance(int codigo, CancellationToken cancellationToken)
    {
        var balance = await rrhh.BalanceAsync(codigo, cancellationToken);
        return balance is null ? RrhhErrors.EmpleadoNoEncontrado(codigo).ToProblemResult(HttpContext) : Ok(balance);
    }

    [RequireAccess(526, Capability.Crear)]
    [HttpPost("loan-payments")]
    public async Task<IActionResult> CreateLoanPayment([FromBody] CobroPrestamoCommand command, CancellationToken cancellationToken) =>
        Respond(await rrhh.RegistrarCobroAsync(command, cancellationToken));

    // ---------------------------------------------------------------- Regalía (salario de Navidad)

    [RequireAccess(551, Capability.Imprimir)]
    [HttpGet("christmas-bonus")]
    public async Task<IActionResult> GetChristmasBonus([FromQuery] int? anio, [FromQuery] int? tipoNomina, [FromQuery] bool incluirInactivos = false, CancellationToken cancellationToken = default)
    {
        var periodo = anio ?? DateTime.Today.Year;
        return periodo is < 1950 or > 2100
            ? RrhhErrors.Validacion("El año no es válido.").ToProblemResult(HttpContext)
            : Ok(await rrhh.RegaliaAsync(periodo, tipoNomina, incluirInactivos, cancellationToken));
    }

    [RequireAccess(551, Capability.Imprimir)]
    [HttpGet("christmas-bonus/receipts/{numeroNomina:int}")]
    public async Task<IActionResult> GetChristmasBonusReceipts(int numeroNomina, CancellationToken cancellationToken) =>
        Ok(await rrhh.RecibosRegaliaAsync(numeroNomina, cancellationToken));

    private IActionResult TipoInvalido() =>
        RrhhErrors.Validacion("Tipo no válido: use licencias, permisos, ausencias o capacitaciones.").ToProblemResult(HttpContext);

    private IActionResult Respond(Result<int> result) =>
        result.IsSuccess
            ? Ok(new { registro = result.Value, numero = result.Value.ToString(CultureInfo.InvariantCulture) })
            : result.Error.ToProblemResult(HttpContext);
}
