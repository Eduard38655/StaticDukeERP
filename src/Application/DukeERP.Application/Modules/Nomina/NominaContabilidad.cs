using System.Globalization;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>
/// Reconstrucción (inferida) del Contabilidad_xml que el cliente FoxPro enviaba a pa_nom_nomina_cierre:
/// cada tipo de ingreso (funtip 1) se debita a nomdbftipodebcre.codcue, cada deducción (funtip 2) se acredita
/// a su codcue y el neto pagado se acredita a la cuenta de pago elegida (caja/banco). Tipo de entrada 'NO'.
/// </summary>
public static class NominaContabilidad
{
    public const string TipoEntrada = "NO";

    public static (IReadOnlyList<AsientoNominaLinea> Lineas, IReadOnlyList<string> Faltantes) ConstruirAsiento(
        NominaDetalle nomina,
        IReadOnlyList<TipoIngresoDeduccion> tipos,
        string? cuentaPago,
        IReadOnlySet<string> cuentasValidas)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        ArgumentNullException.ThrowIfNull(tipos);
        ArgumentNullException.ThrowIfNull(cuentasValidas);

        var porCodigo = tipos.ToDictionary(tipo => tipo.Codigo);
        var faltantes = new List<string>();
        var lineas = new List<AsientoNominaLinea>();
        var totales = nomina.Empleados
            .SelectMany(empleado => empleado.Desglose)
            .GroupBy(linea => linea.CodigoTipo)
            .Select(grupo => (Codigo: grupo.Key, Funcion: grupo.First().Funcion, Descripcion: grupo.First().Descripcion,
                Total: grupo.Sum(linea => linea.Valor)))
            .Where(total => total.Total != 0)
            .OrderBy(total => total.Funcion)
            .ThenBy(total => total.Codigo)
            .ToList();

        foreach (var total in totales)
        {
            var cuenta = porCodigo.TryGetValue(total.Codigo, out var tipo) ? tipo.CuentaContable.Trim() : string.Empty;
            if (cuenta.Length == 0)
            {
                faltantes.Add($"el tipo {total.Codigo} {total.Descripcion.Trim()} no tiene cuenta contable (505)");
            }
            else if (!cuentasValidas.Contains(cuenta))
            {
                faltantes.Add($"la cuenta {cuenta} del tipo {total.Codigo} no existe o está anulada en el catálogo");
            }

            var esIngreso = total.Funcion == NominaCalculator.FuncionIngreso;
            lineas.Add(new AsientoNominaLinea(cuenta, total.Descripcion.Trim(),
                esIngreso ? total.Total : 0m, esIngreso ? 0m : total.Total, lineas.Count + 1));
        }

        var pago = (cuentaPago ?? string.Empty).Trim();
        if (pago.Length == 0)
        {
            faltantes.Add("seleccione la cuenta de pago (caja o banco)");
        }
        else if (!cuentasValidas.Contains(pago))
        {
            faltantes.Add($"la cuenta de pago {pago} no existe o está anulada en el catálogo");
        }

        var neto = nomina.Empleados.Sum(empleado => empleado.Neto);
        lineas.Add(new AsientoNominaLinea(pago, "NETO PAGADO NOMINA", 0m, neto, lineas.Count + 1));

        var debitos = lineas.Sum(linea => linea.Debito);
        var creditos = lineas.Sum(linea => linea.Credito);
        if (debitos != creditos)
        {
            faltantes.Add($"el asiento no cuadra (débitos {debitos.ToString("0.00", CultureInfo.InvariantCulture)} / créditos {creditos.ToString("0.00", CultureInfo.InvariantCulture)})");
        }

        return (lineas, faltantes);
    }

    /// <summary>Monto descontado por préstamos (codtip 2) por empleado: alimenta el Detalle del XML de cierre.</summary>
    public static IReadOnlyList<PrestamoDescontado> PrestamosDescontados(NominaDetalle nomina)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        return nomina.Empleados
            .Select(empleado => new PrestamoDescontado(empleado.CodigoEmpleado, empleado.Nombre,
                empleado.Desglose.Where(linea => linea.CodigoTipo == NominaCalculator.TipoPrestamo).Sum(linea => linea.Valor)))
            .Where(prestamo => prestamo.Monto > 0)
            .ToList();
    }
}
