using System.Globalization;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>Empleado elegible con los datos que el cálculo necesita (nomdbfempleados + saldo de nomdbfprestamos).</summary>
public sealed record EmpleadoParaNomina(
    int Codigo,
    string Nombre,
    string Cedula,
    string Cargo,
    string Departamento,
    string CuentaBanco,
    decimal Sueldo,
    int TipoPago,
    int SinAfp,
    int SinArs,
    int SinIsr,
    decimal CuotaPrestamo,
    decimal BalancePrestamos);

/// <summary>Valor de un tipo de ingreso/deducción para un empleado (fijos o variables del período).</summary>
public sealed record ValorEmpleadoTipo(int CodigoEmpleado, int CodigoTipo, decimal Valor);

public sealed record DatosCalculoNomina(
    IReadOnlyList<EmpleadoParaNomina> Empleados,
    IReadOnlyList<TipoIngresoDeduccion> Tipos,
    IReadOnlyList<ValorEmpleadoTipo> Fijos,
    IReadOnlyList<ValorEmpleadoTipo> Variables);

/// <summary>
/// Cálculo de nómina que en legacy hacía el cliente FoxPro (pa_nom_nomina solo persiste).
/// Reglas reconstruidas de la nómina 1 (27 empleados quincenales) y nomdbftipodebcre; ver
/// specs/migration/nomina-spec.md. Servicio puro: sin acceso a datos.
/// </summary>
public static class NominaCalculator
{
    public const int TipoSueldo = 1;
    public const int TipoPrestamo = 2;
    public const int TipoAfp = 3;
    public const int TipoSfs = 4;
    public const int TipoIsr = 5;
    public const int FuncionIngreso = 1;
    public const int FuncionDeduccion = 2;

    /// <summary>
    /// Sueldo del período = sueemp / divisor. tippag 2 (quincenal) = sueemp/2: confirmado con la nómina 1.
    /// tippag 1 (mensual) y 3 (semanal, sueemp·12/52) son inferidos: no hay nóminas guardadas con ellos.
    /// </summary>
    public static decimal SueldoPeriodo(decimal sueldoMensual, int tipoPago) => tipoPago switch
    {
        1 => Redondear(sueldoMensual),
        2 => Redondear(sueldoMensual / 2m),
        3 => Redondear(sueldoMensual * 12m / 52m),
        _ => 0m,
    };

    public static bool TipoPagoValido(int tipoPago) => tipoPago is >= 1 and <= 3;

    /// <summary>FoxPro ROUND redondea los medios alejándose de cero.</summary>
    public static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static Result<NominaCalculada> Calcular(CalcularNominaRequest request, DatosCalculoNomina datos)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(datos);

        if (request.FechaInicial.Date > request.FechaFinal.Date)
        {
            return Result<NominaCalculada>.Failure(NominaErrors.PeriodoInvalido);
        }

        if (!TipoPagoValido(request.TipoPago))
        {
            return Result<NominaCalculada>.Failure(NominaErrors.TipoPagoInvalido);
        }

        var tipos = datos.Tipos.ToDictionary(tipo => tipo.Codigo);
        var excluidos = request.EmpleadosExcluidos.ToHashSet();
        var empleados = datos.Empleados
            .Where(empleado => !excluidos.Contains(empleado.Codigo))
            .OrderBy(empleado => empleado.Codigo)
            .ToList();
        if (empleados.Count == 0)
        {
            return Result<NominaCalculada>.Failure(NominaErrors.SinEmpleados);
        }

        var codigosEmpleados = empleados.Select(empleado => empleado.Codigo).ToHashSet();
        var ajustes = new Dictionary<(int Empleado, int Tipo), decimal>();
        foreach (var ajuste in request.Ajustes)
        {
            if (!codigosEmpleados.Contains(ajuste.CodigoEmpleado))
            {
                return Result<NominaCalculada>.Failure(NominaErrors.AjusteEmpleadoInvalido(ajuste.CodigoEmpleado));
            }

            if (!tipos.TryGetValue(ajuste.CodigoTipo, out var tipoAjuste) || tipoAjuste.Nulo != 0)
            {
                return Result<NominaCalculada>.Failure(NominaErrors.AjusteTipoInvalido(ajuste.CodigoTipo));
            }

            if (ajuste.Valor < 0)
            {
                return Result<NominaCalculada>.Failure(NominaErrors.AjusteNegativo);
            }

            ajustes[(ajuste.CodigoEmpleado, ajuste.CodigoTipo)] = Redondear(ajuste.Valor);
        }

        var otros = datos.Fijos.Concat(datos.Variables)
            .Where(valor => codigosEmpleados.Contains(valor.CodigoEmpleado) && tipos.ContainsKey(valor.CodigoTipo))
            .GroupBy(valor => (valor.CodigoEmpleado, valor.CodigoTipo))
            .ToDictionary(grupo => grupo.Key, grupo => Redondear(grupo.Sum(valor => valor.Valor)));

        var advertencias = new List<string>();
        if (request.TipoPago != 2)
        {
            advertencias.Add("La regla de sueldo para este tipo de pago es inferida (solo la quincenal está confirmada): revise los sueldos antes de guardar.");
        }

        var resultado = new List<NominaEmpleado>(empleados.Count);
        var negativos = new List<string>();
        foreach (var empleado in empleados)
        {
            var valores = new SortedDictionary<int, decimal>();
            void Sumar(int tipo, decimal valor)
            {
                if (!tipos.ContainsKey(tipo)) return;
                valores[tipo] = valores.TryGetValue(tipo, out var actual) ? actual + valor : valor;
            }

            Sumar(TipoSueldo, SueldoPeriodo(empleado.Sueldo, request.TipoPago));
            foreach (var ((codigoEmpleado, codigoTipo), valor) in otros)
            {
                if (codigoEmpleado == empleado.Codigo) Sumar(codigoTipo, valor);
            }

            // Ajustes manuales reemplazan el valor calculado (incluido el ISR digitable, codtip 5).
            foreach (var ((codigoEmpleado, codigoTipo), valor) in ajustes)
            {
                if (codigoEmpleado == empleado.Codigo && codigoTipo is not TipoAfp and not TipoSfs and not TipoPrestamo)
                {
                    valores[codigoTipo] = valor;
                }
            }

            var sueldo = valores.GetValueOrDefault(TipoSueldo);
            var afp = Retencion(empleado.SinAfp, TipoAfp, sueldo, tipos);
            var sfs = Retencion(empleado.SinArs, TipoSfs, sueldo, tipos);
            if (afp is not null) valores[TipoAfp] = afp.Value;
            if (sfs is not null) valores[TipoSfs] = sfs.Value;

            if (request.DescontarPrestamos && tipos.ContainsKey(TipoPrestamo) &&
                empleado.BalancePrestamos > 0 && empleado.CuotaPrestamo > 0)
            {
                valores[TipoPrestamo] = Redondear(Math.Min(empleado.CuotaPrestamo, empleado.BalancePrestamos));
            }

            foreach (var tipoFijo in new[] { TipoAfp, TipoSfs, TipoPrestamo })
            {
                if (!ajustes.TryGetValue((empleado.Codigo, tipoFijo), out var valorAjuste)) continue;
                var exento = tipoFijo == TipoAfp ? empleado.SinAfp == 1 : tipoFijo == TipoSfs && empleado.SinArs == 1;
                if (exento && valorAjuste > 0)
                {
                    return Result<NominaCalculada>.Failure(NominaErrors.AjusteEmpleadoExento(empleado.Codigo, tipoFijo));
                }

                if (tipoFijo == TipoPrestamo && valorAjuste > empleado.BalancePrestamos)
                {
                    return Result<NominaCalculada>.Failure(NominaErrors.PrestamoExcedeBalance(empleado.Codigo));
                }

                valores[tipoFijo] = valorAjuste;
            }

            if (empleado.SinIsr == 1 && valores.GetValueOrDefault(TipoIsr) > 0)
            {
                return Result<NominaCalculada>.Failure(NominaErrors.AjusteEmpleadoExento(empleado.Codigo, TipoIsr));
            }

            var desglose = valores
                .Where(par => par.Value != 0)
                .Select(par => new NominaDesglose(par.Key, tipos[par.Key].Descripcion, tipos[par.Key].Funcion, par.Value))
                .ToList();
            var ingresos = desglose.Where(linea => linea.Funcion == FuncionIngreso).Sum(linea => linea.Valor);
            var deducciones = desglose.Where(linea => linea.Funcion == FuncionDeduccion).Sum(linea => linea.Valor);
            var neto = ingresos - deducciones;
            if (neto < 0)
            {
                negativos.Add($"{empleado.Codigo} {empleado.Nombre.Trim()}");
            }

            if (empleado.Sueldo <= 0)
            {
                advertencias.Add($"El empleado {empleado.Codigo} no tiene sueldo registrado; se incluye con neto {neto.ToString("0.00", CultureInfo.InvariantCulture)}.");
            }

            resultado.Add(new NominaEmpleado(empleado.Codigo, empleado.Nombre.Trim(), empleado.Cedula.Trim(),
                empleado.Cargo.Trim(), empleado.Departamento.Trim(), empleado.CuentaBanco.Trim(),
                ingresos, deducciones, neto, desglose));
        }

        if (negativos.Count > 0)
        {
            return Result<NominaCalculada>.Failure(NominaErrors.NetoNegativo(negativos));
        }

        var total = resultado.Sum(linea => linea.Neto);
        if (total <= 0)
        {
            return Result<NominaCalculada>.Failure(NominaErrors.TotalInvalido);
        }

        return Result<NominaCalculada>.Success(new NominaCalculada(
            request.FechaInicial.Date,
            request.FechaFinal.Date,
            request.TipoPago,
            request.TipoNomina,
            total,
            resultado.Sum(linea => linea.Ingresos),
            resultado.Sum(linea => linea.Deducciones),
            resultado,
            advertencias));
    }

    /// <summary>AFP/SFS: base = sueldo del período (codtip 1), tope opcional, porcentaje = poremp (aporte del empleado).</summary>
    private static decimal? Retencion(int exento, int codigoTipo, decimal sueldo, Dictionary<int, TipoIngresoDeduccion> tipos)
    {
        if (!tipos.TryGetValue(codigoTipo, out var tipo) || tipo.Nulo != 0) return null;
        if (exento == 1 || sueldo <= 0 || tipo.PorcentajeEmpleado <= 0) return 0m;
        var baseCotizable = tipo.Tope > 0 ? Math.Min(sueldo, tipo.Tope) : sueldo;
        return Redondear(baseCotizable * tipo.PorcentajeEmpleado / 100m);
    }
}
