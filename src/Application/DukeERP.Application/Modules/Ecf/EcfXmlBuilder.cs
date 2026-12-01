using System.Xml.Linq;

namespace DukeERP.Application.Modules.Ecf;

/// <summary>
/// Arma el XML e-CF (formato DGII v1.0) a partir de un documento fuente normalizado, con la misma forma que el legacy
/// guardó en gendbfencf_respuesta.xml: sin declaración de espacio de nombres, elementos en el orden oficial, fechas
/// dd-MM-yyyy, importes con dos decimales y textos depurados. Las reglas se etiquetan [C] confirmada con XML legacy,
/// [I] inferida del formato DGII (tipos sin muestras legacy: 33, 41, 43, 46, 47).
/// </summary>
public static class EcfXmlBuilder
{
    public const string Version = "1.0";

    /// <summary>XML completo (raíz ECF). FechaHoraFirma y Signature se agregan al firmar [C xFirmaRd.FirmarXml].</summary>
    public static XDocument Ecf(EcfDocumentoFuente fuente)
    {
        ArgumentNullException.ThrowIfNull(fuente);
        var tipo = fuente.Tipo;
        var raiz = new XElement("ECF",
            new XElement("Encabezado",
                new XElement("Version", Version),
                IdDoc(fuente, resumen: false),
                Emisor(fuente, resumen: false),
                tipo == "43" ? null : Comprador(fuente, resumen: false),
                Totales(fuente, resumen: false)),
            new XElement("DetallesItems", fuente.Items.Select(item => Item(item, tipo))),
            Referencia(fuente));
        return new XDocument(raiz);
    }

    /// <summary>
    /// Resumen de factura de consumo (raíz RFCE) para E32 &lt; 250 000 [C]. El código de seguridad sale de la firma del
    /// ECF completo; sin firma se deja vacío y la validación lo marca como pendiente.
    /// </summary>
    public static XDocument Resumen(EcfDocumentoFuente fuente, string? codigoSeguridad)
    {
        ArgumentNullException.ThrowIfNull(fuente);
        return new XDocument(new XElement("RFCE",
            new XElement("Encabezado",
                new XElement("Version", Version),
                IdDoc(fuente, resumen: true),
                Emisor(fuente, resumen: true),
                Comprador(fuente, resumen: true),
                Totales(fuente, resumen: true),
                new XElement("CodigoSeguridadeCF", codigoSeguridad ?? ""))));
    }

    /// <summary>
    /// Aprobación comercial (ACECF) de un e-CF recibido de un suplidor [I formato DGII; el legacy no deja muestras].
    /// </summary>
    public static XDocument AprobacionComercial(string rncEmisor, string encf, DateTime fechaEmision, decimal montoTotal,
        string rncComprador, bool aprobado, string? motivoRechazo, DateTime fechaHora) =>
        new(new XElement("ACECF",
            new XElement("DetalleAprobacionComercial",
                new XElement("Version", Version),
                new XElement("RNCEmisor", rncEmisor),
                new XElement("eNCF", encf),
                new XElement("FechaEmision", EcfFormato.Fecha(fechaEmision)),
                new XElement("MontoTotal", EcfFormato.Monto(montoTotal)),
                new XElement("RNCComprador", rncComprador),
                new XElement("Estado", aprobado ? "1" : "2"),
                aprobado ? null : new XElement("DetalleMotivoRechazo", EcfFormato.Texto(motivoRechazo, 250)),
                new XElement("FechaHoraAprobacionComercial", EcfFormato.FechaHora(fechaHora)))));

    private static XElement IdDoc(EcfDocumentoFuente fuente, bool resumen)
    {
        var tipo = fuente.Tipo;
        var gravado = fuente.MontoGravado18 + fuente.MontoGravado0;
        var idDoc = new XElement("IdDoc",
            new XElement("TipoeCF", tipo),
            new XElement("eNCF", fuente.Ncf.Trim()));
        if (resumen)
        {
            // RFCE: TipoeCF, eNCF, TipoIngresos, TipoPago, TablaFormasPago [C].
            idDoc.Add(new XElement("TipoIngresos", "01"), new XElement("TipoPago", fuente.Credito ? "2" : "1"), FormasPago(fuente));
            return idDoc;
        }

        // FechaVencimientoSecuencia: no aplica a 32/34 ni a secuencias sin vencimiento (9999-12-31) [C].
        if (tipo is not ("32" or "34") && fuente.FechaVencimientoSecuencia is { Year: < 9999 } vencimiento)
            idDoc.Add(new XElement("FechaVencimientoSecuencia", EcfFormato.Fecha(vencimiento)));
        // IndicadorNotaCredito: 0 si la nota se emite dentro de 30 días del NCF modificado, 1 si después [C 29 E34 / regla DGII].
        if (tipo == "34")
        {
            var dias = fuente.Referencia?.FechaNcfModificado is { } original ? (fuente.FechaEmision.Date - original.Date).TotalDays : 0;
            idDoc.Add(new XElement("IndicadorNotaCredito", dias > 30 ? "1" : "0"));
        }

        // IndicadorMontoGravado 0 (precios sin ITBIS) cuando hay montos gravados; no aplica a 43/44/47 [C 31/34/45, I resto].
        if (gravado > 0 && tipo is not ("43" or "44" or "47"))
            idDoc.Add(new XElement("IndicadorMontoGravado", "0"));
        // TipoIngresos 01 (operacionales) para comprobantes de venta; no aplica a 41/43/47 [C 31/32/34/44/45, I resto].
        if (tipo is not ("41" or "43" or "47"))
            idDoc.Add(new XElement("TipoIngresos", "01"));
        idDoc.Add(new XElement("TipoPago", fuente.Credito ? "2" : "1"));
        if (fuente.Credito && fuente.FechaLimitePago is { } limite)
            idDoc.Add(new XElement("FechaLimitePago", EcfFormato.Fecha(limite)));
        if (fuente.Credito && EcfFormato.Texto(fuente.TerminoPago, 15) is { Length: > 0 } termino)
            idDoc.Add(new XElement("TerminoPago", termino));
        // Notas de crédito/débito no llevan tabla de formas de pago [C E34 contado].
        if (tipo is not ("33" or "34")) idDoc.Add(FormasPago(fuente));
        return idDoc;
    }

    private static XElement? FormasPago(EcfDocumentoFuente fuente)
    {
        // Solo contado; códigos DGII 1 efectivo, 2 cheque/transferencia, 3 tarjeta con el monto entregado [C totefe/totche/tottar].
        var formas = fuente.Credito ? [] : fuente.FormasPago.Where(forma => forma.Monto > 0).Take(7).ToList();
        return formas.Count == 0
            ? null
            : new XElement("TablaFormasPago", formas.Select(forma => new XElement("FormaDePago",
                new XElement("FormaPago", forma.Codigo.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new XElement("MontoPago", EcfFormato.Monto(forma.Monto)))));
    }

    private static XElement Emisor(EcfDocumentoFuente fuente, bool resumen)
    {
        var emisor = fuente.Emisor;
        var elemento = new XElement("Emisor",
            new XElement("RNCEmisor", EcfFormato.Rnc(emisor.Rnc) ?? emisor.Rnc.Trim()),
            new XElement("RazonSocialEmisor", EcfFormato.Texto(emisor.RazonSocial, 150)));
        if (resumen)
        {
            elemento.Add(new XElement("FechaEmision", EcfFormato.Fecha(fuente.FechaEmision)));
            return elemento;
        }

        if (EcfFormato.Texto(emisor.Direccion, 100) is { Length: > 0 } direccion) elemento.Add(new XElement("DireccionEmisor", direccion));
        // TablaTelefonoEmisor: telefono_emisor y telefono_emisor2 (el legacy repite el mismo número) [C].
        var telefonos = emisor.Telefonos.Select(EcfFormato.Telefono).OfType<string>().Take(3).ToList();
        if (telefonos.Count > 0) elemento.Add(new XElement("TablaTelefonoEmisor", telefonos.Select(t => new XElement("TelefonoEmisor", t))));
        if (EcfFormato.Correo(emisor.Correo) is { } correo) elemento.Add(new XElement("CorreoEmisor", correo));
        if (EcfFormato.Codigo(fuente.CodigoVendedor, 5) is { Length: > 0 } vendedor && vendedor != "00000")
            elemento.Add(new XElement("CodigoVendedor", vendedor));
        elemento.Add(new XElement("NumeroFacturaInterna", EcfFormato.Texto(fuente.Documento, 20)));
        if (EcfFormato.Texto(emisor.ZonaVenta, 20) is { Length: > 0 } zona) elemento.Add(new XElement("ZonaVenta", zona));
        elemento.Add(new XElement("FechaEmision", EcfFormato.Fecha(fuente.FechaEmision)));
        return elemento;
    }

    private static XElement? Comprador(EcfDocumentoFuente fuente, bool resumen)
    {
        if (fuente.Comprador is not { } parte) return null;
        var elemento = new XElement("Comprador");
        if (EcfFormato.Rnc(parte.Rnc) is { } rnc) elemento.Add(new XElement("RNCComprador", rnc));
        else if (EcfFormato.Texto(parte.IdentificadorExtranjero, 20) is { Length: > 0 } extranjero)
            elemento.Add(new XElement("IdentificadorExtranjero", extranjero));
        elemento.Add(new XElement("RazonSocialComprador", EcfFormato.Texto(parte.Nombre, 150)));
        if (resumen) return elemento;
        if (EcfFormato.Texto(parte.Contacto, 80) is { Length: > 0 } contacto) elemento.Add(new XElement("ContactoComprador", contacto));
        if (EcfFormato.Texto(parte.Direccion, 100) is { Length: > 0 } direccion) elemento.Add(new XElement("DireccionComprador", direccion));
        elemento.Add(new XElement("FechaEntrega", EcfFormato.Fecha(fuente.FechaEmision)));
        if (EcfFormato.Codigo(parte.CodigoInterno, 5) is { Length: > 0 } codigo) elemento.Add(new XElement("CodigoInternoComprador", codigo));
        return elemento;
    }

    private static XElement Totales(EcfDocumentoFuente fuente, bool resumen)
    {
        var g18 = EcfFormato.Redondear(fuente.MontoGravado18);
        var g0 = EcfFormato.Redondear(fuente.MontoGravado0);
        var gravado = g18 + g0;
        var totales = new XElement("Totales");
        if (gravado > 0)
        {
            totales.Add(new XElement("MontoGravadoTotal", EcfFormato.Monto(gravado)));
            if (g18 > 0) totales.Add(new XElement("MontoGravadoI1", EcfFormato.Monto(g18)));
            // Exentos dentro de facturas gravadas se reportan como gravado 0 % (I3) [C 159 XML legacy].
            if (g0 > 0) totales.Add(new XElement("MontoGravadoI3", EcfFormato.Monto(g0)));
        }

        if (fuente.MontoExento > 0) totales.Add(new XElement("MontoExento", EcfFormato.Monto(fuente.MontoExento)));
        if (!resumen)
        {
            // Las tasas solo van en el ECF completo, no en el RFCE [C].
            if (g18 > 0) totales.Add(new XElement("ITBIS1", "18"));
            if (g0 > 0) totales.Add(new XElement("ITBIS3", "0"));
        }

        if (gravado > 0)
        {
            totales.Add(new XElement("TotalITBIS", EcfFormato.Monto(fuente.TotalItbis)));
            if (g18 > 0) totales.Add(new XElement("TotalITBIS1", EcfFormato.Monto(fuente.TotalItbis)));
            if (g0 > 0) totales.Add(new XElement("TotalITBIS3", EcfFormato.Monto(0m)));
        }

        totales.Add(new XElement("MontoTotal", EcfFormato.Monto(fuente.MontoTotal)));
        // MontoPeriodo solo en el RFCE [C].
        if (resumen) totales.Add(new XElement("MontoPeriodo", EcfFormato.Monto(fuente.MontoTotal)));
        if (!resumen && fuente.TotalItbisRetenido > 0) totales.Add(new XElement("TotalITBISRetenido", EcfFormato.Monto(fuente.TotalItbisRetenido)));
        if (!resumen && fuente.TotalIsrRetenido > 0) totales.Add(new XElement("TotalISRRetencion", EcfFormato.Monto(fuente.TotalIsrRetenido)));
        return totales;
    }

    private static XElement Item(EcfItem item, string tipo)
    {
        var bruto = EcfFormato.Redondear(EcfFormato.Redondear(item.PrecioUnitario) * item.Cantidad);
        var descuento = EcfFormato.Redondear(item.Descuento);
        var elemento = new XElement("Item",
            new XElement("NumeroLinea", item.Linea.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new XElement("TablaCodigosItem", new XElement("CodigosItem",
                new XElement("TipoCodigo", "INTERNA"),
                new XElement("CodigoItem", EcfFormato.Codigo(item.Codigo, 6)))),
            // E44 (régimen especial) siempre exento [C]; E43/E47 sin ITBIS [I].
            new XElement("IndicadorFacturacion", ((int)(tipo is "43" or "44" or "47" ? EcfIndicadorFacturacion.Exento : item.Indicador))
                .ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (item.ItbisRetenido > 0 || item.IsrRetenido > 0)
        {
            // Retenciones de compras/pagos al exterior [I formato DGII].
            elemento.Add(new XElement("Retencion",
                new XElement("IndicadorAgenteRetencionoPercepcion", "1"),
                item.ItbisRetenido > 0 ? new XElement("MontoITBISRetenido", EcfFormato.Monto(item.ItbisRetenido)) : null,
                item.IsrRetenido > 0 ? new XElement("MontoISRRetenido", EcfFormato.Monto(item.IsrRetenido)) : null));
        }

        elemento.Add(
            new XElement("NombreItem", EcfFormato.Texto(item.Nombre, 80)),
            new XElement("IndicadorBienoServicio", item.BienOServicio == 2 ? "2" : "1"),
            new XElement("CantidadItem", EcfFormato.Monto(item.Cantidad)),
            new XElement("UnidadMedida", item.UnidadMedida.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new XElement("PrecioUnitarioItem", EcfFormato.Monto(item.PrecioUnitario)));
        if (descuento > 0)
        {
            elemento.Add(new XElement("DescuentoMonto", EcfFormato.Monto(descuento)),
                new XElement("TablaSubDescuento", new XElement("SubDescuento",
                    new XElement("TipoSubDescuento", "$"),
                    new XElement("MontoSubDescuento", EcfFormato.Monto(descuento)))));
        }

        elemento.Add(new XElement("MontoItem", EcfFormato.Monto(Math.Max(0m, bruto - descuento))));
        return elemento;
    }

    private static XElement? Referencia(EcfDocumentoFuente fuente)
    {
        if (fuente.Referencia is not { } referencia) return null;
        return new XElement("InformacionReferencia",
            new XElement("NCFModificado", referencia.NcfModificado.Trim()),
            referencia.FechaNcfModificado is { } fecha ? new XElement("FechaNCFModificado", EcfFormato.Fecha(fecha)) : null,
            new XElement("CodigoModificacion", referencia.CodigoModificacion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            EcfFormato.Texto(referencia.Razon, 90) is { Length: > 0 } razon ? new XElement("RazonModificacion", razon) : null);
    }
}
