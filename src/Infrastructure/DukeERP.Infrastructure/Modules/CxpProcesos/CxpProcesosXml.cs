using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Modules.CxpProcesos;

namespace DukeERP.Infrastructure.Modules.CxpProcesos;

/// <summary>
/// Construye los XML que leen los procedimientos legacy de CxP con T.Item.query('Nodo'). Cada nodo que el
/// procedimiento lee debe existir: un nodo ausente llega NULL y revierte la transacción en columnas NOT NULL.
/// </summary>
public static class CxpProcesosXml
{
    public static string Money(decimal value) => CxpProcesosRules.Redondear(value).ToString("0.00", CultureInfo.InvariantCulture);

    public static string Date(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Cut(string? value, int length)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= length ? text : text[..length];
    }

    /// <summary>XML de contabilidad para pa_con_registros. Sin asiento: Codtip vacío (el proc omite la entrada).</summary>
    public static XElement Contabilidad(AsientoContableInput? asiento, int usuario, string proceso = "INSERTAR", string numeroEntrada = "")
    {
        var lineas = asiento?.Lineas ?? [];
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Numreg", numeroEntrada),
            new XElement("Codtip", asiento is null ? string.Empty : Cut(asiento.TipoEntrada, 2).ToUpperInvariant()),
            new XElement("Proceso", asiento is null ? string.Empty : proceso),
            new XElement("Codusu", usuario),
            new XElement("Retorno", 0),
            new XElement("Estreg", 0),
            new XElement("Notpag", string.Empty),
            new XElement("Totdeb", Money(lineas.Sum(l => l.Debito))),
            new XElement("Totcre", Money(lineas.Sum(l => l.Credito))));

        var orden = 1;
        foreach (var linea in lineas)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Codcue", Cut(linea.Cuenta, 25)),
                new XElement("Mondeb", Money(linea.Debito)),
                new XElement("Moncre", Money(linea.Credito)),
                new XElement("Orden", orden++)));
        }

        return encabezado;
    }

    /// <summary>XML de encabezado para pa_cxp_registros_facturas.</summary>
    public static XElement Registro(RegistroFacturaInput input, string numero, string proceso, string nombreSuplidor, int usuario)
    {
        var (total, itbis, exento) = CxpProcesosRules.TotalesRegistro(input);
        var vencimiento = input.Vencimiento == default ? input.Fecha : input.Vencimiento;
        var encabezado = new XElement(
            "Encabezado",
            // pa_cxp_registros_facturas valida "(Numreg = '') OR (Numreg IS NULL) AND MODIFICAR" sin paréntesis:
            // con Numreg vacío rechaza también INSERTAR. En INSERTAR el SP sobrescribe Numreg con la secuencia 40.
            new XElement("Numreg", string.IsNullOrWhiteSpace(numero) && proceso == "INSERTAR" ? "0" : numero),
            new XElement("Proceso", proceso),
            new XElement("Fecreg", Date(input.Fecha)),
            new XElement("Fecven", Date(vencimiento)),
            new XElement("Refreg", Cut(input.Referencia, 15)),
            new XElement("Nomsup", Cut(nombreSuplidor, 100)),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Codgas", input.TipoGasto),
            new XElement("Codcon", input.Concepto),
            // Al insertar un comprobante informal/exterior el NCF lo genera el procedimiento; al modificar se conserva el actual.
            new XElement("Ncfreg", proceso == "INSERTAR" && (input.NcfInformal || input.NcfPagoExterior) ? string.Empty : Cut(input.Ncf, 19).ToUpperInvariant()),
            new XElement("Tipo_ncf", Cut(input.TipoNcf, 2)),
            new XElement("Ncf_informal", input.NcfInformal ? 1 : 0),
            new XElement("Ncf_pago_exterior", input.NcfPagoExterior ? 1 : 0),
            new XElement("Ncfinf", input.NcfInformal ? 1 : 0),
            new XElement("Totreg", Money(total)),
            new XElement("Balreg", Money(total)),
            new XElement("Totitb", Money(itbis)),
            new XElement("Monexe", Money(exento)),
            new XElement("Totretisr", Money(input.RetencionIsr)),
            new XElement("Totretitb", Money(input.RetencionItbis)),
            new XElement("Codisr", 1),
            new XElement("Coditb", 1),
            new XElement("Codtipret", input.RetencionIsr > 0 ? input.TipoRetencion : 0),
            new XElement("Tipreg", 2),
            new XElement("Itbiscosto", input.ItbisAlCosto ? 1 : 0),
            new XElement("Itbis_proporcionalidad", input.ItbisProporcionalidad ? 1 : 0),
            new XElement("Notre1", Cut(input.Nota1, 75)),
            new XElement("Notre2", Cut(input.Nota2, 75)),
            new XElement("Notre3", Cut(input.Nota3, 75)));

        AddMontos(encabezado, "Servicio", input.Servicios);
        AddMontos(encabezado, "Bienes", input.Bienes);

        foreach (var compra in input.Compras.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            encabezado.Add(new XElement("DetalleCompra", new XElement("Numfac", Cut(compra, 10))));
        }

        return encabezado;
    }

    private static void AddMontos(XElement encabezado, string prefijo, MontosFiscalesInput montos)
    {
        encabezado.Add(
            new XElement($"{prefijo}_gravado", Money(montos.Gravado)),
            new XElement($"{prefijo}_exento", Money(montos.Exento)),
            new XElement($"{prefijo}_isc", Money(montos.Isc)),
            new XElement($"{prefijo}_otros", Money(montos.Otros)),
            new XElement($"{prefijo}_propina", Money(montos.Propina)),
            new XElement($"{prefijo}_itbis", Money(montos.Itbis)));
    }

    /// <summary>
    /// XML de banco para pa_ban_registros cuando un pago o egreso sale por cheque/transferencia.
    /// Con Codcue = 0 el procedimiento del documento omite el registro bancario.
    /// </summary>
    public static XElement BancoDocumento(
        MovimientoPagoInput? banco,
        DateTime fecha,
        decimal monto,
        int suplidor,
        int sucursal,
        decimal tasa,
        int usuario,
        string numeroSolicitud)
    {
        var tieneBanco = banco is not null && banco.Cuenta > 0 && monto > 0;
        return new XElement(
            "Encabezado",
            new XElement("Numreg", 0),
            new XElement("Proceso", tieneBanco ? "INSERTAR" : string.Empty),
            new XElement("Codcue", tieneBanco ? banco!.Cuenta : 0),
            new XElement("Codtip", tieneBanco ? banco!.TipoMovimiento : 0),
            new XElement("Fecreg", Date(fecha)),
            new XElement("Desreg", Cut(banco?.Beneficiario, 150)),
            new XElement("Notre1", Cut(banco?.Concepto, 500)),
            new XElement("Notre2", string.Empty),
            new XElement("Notre3", string.Empty),
            new XElement("Ncfreg", string.Empty),
            new XElement("Ncfmod", string.Empty),
            new XElement("Totdeb", "0.00"),
            new XElement("Totcre", Money(tieneBanco ? monto : 0)),
            new XElement("Numche", 0),
            new XElement("Numsol", Cut(numeroSolicitud, 10)),
            new XElement("Codtra", string.Empty),
            new XElement("Retorno", 0),
            new XElement("Sucursal", sucursal),
            new XElement("Tasa", Money(tasa)),
            new XElement("Impche", tieneBanco && banco!.TipoMovimiento == 1 ? 1 : 0),
            new XElement("Nulo", 0),
            new XElement("Feccan", "1900-01-01"),
            new XElement("Notcan", string.Empty),
            new XElement("Usucan", 0),
            new XElement("Estreg", "T"),
            new XElement("Marcar", 0),
            new XElement("Regini", 0),
            new XElement("Codusu", usuario),
            new XElement("Totretisr", "0.00"),
            new XElement("Totretitb", "0.00"),
            new XElement("Cheend", 0),
            new XElement("Totcap", "0.00"),
            new XElement("Totint", "0.00"),
            new XElement("Tipent", string.Empty),
            new XElement("Totcom", "0.00"),
            new XElement("Codsup", suplidor));
    }

    /// <summary>XML de detalle para pa_cxp_pagos.</summary>
    public static XElement Pago(PagoFacturasInput input, string nombreSuplidor, int usuario)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Fecpag", Date(input.Fecha)),
            new XElement("Nomsup", Cut(nombreSuplidor, 100)),
            new XElement("Numsol", Cut(input.NumeroSolicitud, 10)),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codusu", usuario),
            new XElement("Codtipret", input.TipoRetencion),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Totpag", Money(CxpProcesosRules.NetoPago(input.Facturas))),
            new XElement("Totdes", Money(input.Facturas.Sum(f => f.Descuento))),
            new XElement("Totretitb", Money(input.Facturas.Sum(f => f.RetencionItbis))),
            new XElement("Totretisr", Money(input.Facturas.Sum(f => f.RetencionIsr))),
            new XElement("Totefe", Money(input.Efectivo)),
            new XElement("Totche", Money(input.Cheque)),
            new XElement("Tottar", Money(input.Tarjeta)),
            new XElement("Tottra", Money(input.Transferencia)),
            new XElement("Numtar", 0),
            new XElement("Notpag", Cut(input.Nota, 100)));

        foreach (var linea in input.Facturas)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numreg", Cut(linea.Registro, 10)),
                new XElement("Monpag", Money(linea.Monto)),
                new XElement("Mondes", Money(linea.Descuento)),
                new XElement("Monretitb", Money(linea.RetencionItbis)),
                new XElement("Monretisr", Money(linea.RetencionIsr)),
                new XElement("Descue", "0.00")));
        }

        return encabezado;
    }

    /// <summary>XML de pa_cxp_pagos_adelantados (egreso tipreg 1 con balance igual al total).</summary>
    public static XElement PagoAdelantado(PagoAdelantadoInput input, string nombreSuplidor, int usuario)
    {
        var total = CxpProcesosRules.Redondear(input.Efectivo + input.Cheque + input.Tarjeta + input.Transferencia);
        return new XElement(
            "Encabezado",
            new XElement("Fecreg", Date(input.Fecha)),
            new XElement("Refreg", Cut(input.Referencia, 10)),
            new XElement("Nomsup", Cut(nombreSuplidor, 50)),
            new XElement("Numsol", 0),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Totreg", Money(total)),
            new XElement("Balreg", Money(total)),
            new XElement("Conreg", Cut(input.Concepto, 200)),
            new XElement("Comreg", string.Empty),
            new XElement("Faccer", 0),
            new XElement("Tipreg", 1),
            new XElement("Totefe", Money(input.Efectivo)),
            new XElement("Totche", Money(input.Cheque)),
            new XElement("Tottar", Money(input.Tarjeta)),
            new XElement("Tottra", Money(input.Transferencia)));
    }

    /// <summary>XML de pa_cxp_aplicar_depositos.</summary>
    public static XElement AplicacionAdelantos(AplicacionAdelantosInput input, string nombreSuplidor, int usuario)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Fecpag", Date(input.Fecha)),
            new XElement("Refpag", Cut(input.Referencia, 15)),
            new XElement("Nomsup", Cut(nombreSuplidor, 100)),
            new XElement("Notpag", Cut(input.Nota, 100)),
            new XElement("Compag", string.Empty),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Codtipret", input.TipoRetencion),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Id_caja", 1),
            new XElement("Id_turno", 1),
            new XElement("Totpag", Money(input.Detalle.Sum(d => d.Monto))),
            new XElement("Totdes", Money(input.Detalle.Sum(d => d.Descuento))),
            new XElement("Totcar", "0.00"),
            new XElement("Totdep", Money(input.Detalle.Sum(d => d.Monto))),
            new XElement("Totretitb", Money(input.Detalle.Sum(d => d.RetencionItbis))),
            new XElement("Totretisr", Money(input.Detalle.Sum(d => d.RetencionIsr))));

        foreach (var linea in input.Detalle)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numreg", Cut(linea.Registro, 10)),
                new XElement("Numpagade", Cut(linea.Adelanto, 10)),
                new XElement("Monpag", Money(linea.Monto)),
                new XElement("Mondes", Money(linea.Descuento)),
                new XElement("Moncar", "0.00"),
                new XElement("Balreg", Money(linea.Monto)),
                new XElement("Monretitb", Money(linea.RetencionItbis)),
                new XElement("Monretisr", Money(linea.RetencionIsr))));
        }

        return encabezado;
    }

    /// <summary>XML de pa_cxp_debcre. El detalle 606 de la nota se prorratea desde la factura afectada.</summary>
    public static XElement Nota(NotaDebCreInput input, string nombreSuplidor, int usuario)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Fecreg", Date(input.Fecha)),
            new XElement("Nomsup", Cut(nombreSuplidor, 100)),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Tipreg", input.Tipo),
            new XElement("Totreg", Money(input.Facturas.Sum(f => f.Monto))),
            new XElement("Totitb", Money(input.Facturas.Sum(f => f.Itbis))),
            new XElement("Totimp", Money(input.Facturas.Sum(f => f.Monto - f.Itbis))),
            new XElement("Conreg", Cut(input.Concepto, 100)),
            new XElement("Ncf", Cut(input.Ncf, 19).ToUpperInvariant()),
            new XElement("Refreg", Cut(input.Referencia, 10)),
            new XElement("Debcom", 0));

        foreach (var linea in input.Facturas)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numfac", Cut(linea.Registro, 10)),
                new XElement("Monreg", Money(linea.Monto)),
                new XElement("Monitb", Money(linea.Itbis)),
                new XElement("Monimp", Money(linea.Monto - linea.Itbis)),
                new XElement("Monbalreg", Money(linea.Monto)),
                new XElement("Monto_servicio_gravado", "0.00"),
                new XElement("Monto_servicio_exento", "0.00"),
                new XElement("Monto_servicio_isc", "0.00"),
                new XElement("Monto_servicio_otros", "0.00"),
                new XElement("Monto_servicio_propina", "0.00"),
                new XElement("Monto_servicio_itbis", "0.00"),
                new XElement("Monto_bienes_gravado", Money(linea.Monto - linea.Itbis)),
                new XElement("Monto_bienes_exento", "0.00"),
                new XElement("Monto_bienes_isc", "0.00"),
                new XElement("Monto_bienes_otros", "0.00"),
                new XElement("Monto_bienes_propina", "0.00"),
                new XElement("Monto_bienes_itbis", Money(linea.Itbis))));
        }

        return encabezado;
    }

    /// <summary>XML de pa_cxp_egresos. El número lo genera la secuencia 44; nunca lo provee el cliente.</summary>
    public static XElement Egreso(EgresoInput input, string proceso, string numeroEntrada, int usuario)
    {
        var total = CxpProcesosRules.TotalEgreso(input);
        return new XElement(
            "Encabezado",
            new XElement("Proceso", proceso),
            new XElement("Fecreg", Date(input.Fecha)),
            new XElement("Refreg", Cut(input.Referencia, 10)),
            new XElement("Nomsup", Cut(input.Beneficiario, 50)),
            new XElement("Conreg", Cut(input.Concepto, 200)),
            new XElement("Comreg", Cut(input.Comentario, 4000)),
            new XElement("Codtra", numeroEntrada),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Moneda", input.Moneda),
            new XElement("Tasa", Money(input.Tasa)),
            new XElement("Retorno", 1),
            new XElement("Totreg", Money(total)),
            new XElement("Balreg", "0.00"),
            new XElement("Codsup", 0),
            new XElement("Tipreg", 0),
            new XElement("Faccer", input.FacturaCertificada ? 1 : 0),
            new XElement("Totefe", Money(input.Efectivo)),
            new XElement("Totche", Money(input.Cheque)),
            new XElement("Tottar", Money(input.Tarjeta)),
            new XElement("Tottra", Money(input.Transferencia)),
            new XElement("Numregban", 0),
            new XElement("Numsol", 0),
            new XElement("Numche", 0));
    }

    /// <summary>XML de pa_ban_solicitud_cheques_cxp / _egresos.</summary>
    public static XElement Solicitud(SolicitudChequeInput input, string numero, string proceso, string numeroEntrada, int usuario)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Numsol", numero),
            new XElement("Proceso", proceso),
            new XElement("Fecsol", Date(input.Fecha)),
            new XElement("Nomben", Cut(input.Beneficiario, 100)),
            new XElement("Consol", Cut(input.Concepto, 300)),
            new XElement("Codtra", numeroEntrada),
            new XElement("Codsup", input.Suplidor),
            new XElement("Codcue", input.Cuenta),
            new XElement("Codusu", usuario),
            new XElement("Sucursal", input.Sucursal),
            new XElement("Totsol", Money(CxpProcesosRules.TotalSolicitud(input))),
            new XElement("Totretisr", Money(input.Facturas.Count > 0 ? input.Facturas.Sum(f => f.RetencionIsr) : input.RetencionIsr)),
            new XElement("Totretitb", Money(input.Facturas.Count > 0 ? input.Facturas.Sum(f => f.RetencionItbis) : input.RetencionItbis)),
            new XElement("Numche", 0),
            new XElement("Numreg", 0));

        foreach (var linea in input.Facturas)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numreg", Cut(linea.Registro, 10)),
                new XElement("Refreg", Cut(linea.Referencia, 20)),
                new XElement("Monpag", Money(linea.Monto)),
                new XElement("Mondes", Money(linea.Descuento)),
                new XElement("Monretitb", Money(linea.RetencionItbis)),
                new XElement("Monretisr", Money(linea.RetencionIsr))));
        }

        return encabezado;
    }
}
