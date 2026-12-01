using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Modules.Nomina;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>
/// XML que esperan los procedimientos legacy de nómina. Cada nodo corresponde a un
/// T.Item.query('Nodo') leído en la definición del procedimiento (ver specs/migration/nomina-spec.md).
/// </summary>
internal static class NominaXml
{
    public const string Insertar = "INSERTAR";
    public const string Modificar = "MODIFICAR";

    /// <summary>dbo.pa_nom_nomina(@cDetalle_xml): Encabezado + Detalle (por empleado) + Desglose (por tipo).</summary>
    public static XElement Nomina(int? numero, NominaCalculada nomina, string nota)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        var encabezado = new XElement("Encabezado",
            new XElement("Numnom", numero ?? 0),
            new XElement("Proceso", numero is null ? Insertar : Modificar),
            new XElement("Fecini", Fecha(nomina.FechaInicial)),
            new XElement("Fecfin", Fecha(nomina.FechaFinal)),
            new XElement("Totnom", Monto(nomina.Total)),
            new XElement("Canemp", nomina.Empleados.Count),
            new XElement("Codtra", string.Empty),
            new XElement("Estnom", 0),
            new XElement("Descot", 0),
            new XElement("Tipnom", nomina.TipoNomina),
            new XElement("Notnom", Recortar(nota, 200)),
            // La nómina legacy 1 guardó "0" en ambos campos; se conserva por paridad.
            new XElement("Titingdeducibles", "0"),
            new XElement("Codingdeducibles", "0"),
            new XElement("Nomreg", 0));

        foreach (var empleado in nomina.Empleados)
        {
            encabezado.Add(new XElement("Detalle",
                new XElement("Codemp", empleado.CodigoEmpleado),
                new XElement("Monnom", Monto(empleado.Neto)),
                new XElement("Numche", 0),
                new XElement("Numreg", 0)));
        }

        foreach (var empleado in nomina.Empleados)
        {
            foreach (var linea in empleado.Desglose)
            {
                encabezado.Add(new XElement("Desglose",
                    new XElement("Codemp", empleado.CodigoEmpleado),
                    new XElement("Codtip", linea.CodigoTipo),
                    new XElement("Valor", Monto(linea.Valor))));
            }
        }

        return encabezado;
    }

    /// <summary>
    /// dbo.pa_nom_nomina_cierre(@cDetalle_xml): Numnom, Fecfin, Notnom, Forpag; el mismo XML pasa a
    /// pa_nom_nomina_actualiza_balance_prestamos, que lee Codusu, Codtra y Detalle(Codemp, Monto).
    /// </summary>
    public static XElement Cierre(NominaResumen nomina, int formaPago, int codigoUsuario, IReadOnlyList<PrestamoDescontado> prestamos)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        ArgumentNullException.ThrowIfNull(prestamos);
        var encabezado = new XElement("Encabezado",
            new XElement("Numnom", nomina.Numero),
            new XElement("Fecfin", Fecha(nomina.FechaFinal)),
            new XElement("Notnom", Recortar(string.IsNullOrWhiteSpace(nomina.Nota) ? $"NOMINA {nomina.Numero}" : nomina.Nota, 100)),
            new XElement("Forpag", formaPago),
            new XElement("Codusu", codigoUsuario),
            // Defecto heredado: actualiza_balance_prestamos toma Codtra de este XML (no el número de entrada
            // devuelto por pa_con_registros), por lo que los cobros quedan con codtra vacío.
            new XElement("Codtra", string.Empty));

        foreach (var prestamo in prestamos)
        {
            encabezado.Add(new XElement("Detalle",
                new XElement("Codemp", prestamo.CodigoEmpleado),
                new XElement("Monto", Monto(prestamo.Monto))));
        }

        return encabezado;
    }

    /// <summary>
    /// @Contabilidad_xml para pa_nom_nomina_cierre / pa_nom_prestamos_empleados → pa_con_registros.
    /// Sin líneas se envía Codtip vacío: el procedimiento omite la entrada contable.
    /// </summary>
    public static XElement Contabilidad(IReadOnlyList<AsientoNominaLinea>? lineas, int codigoUsuario)
    {
        if (lineas is null || lineas.Count == 0)
        {
            return new XElement("Encabezado", new XElement("Codtip", string.Empty), new XElement("Numreg", string.Empty));
        }

        var encabezado = new XElement("Encabezado",
            new XElement("Codtip", NominaContabilidad.TipoEntrada),
            new XElement("Codusu", codigoUsuario),
            new XElement("Retorno", 1),
            new XElement("Totdeb", Monto(lineas.Sum(linea => linea.Debito))),
            new XElement("Totcre", Monto(lineas.Sum(linea => linea.Credito))));
        foreach (var linea in lineas)
        {
            encabezado.Add(new XElement("Detalle",
                new XElement("Codcue", linea.Cuenta),
                new XElement("Mondeb", Monto(linea.Debito)),
                new XElement("Moncre", Monto(linea.Credito)),
                new XElement("Orden", linea.Orden)));
        }

        return encabezado;
    }

    /// <summary>dbo.pa_nom_prestamos_empleados(@cDetalle_xml): Encabezado sin detalle.</summary>
    public static XElement Prestamo(string? numero, PrestamoCommand command, string nombreEmpleado, decimal balance, string transaccion)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new XElement("Encabezado",
            new XElement("Numpre", numero ?? string.Empty),
            new XElement("Proceso", numero is null ? Insertar : Modificar),
            new XElement("Nomemp", Recortar(nombreEmpleado, 100)),
            new XElement("Notpre", Recortar(command.Nota, 70)),
            new XElement("Fecpre", Fecha(command.Fecha)),
            new XElement("Codemp", command.CodigoEmpleado),
            new XElement("Codusu", command.Codusu),
            new XElement("Totpre", Monto(command.Total)),
            new XElement("Balpre", Monto(balance)),
            new XElement("Moncuo", Monto(command.Cuota)),
            new XElement("Codtra", Recortar(transaccion, 10)),
            new XElement("Codtip", command.Tipo));
    }

    /// <summary>dbo.pa_nom_registros(@cDetalle_xml): Encabezado + Detalle (Codemp, Canreg, Monreg, Ordreg).</summary>
    public static XElement Registro(int? numero, RegistroVariableCommand command, decimal total)
    {
        ArgumentNullException.ThrowIfNull(command);
        var encabezado = new XElement("Encabezado",
            new XElement("Numreg", numero ?? 0),
            new XElement("Proceso", numero is null ? Insertar : Modificar),
            new XElement("Fecreg", Fecha(command.Fecha)),
            new XElement("Codtip", command.CodigoTipo),
            new XElement("Totreg", Monto(total)),
            new XElement("Canemp", command.Lineas.Count));
        var orden = 0;
        foreach (var linea in command.Lineas)
        {
            encabezado.Add(new XElement("Detalle",
                new XElement("Codemp", linea.CodigoEmpleado),
                new XElement("Canreg", Monto(linea.Cantidad)),
                new XElement("Monreg", Monto(linea.Monto)),
                new XElement("Ordreg", ++orden)));
        }

        return encabezado;
    }

    private static string Fecha(DateTime fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Recortar(string? valor, int maximo)
    {
        var texto = (valor ?? string.Empty).Trim();
        return texto.Length <= maximo ? texto : texto[..maximo];
    }
}
