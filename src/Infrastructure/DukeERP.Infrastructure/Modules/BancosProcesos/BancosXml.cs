using System.Xml.Linq;
using DukeERP.Application.Modules.BancosProcesos;
using DukeERP.Infrastructure.Modules.CxpProcesos;

namespace DukeERP.Infrastructure.Modules.BancosProcesos;

/// <summary>XML de pa_ban_registros y pa_ban_conciliacion (nodos leídos con T.Item.query).</summary>
public static class BancosXml
{
    public static XElement Movimiento(MovimientoBancarioInput input, string proceso, int funcionTipo, int usuario, string tipoEntrada)
    {
        var (debito, credito) = BancosProcesosRules.Importes(funcionTipo, input.Monto);
        return new XElement(
            "Encabezado",
            new XElement("Proceso", proceso),
            new XElement("Fecreg", CxpProcesosXml.Date(input.Fecha)),
            new XElement("Codcue", input.Cuenta),
            new XElement("Codtip", input.Tipo),
            new XElement("Desreg", CxpProcesosXml.Cut(input.Descripcion, 150)),
            new XElement("Notre1", CxpProcesosXml.Cut(input.Nota1, 500)),
            new XElement("Notre2", CxpProcesosXml.Cut(input.Nota2, 500)),
            new XElement("Notre3", CxpProcesosXml.Cut(input.Nota3, 500)),
            new XElement("Ncfreg", CxpProcesosXml.Cut(input.Ncf, 19).ToUpperInvariant()),
            new XElement("Ncfmod", CxpProcesosXml.Cut(input.NcfModificado, 19).ToUpperInvariant()),
            new XElement("Numsol", CxpProcesosXml.Cut(input.NumeroSolicitud, 10)),
            new XElement("Totdeb", CxpProcesosXml.Money(debito)),
            new XElement("Totcre", CxpProcesosXml.Money(credito)),
            new XElement("Numche", 0),
            new XElement("Retorno", 1),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Tasa", CxpProcesosXml.Money(input.Tasa)),
            new XElement("Impche", input.Tipo == BancosProcesosRules.TipoCheque ? 1 : 0),
            new XElement("Nulo", 0),
            new XElement("Feccan", "1900-01-01"),
            new XElement("Notcan", string.Empty),
            new XElement("Usucan", 0),
            new XElement("Estreg", "T"),
            new XElement("Marcar", 0),
            new XElement("Regini", 0),
            new XElement("Codusu", usuario),
            new XElement("Totretisr", CxpProcesosXml.Money(input.RetencionIsr)),
            new XElement("Totretitb", CxpProcesosXml.Money(input.RetencionItbis)),
            new XElement("Cheend", input.ChequeEndosado ? 1 : 0),
            new XElement("Totcap", CxpProcesosXml.Money(input.Capital)),
            new XElement("Totint", CxpProcesosXml.Money(input.Interes)),
            new XElement("Tipent", CxpProcesosXml.Cut(tipoEntrada, 2)),
            new XElement("Totcom", CxpProcesosXml.Money(input.Comision)),
            new XElement("Codsup", input.Suplidor));
    }

    public static XElement Conciliacion(
        ConciliacionInput input,
        ConciliacionPreparada preparada,
        decimal balanceConciliado,
        decimal balanceTransito,
        int usuario,
        DateTime ahora)
    {
        var marcados = input.Lineas.Where(l => l.Conciliado).Select(l => l.Registro).ToHashSet();
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Feccon", CxpProcesosXml.Date(input.Fecha)),
            new XElement("Codcue", input.Cuenta),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Totcon", CxpProcesosXml.Money(balanceConciliado)),
            new XElement("Balant", CxpProcesosXml.Money(preparada.BalanceAnterior)),
            new XElement("Fecant", CxpProcesosXml.Date(preparada.FechaAnterior ?? new DateTime(1900, 1, 1))),
            new XElement("Fecha_registro", ahora.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
            new XElement("Balance_transito", CxpProcesosXml.Money(balanceTransito)),
            new XElement("Balance_libro", CxpProcesosXml.Money(preparada.BalanceLibro)));

        foreach (var movimiento in preparada.Movimientos)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numreg", movimiento.Registro),
                new XElement("Mondeb", CxpProcesosXml.Money(movimiento.Debito)),
                new XElement("Moncre", CxpProcesosXml.Money(movimiento.Credito)),
                new XElement("Estreg", marcados.Contains(movimiento.Registro) ? "C" : "T"),
                new XElement("Codtip", movimiento.Tipo),
                new XElement("Desreg", CxpProcesosXml.Cut(movimiento.Descripcion, 70)),
                new XElement("Numche", movimiento.NumeroCheque.ToString("0", System.Globalization.CultureInfo.InvariantCulture)),
                new XElement("Nulo", 0)));
        }

        return encabezado;
    }
}
