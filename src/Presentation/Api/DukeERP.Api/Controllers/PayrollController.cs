using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Nómina (códigos legacy 500–505, 525–529, 550–551, 575–576). Ver specs/migration/nomina-spec.md.
/// </summary>
[ApiController]
[Route("api/payroll")]
[Produces("application/json")]
public sealed class PayrollController(
    INominaCatalogos catalogos,
    IEmpleadosNomina empleados,
    INominaPrestamos prestamos,
    INominaRegistros registros,
    INominaStore nominas,
    NominaProcesoService procesos) : ControllerBase
{
    // ---------------------------------------------------------------- 500 Empleados

    [RequireAccess(500, Capability.Consultar, AlternativeCodes = [525, 526, 527, 550, 576])]
    [HttpGet("employees")]
    public async Task<IActionResult> GetEmployees([FromQuery] string? search, [FromQuery] bool incluirInactivos = false, CancellationToken cancellationToken = default) =>
        Ok(await empleados.ListarResumenAsync(search, incluirInactivos, cancellationToken));

    [RequireAccess(500, Capability.Crear)]
    [HttpPost("employees")]
    public async Task<IActionResult> CreateEmployee([FromBody] EmpleadoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await empleados.CrearAsync(command, cancellationToken), codigo => new { codigo });

    [RequireAccess(500, Capability.Modificar)]
    [HttpPut("employees/{codigo:int}")]
    public async Task<IActionResult> UpdateEmployee(int codigo, [FromBody] EmpleadoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await empleados.ActualizarAsync(codigo, command, cancellationToken), numero => new { codigo = numero });

    [RequireAccess(505, Capability.Consultar, AlternativeCodes = [500])]
    [HttpGet("employees/{codigo:int}/fixed-items")]
    public async Task<IActionResult> GetFixedItems(int codigo, CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarFijosAsync(codigo, cancellationToken));

    [RequireAccess(505, Capability.Modificar)]
    [HttpPut("employees/{codigo:int}/fixed-items")]
    public async Task<IActionResult> ReplaceFixedItems(int codigo, [FromBody] IngresosDeduccionesFijosCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ReemplazarFijosAsync(codigo, command, cancellationToken), lineas => lineas);

    // ---------------------------------------------------------------- 501 / 503 / 504 catálogos simples

    [RequireAccess(501, Capability.Consultar, AlternativeCodes = [500, 550])]
    [HttpGet("departments")]
    public async Task<IActionResult> GetDepartments(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarCatalogoAsync(CatalogoNominaTipo.Departamentos, cancellationToken));

    [RequireAccess(501, Capability.Crear)]
    [HttpPost("departments")]
    public async Task<IActionResult> CreateDepartment([FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.CrearCatalogoAsync(CatalogoNominaTipo.Departamentos, command, cancellationToken), item => item);

    [RequireAccess(501, Capability.Modificar)]
    [HttpPut("departments/{codigo:int}")]
    public async Task<IActionResult> UpdateDepartment(int codigo, [FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ActualizarCatalogoAsync(CatalogoNominaTipo.Departamentos, codigo, command, cancellationToken), item => item);

    [RequireAccess(503, Capability.Consultar, AlternativeCodes = [526, 576])]
    [HttpGet("loan-types")]
    public async Task<IActionResult> GetLoanTypes(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarCatalogoAsync(CatalogoNominaTipo.TiposPrestamo, cancellationToken));

    [RequireAccess(503, Capability.Crear)]
    [HttpPost("loan-types")]
    public async Task<IActionResult> CreateLoanType([FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.CrearCatalogoAsync(CatalogoNominaTipo.TiposPrestamo, command, cancellationToken), item => item);

    [RequireAccess(503, Capability.Modificar)]
    [HttpPut("loan-types/{codigo:int}")]
    public async Task<IActionResult> UpdateLoanType(int codigo, [FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ActualizarCatalogoAsync(CatalogoNominaTipo.TiposPrestamo, codigo, command, cancellationToken), item => item);

    [RequireAccess(504, Capability.Consultar, AlternativeCodes = [500, 525, 550])]
    [HttpGet("payroll-types")]
    public async Task<IActionResult> GetPayrollTypes(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarCatalogoAsync(CatalogoNominaTipo.TiposNomina, cancellationToken));

    [RequireAccess(504, Capability.Crear)]
    [HttpPost("payroll-types")]
    public async Task<IActionResult> CreatePayrollType([FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.CrearCatalogoAsync(CatalogoNominaTipo.TiposNomina, command, cancellationToken), item => item);

    [RequireAccess(504, Capability.Modificar)]
    [HttpPut("payroll-types/{codigo:int}")]
    public async Task<IActionResult> UpdatePayrollType(int codigo, [FromBody] CatalogoNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ActualizarCatalogoAsync(CatalogoNominaTipo.TiposNomina, codigo, command, cancellationToken), item => item);

    // ---------------------------------------------------------------- 502 Horarios

    [RequireAccess(502, Capability.Consultar, AlternativeCodes = [500])]
    [HttpGet("schedules")]
    public async Task<IActionResult> GetSchedules(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarHorariosAsync(cancellationToken));

    [RequireAccess(502, Capability.Crear)]
    [HttpPost("schedules")]
    public async Task<IActionResult> CreateSchedule([FromBody] HorarioNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.CrearHorarioAsync(command, cancellationToken), item => item);

    [RequireAccess(502, Capability.Modificar)]
    [HttpPut("schedules/{codigo:int}")]
    public async Task<IActionResult> UpdateSchedule(int codigo, [FromBody] HorarioNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ActualizarHorarioAsync(codigo, command, cancellationToken), item => item);

    // ---------------------------------------------------------------- 505 Ingresos / deducciones

    [RequireAccess(505, Capability.Consultar, AlternativeCodes = [500, 525, 527, 528, 551, 575])]
    [HttpGet("income-deduction-types")]
    public async Task<IActionResult> GetIncomeDeductionTypes(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarTiposAsync(cancellationToken));

    [RequireAccess(505, Capability.Crear)]
    [HttpPost("income-deduction-types")]
    public async Task<IActionResult> CreateIncomeDeductionType([FromBody] TipoIngresoDeduccionCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.CrearTipoAsync(command, cancellationToken), item => item);

    [RequireAccess(505, Capability.Modificar)]
    [HttpPut("income-deduction-types/{codigo:int}")]
    public async Task<IActionResult> UpdateIncomeDeductionType(int codigo, [FromBody] TipoIngresoDeduccionCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ActualizarTipoAsync(codigo, command, cancellationToken), item => item);

    // ---------------------------------------------------------------- 529 Tabla de retención ISR

    [RequireAccess(529, Capability.Consultar)]
    [HttpGet("isr-table")]
    public async Task<IActionResult> GetIsrTable(CancellationToken cancellationToken) =>
        Ok(await catalogos.ListarIsrAsync(cancellationToken));

    [RequireAccess(529, Capability.Modificar)]
    [HttpPut("isr-table")]
    public async Task<IActionResult> ReplaceIsrTable([FromBody] TablaIsrCommand command, CancellationToken cancellationToken) =>
        Respond(await catalogos.ReemplazarIsrAsync(command, cancellationToken), tramos => tramos);

    // ---------------------------------------------------------------- 526 / 576 Préstamos

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [526, 551])]
    [HttpGet("loans")]
    public async Task<IActionResult> GetLoans(
        [FromQuery] int? codigoEmpleado, [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
        [FromQuery] bool incluirAnulados = false, [FromQuery] bool soloConBalance = false, CancellationToken cancellationToken = default) =>
        Ok(await prestamos.ListarAsync(codigoEmpleado, desde, hasta, incluirAnulados, soloConBalance, cancellationToken));

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [526, 551])]
    [HttpGet("loans/balances")]
    public async Task<IActionResult> GetLoanBalances([FromQuery] DateTime? aLaFecha, [FromQuery] int? codigoEmpleado, CancellationToken cancellationToken) =>
        Ok(await prestamos.BalancesAsync(aLaFecha, codigoEmpleado, cancellationToken));

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [551])]
    [HttpGet("loans/payments")]
    public async Task<IActionResult> GetLoanPayments([FromQuery] int? codigoEmpleado, [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, CancellationToken cancellationToken) =>
        Ok(await prestamos.CobrosAsync(codigoEmpleado, desde, hasta, cancellationToken));

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [551])]
    [HttpGet("loans/payments/{numero:int}")]
    public async Task<IActionResult> GetLoanPaymentDetail(int numero, CancellationToken cancellationToken) =>
        Ok(await prestamos.CobroDetalleAsync(numero, cancellationToken));

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [551])]
    [HttpGet("loans/statement/{codigoEmpleado:int}")]
    public async Task<IActionResult> GetLoanStatement(int codigoEmpleado, [FromQuery] DateTime desde, [FromQuery] DateTime hasta, CancellationToken cancellationToken)
    {
        if (desde > hasta) return NominaErrors.PeriodoInvalido.ToProblemResult(HttpContext);
        var estado = await prestamos.EstadoAsync(codigoEmpleado, desde, hasta, cancellationToken);
        return estado is null
            ? NominaErrors.RegistroNoEncontrado("el empleado", codigoEmpleado.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToProblemResult(HttpContext)
            : Ok(estado);
    }

    [RequireAccess(576, Capability.Consultar, AlternativeCodes = [526, 551])]
    [HttpGet("loans/{numero}")]
    public async Task<IActionResult> GetLoan(string numero, CancellationToken cancellationToken)
    {
        var prestamo = await prestamos.ObtenerAsync(numero, cancellationToken);
        return prestamo is null ? NominaErrors.RegistroNoEncontrado("el préstamo", numero).ToProblemResult(HttpContext) : Ok(prestamo);
    }

    [RequireAccess(526, Capability.Crear)]
    [HttpPost("loans")]
    public async Task<IActionResult> CreateLoan([FromBody] PrestamoCommand command, CancellationToken cancellationToken) =>
        Respond(await prestamos.CrearAsync(command, cancellationToken), numero => new { numero });

    [RequireAccess(526, Capability.Modificar)]
    [HttpPut("loans/{numero}")]
    public async Task<IActionResult> UpdateLoan(string numero, [FromBody] PrestamoCommand command, CancellationToken cancellationToken) =>
        Respond(await prestamos.ActualizarAsync(numero, command, cancellationToken), valor => new { numero = valor });

    // ---------------------------------------------------------------- 527 / 575 Ingresos y deducciones variables

    [RequireAccess(575, Capability.Consultar, AlternativeCodes = [527])]
    [HttpGet("records")]
    public async Task<IActionResult> GetRecords(
        [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int? codigoTipo,
        [FromQuery] bool incluirAnulados = false, CancellationToken cancellationToken = default) =>
        Ok(await registros.ListarAsync(desde, hasta, codigoTipo, incluirAnulados, cancellationToken));

    [RequireAccess(575, Capability.Consultar, AlternativeCodes = [527])]
    [HttpGet("records/{numero:int}")]
    public async Task<IActionResult> GetRecord(int numero, CancellationToken cancellationToken)
    {
        var registro = await registros.ObtenerAsync(numero, cancellationToken);
        return registro is null
            ? NominaErrors.RegistroNoEncontrado("el registro", numero.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToProblemResult(HttpContext)
            : Ok(registro);
    }

    [RequireAccess(527, Capability.Crear)]
    [HttpPost("records")]
    public async Task<IActionResult> CreateRecord([FromBody] RegistroVariableCommand command, CancellationToken cancellationToken) =>
        Respond(await registros.CrearAsync(command, cancellationToken), numero => new { numero });

    [RequireAccess(527, Capability.Modificar)]
    [HttpPut("records/{numero:int}")]
    public async Task<IActionResult> UpdateRecord(int numero, [FromBody] RegistroVariableCommand command, CancellationToken cancellationToken) =>
        Respond(await registros.ActualizarAsync(numero, command, cancellationToken), valor => new { numero = valor });

    // ---------------------------------------------------------------- 525 Crear nómina / 528 Cierre

    [RequireAccess(525, Capability.Consultar)]
    [HttpPost("runs/calculate")]
    public async Task<IActionResult> Calculate([FromBody] CalcularNominaRequest request, CancellationToken cancellationToken) =>
        Respond(await procesos.CalcularAsync(request, cancellationToken), calculo => calculo);

    [RequireAccess(525, Capability.Consultar, AlternativeCodes = [528, 551])]
    [HttpGet("runs")]
    public async Task<IActionResult> GetRuns([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, CancellationToken cancellationToken) =>
        Ok(await nominas.ListarAsync(desde, hasta, cancellationToken));

    [RequireAccess(525, Capability.Consultar, AlternativeCodes = [528, 551])]
    [HttpGet("runs/{numero:int}")]
    public async Task<IActionResult> GetRun(int numero, CancellationToken cancellationToken)
    {
        var nomina = await nominas.ObtenerAsync(numero, cancellationToken);
        return nomina is null ? NominaErrors.NoEncontrada(numero).ToProblemResult(HttpContext) : Ok(nomina);
    }

    [RequireAccess(525, Capability.Crear)]
    [HttpPost("runs")]
    public async Task<IActionResult> CreateRun([FromBody] CalcularNominaRequest request, CancellationToken cancellationToken) =>
        Respond(await procesos.GuardarAsync(null, request, cancellationToken), numero => new { numero });

    [RequireAccess(525, Capability.Modificar)]
    [HttpPut("runs/{numero:int}")]
    public async Task<IActionResult> UpdateRun(int numero, [FromBody] CalcularNominaRequest request, CancellationToken cancellationToken) =>
        Respond(await procesos.GuardarAsync(numero, request, cancellationToken), valor => new { numero = valor });

    [RequireAccess(528, Capability.Consultar, AlternativeCodes = [505])]
    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts(CancellationToken cancellationToken) =>
        Ok(await nominas.ListarCuentasAsync(cancellationToken));

    [RequireAccess(528, Capability.Consultar)]
    [HttpGet("runs/{numero:int}/closing-preview")]
    public async Task<IActionResult> GetClosingPreview(int numero, [FromQuery] string? cuentaPago, CancellationToken cancellationToken) =>
        Respond(await procesos.PrevisualizarCierreAsync(numero, cuentaPago, cancellationToken), preview => preview);

    [RequireAccess(528, Capability.Crear)]
    [HttpPost("runs/{numero:int}/close")]
    public async Task<IActionResult> Close(int numero, [FromBody] CerrarNominaCommand command, CancellationToken cancellationToken) =>
        Respond(await procesos.CerrarAsync(numero, command, cancellationToken), resultado => resultado);

    // ---------------------------------------------------------------- 550 / 551 Reportes

    [RequireAccess(550, Capability.Imprimir)]
    [HttpGet("reports/employees")]
    public async Task<IActionResult> EmployeesReport(
        [FromQuery] int? nulo, [FromQuery] int? departamento, [FromQuery] int? tipoNomina, [FromQuery] int? mesNacimiento,
        CancellationToken cancellationToken) =>
        mesNacimiento is < 1 or > 12
            ? NominaErrors.Validacion("El mes debe estar entre 1 y 12.").ToProblemResult(HttpContext)
            : Ok(await empleados.ReporteAsync(nulo, departamento, tipoNomina, mesNacimiento, cancellationToken));

    [RequireAccess(551, Capability.Imprimir)]
    [HttpGet("reports/payroll-history")]
    public async Task<IActionResult> PayrollHistoryReport(
        [FromQuery] int? codigoEmpleado, [FromQuery] DateTime desde, [FromQuery] DateTime hasta, CancellationToken cancellationToken) =>
        desde > hasta
            ? NominaErrors.PeriodoInvalido.ToProblemResult(HttpContext)
            : Ok(await nominas.HistorialAsync(codigoEmpleado, desde, hasta, cancellationToken));

    private IActionResult Respond<T>(Result<T> result, Func<T, object> map) =>
        result.IsSuccess ? Ok(map(result.Value!)) : result.Error.ToProblemResult(HttpContext);
}
