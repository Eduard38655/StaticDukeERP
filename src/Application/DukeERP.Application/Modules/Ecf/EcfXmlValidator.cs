using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DukeERP.Application.Modules.Ecf;

/// <summary>
/// Validación estructural del XML e-CF sin esquemas externos (el legacy no conserva los XSD de la DGII): raíz,
/// secciones y orden oficial de elementos, obligatorios por tipo, formatos (eNCF, RNC, fechas, importes),
/// longitudes y coherencia de totales. Las incoherencias de importes son advertencias (la DGII las acepta
/// condicionalmente); el resto son errores.
/// </summary>
public static partial class EcfXmlValidator
{
    /// <summary>Tolerancia de importes entre líneas y totales (redondeos por línea).</summary>
    public const decimal Tolerancia = 1.00m;

    private static readonly string[] OrdenEncabezado = ["Version", "IdDoc", "Emisor", "Comprador", "InformacionesAdicionales", "Transporte", "Totales", "OtraMoneda", "CodigoSeguridadeCF"];

    private static readonly string[] OrdenIdDoc = ["TipoeCF", "eNCF", "FechaVencimientoSecuencia", "IndicadorNotaCredito", "IndicadorEnvioDiferido",
        "IndicadorMontoGravado", "TipoIngresos", "TipoPago", "FechaLimitePago", "TerminoPago", "TablaFormasPago", "TipoCuentaPago",
        "NumeroCuentaPago", "BancoPago", "FechaDesde", "FechaHasta", "TotalPaginas"];

    private static readonly string[] OrdenEmisor = ["RNCEmisor", "RazonSocialEmisor", "NombreComercial", "Sucursal", "DireccionEmisor", "Municipio",
        "Provincia", "TablaTelefonoEmisor", "CorreoEmisor", "WebSite", "ActividadEconomica", "CodigoVendedor", "NumeroFacturaInterna",
        "NumeroPedidoInterno", "ZonaVenta", "RutaVenta", "InformacionAdicionalEmisor", "FechaEmision"];

    private static readonly string[] OrdenComprador = ["RNCComprador", "IdentificadorExtranjero", "RazonSocialComprador", "ContactoComprador",
        "CorreoComprador", "DireccionComprador", "MunicipioComprador", "ProvinciaComprador", "PaisComprador", "FechaEntrega", "ContactoEntrega",
        "DireccionEntrega", "TelefonoAdicional", "FechaOrdenCompra", "NumeroOrdenCompra", "CodigoInternoComprador", "ResponsablePago",
        "InformacionAdicionalComprador"];

    private static readonly string[] OrdenTotales = ["MontoGravadoTotal", "MontoGravadoI1", "MontoGravadoI2", "MontoGravadoI3", "MontoExento",
        "ITBIS1", "ITBIS2", "ITBIS3", "TotalITBIS", "TotalITBIS1", "TotalITBIS2", "TotalITBIS3", "MontoImpuestoAdicional",
        "ImpuestosAdicionales", "MontoTotal", "MontoNoFacturable", "MontoPeriodo", "SaldoAnterior", "MontoAvancePago", "ValorPagar",
        "TotalITBISRetenido", "TotalISRRetencion", "TotalITBISPercepcion", "TotalISRPercepcion"];

    private static readonly string[] OrdenItem = ["NumeroLinea", "TablaCodigosItem", "IndicadorFacturacion", "Retencion", "NombreItem",
        "IndicadorBienoServicio", "DescripcionItem", "CantidadItem", "UnidadMedida", "CantidadReferencia", "UnidadReferencia",
        "TablaSubcantidad", "GradosAlcohol", "PrecioUnitarioReferencia", "FechaElaboracion", "FechaVencimientoItem", "Mineria",
        "PrecioUnitarioItem", "DescuentoMonto", "TablaSubDescuento", "RecargoMonto", "TablaSubRecargo", "TablaImpuestoAdicional",
        "OtraMonedaDetalle", "MontoItem"];

    private static readonly string[] OrdenReferencia = ["NCFModificado", "RNCOtroContribuyente", "FechaNCFModificado", "CodigoModificacion", "RazonModificacion"];

    private static readonly Dictionary<string, int> Longitudes = new(StringComparer.Ordinal)
    {
        ["RazonSocialEmisor"] = 150, ["DireccionEmisor"] = 100, ["CorreoEmisor"] = 80, ["CodigoVendedor"] = 60,
        ["NumeroFacturaInterna"] = 20, ["ZonaVenta"] = 20, ["TerminoPago"] = 15, ["RazonSocialComprador"] = 150,
        ["ContactoComprador"] = 80, ["DireccionComprador"] = 100, ["CodigoInternoComprador"] = 20, ["NombreItem"] = 80,
        ["CodigoItem"] = 35, ["RazonModificacion"] = 90, ["IdentificadorExtranjero"] = 20,
    };

    public static IReadOnlyList<EcfHallazgo> Validar(XDocument documento, bool requiereFirma)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var hallazgos = new List<EcfHallazgo>();
        var raiz = documento.Root;
        if (raiz is null || raiz.Name.LocalName is not ("ECF" or "RFCE"))
        {
            Error(hallazgos, "/", "La raíz debe ser ECF o RFCE.");
            return hallazgos;
        }

        var resumen = raiz.Name.LocalName == "RFCE";
        var encabezado = raiz.Element("Encabezado");
        if (encabezado is null)
        {
            Error(hallazgos, "/" + raiz.Name.LocalName, "Falta Encabezado.");
            return hallazgos;
        }

        Orden(hallazgos, encabezado, OrdenEncabezado);
        if (encabezado.Element("Version")?.Value != EcfXmlBuilder.Version) Error(hallazgos, "Encabezado/Version", "La versión debe ser 1.0.");

        var idDoc = Seccion(hallazgos, encabezado, "IdDoc", OrdenIdDoc);
        var emisor = Seccion(hallazgos, encabezado, "Emisor", OrdenEmisor);
        var comprador = encabezado.Element("Comprador");
        if (comprador is not null) Orden(hallazgos, comprador, OrdenComprador);
        var totales = Seccion(hallazgos, encabezado, "Totales", OrdenTotales);

        var tipo = idDoc?.Element("TipoeCF")?.Value ?? "";
        if (!EcfTipos.Todos.Contains(tipo)) Error(hallazgos, "IdDoc/TipoeCF", $"Tipo e-CF no admitido: '{tipo}'.");
        var encf = idDoc?.Element("eNCF")?.Value ?? "";
        if (!EncfRegex().IsMatch(encf) || encf.Length != 13 || encf.Substring(1, 2) != tipo)
            Error(hallazgos, "IdDoc/eNCF", "El e-NCF debe tener 13 caracteres (E + tipo + 10 dígitos) y coincidir con TipoeCF.");
        if (resumen && tipo != "32") Error(hallazgos, "/RFCE", "El resumen RFCE solo aplica a facturas de consumo (32).");
        if (idDoc?.Element("TipoPago")?.Value is not ("1" or "2" or "3")) Error(hallazgos, "IdDoc/TipoPago", "TipoPago debe ser 1, 2 o 3.");
        Fecha(hallazgos, idDoc, "FechaVencimientoSecuencia", false);
        Fecha(hallazgos, idDoc, "FechaLimitePago", false);
        if (idDoc?.Element("TipoPago")?.Value == "2" && idDoc.Element("FechaLimitePago") is null && !resumen)
            Advertencia(hallazgos, "IdDoc/FechaLimitePago", "Venta a crédito sin fecha límite de pago.");
        foreach (var forma in idDoc?.Element("TablaFormasPago")?.Elements("FormaDePago") ?? [])
        {
            if (forma.Element("FormaPago")?.Value is not ("1" or "2" or "3" or "4" or "5" or "6" or "7" or "8"))
                Error(hallazgos, "IdDoc/TablaFormasPago", "FormaPago debe estar entre 1 y 8.");
            Importe(hallazgos, forma, "MontoPago", true);
        }

        if (tipo == "34" && !resumen && idDoc?.Element("IndicadorNotaCredito")?.Value is not ("0" or "1"))
            Error(hallazgos, "IdDoc/IndicadorNotaCredito", "La nota de crédito requiere IndicadorNotaCredito 0 o 1.");

        var rncEmisor = emisor?.Element("RNCEmisor")?.Value ?? "";
        if (!RncRegex().IsMatch(rncEmisor)) Error(hallazgos, "Emisor/RNCEmisor", "RNC del emisor inválido (9 u 11 dígitos).");
        if (string.IsNullOrWhiteSpace(emisor?.Element("RazonSocialEmisor")?.Value)) Error(hallazgos, "Emisor/RazonSocialEmisor", "Falta la razón social del emisor.");
        Fecha(hallazgos, emisor, "FechaEmision", true);
        var telefonos = emisor?.Element("TablaTelefonoEmisor")?.Elements("TelefonoEmisor").ToList() ?? [];
        if (telefonos.Count > 3) Error(hallazgos, "Emisor/TablaTelefonoEmisor", "Máximo tres teléfonos.");
        if (telefonos.Any(t => !EcfFormato.TelefonoRegex().IsMatch(t.Value))) Error(hallazgos, "Emisor/TelefonoEmisor", "Teléfono con formato distinto de ###-###-####.");

        ValidarComprador(hallazgos, tipo, comprador, totales, resumen);
        ValidarTotales(hallazgos, totales);
        if (!resumen) ValidarItems(hallazgos, raiz, totales);
        ValidarReferencia(hallazgos, tipo, raiz.Element("InformacionReferencia"));
        if (resumen && encabezado.Element("CodigoSeguridadeCF")?.Value is not { Length: 6 })
        {
            if (requiereFirma) Error(hallazgos, "Encabezado/CodigoSeguridadeCF", "El resumen requiere el código de seguridad de 6 caracteres del ECF firmado.");
            else Advertencia(hallazgos, "Encabezado/CodigoSeguridadeCF", "Pendiente de firma: el código de seguridad sale de la firma del ECF.");
        }

        foreach (var elemento in raiz.Descendants())
        {
            if (Longitudes.TryGetValue(elemento.Name.LocalName, out var maximo) && elemento.Value.Length > maximo)
                Error(hallazgos, elemento.Name.LocalName, $"Excede {maximo} caracteres.");
        }

        ValidarFirma(hallazgos, raiz, resumen, requiereFirma);
        return hallazgos;
    }

    public static bool EsValido(IEnumerable<EcfHallazgo> hallazgos) => hallazgos.All(h => h.Severidad != EcfSeveridad.Error);

    private static void ValidarComprador(List<EcfHallazgo> hallazgos, string tipo, XElement? comprador, XElement? totales, bool resumen)
    {
        if (tipo == "43")
        {
            if (comprador is not null) Error(hallazgos, "Comprador", "Los gastos menores (43) no llevan comprador.");
            return;
        }

        if (comprador is null)
        {
            Error(hallazgos, "Comprador", "Falta la sección Comprador.");
            return;
        }

        var rnc = comprador.Element("RNCComprador")?.Value;
        if (rnc is not null && !RncRegex().IsMatch(rnc)) Error(hallazgos, "Comprador/RNCComprador", "RNC del comprador inválido (9 u 11 dígitos).");
        var total = Decimal(totales?.Element("MontoTotal")?.Value) ?? 0m;
        var requiereRnc = tipo is "31" or "41" or "45" || (tipo == "32" && total >= EcfTipos.UmbralConsumo);
        if (requiereRnc && rnc is null) Error(hallazgos, "Comprador/RNCComprador", $"El tipo {tipo} requiere RNC o cédula del comprador.");
        if (tipo is "44" or "46" or "47" && rnc is null && comprador.Element("IdentificadorExtranjero") is null)
            Error(hallazgos, "Comprador", $"El tipo {tipo} requiere RNC o identificador extranjero.");
        if (string.IsNullOrWhiteSpace(comprador.Element("RazonSocialComprador")?.Value) && (requiereRnc || !resumen))
            Error(hallazgos, "Comprador/RazonSocialComprador", "Falta la razón social del comprador.");
        Fecha(hallazgos, comprador, "FechaEntrega", false);
    }

    private static void ValidarTotales(List<EcfHallazgo> hallazgos, XElement? totales)
    {
        if (totales is null) return;
        foreach (var elemento in totales.Elements().Where(e => !e.HasElements && e.Name.LocalName is not ("ITBIS1" or "ITBIS2" or "ITBIS3")))
            Importe(hallazgos, totales, elemento.Name.LocalName, true);
        var total = Importe(hallazgos, totales, "MontoTotal", true);
        if (total is null && totales.Element("MontoTotal") is null) Error(hallazgos, "Totales/MontoTotal", "Falta MontoTotal.");
        var gravado = Decimal(totales.Element("MontoGravadoTotal")?.Value) ?? 0m;
        var i1 = Decimal(totales.Element("MontoGravadoI1")?.Value) ?? 0m;
        var i2 = Decimal(totales.Element("MontoGravadoI2")?.Value) ?? 0m;
        var i3 = Decimal(totales.Element("MontoGravadoI3")?.Value) ?? 0m;
        var exento = Decimal(totales.Element("MontoExento")?.Value) ?? 0m;
        var itbis = Decimal(totales.Element("TotalITBIS")?.Value) ?? 0m;
        var itbis1 = Decimal(totales.Element("TotalITBIS1")?.Value) ?? 0m;
        if (Math.Abs(gravado - (i1 + i2 + i3)) > 0.01m)
            Advertencia(hallazgos, "Totales/MontoGravadoTotal", "MontoGravadoTotal no es la suma de MontoGravadoI1/I2/I3.");
        if (i1 > 0 && Math.Abs(EcfFormato.Redondear(i1 * 0.18m) - itbis1) > Tolerancia)
            Advertencia(hallazgos, "Totales/TotalITBIS1", "TotalITBIS1 difiere del 18 % de MontoGravadoI1 en más de 1.00.");
        if (total is { } monto && Math.Abs(gravado + exento + itbis - monto) > Tolerancia)
            Advertencia(hallazgos, "Totales/MontoTotal", "MontoTotal no cuadra con gravado + exento + ITBIS.");
    }

    private static void ValidarItems(List<EcfHallazgo> hallazgos, XElement raiz, XElement? totales)
    {
        var items = raiz.Element("DetallesItems")?.Elements("Item").ToList() ?? [];
        if (items.Count is 0 or > 1000)
        {
            Error(hallazgos, "DetallesItems", "El ECF requiere entre 1 y 1000 líneas.");
            return;
        }

        var sumas = new Dictionary<string, decimal>(StringComparer.Ordinal);
        for (var indice = 0; indice < items.Count; indice++)
        {
            var item = items[indice];
            var ruta = $"DetallesItems/Item[{indice + 1}]";
            Orden(hallazgos, item, OrdenItem, ruta);
            if (item.Element("NumeroLinea")?.Value != (indice + 1).ToString(CultureInfo.InvariantCulture))
                Error(hallazgos, ruta + "/NumeroLinea", "Las líneas deben numerarse consecutivamente desde 1.");
            var indicador = item.Element("IndicadorFacturacion")?.Value ?? "";
            if (indicador is not ("0" or "1" or "2" or "3" or "4")) Error(hallazgos, ruta + "/IndicadorFacturacion", "IndicadorFacturacion debe estar entre 0 y 4.");
            if (string.IsNullOrWhiteSpace(item.Element("NombreItem")?.Value)) Error(hallazgos, ruta + "/NombreItem", "Falta el nombre del ítem.");
            if (item.Element("IndicadorBienoServicio")?.Value is not ("1" or "2")) Error(hallazgos, ruta + "/IndicadorBienoServicio", "Debe ser 1 (bien) o 2 (servicio).");
            if ((Importe(hallazgos, item, "CantidadItem", true) ?? 0m) <= 0) Error(hallazgos, ruta + "/CantidadItem", "La cantidad debe ser mayor que cero.");
            Importe(hallazgos, item, "PrecioUnitarioItem", true);
            Importe(hallazgos, item, "DescuentoMonto", false);
            var monto = Importe(hallazgos, item, "MontoItem", true) ?? 0m;
            sumas[indicador] = sumas.GetValueOrDefault(indicador) + monto;
        }

        if (totales is null) return;
        Cuadre(hallazgos, sumas.GetValueOrDefault("1"), Decimal(totales.Element("MontoGravadoI1")?.Value) ?? 0m, "MontoGravadoI1", items.Count);
        Cuadre(hallazgos, sumas.GetValueOrDefault("3"), Decimal(totales.Element("MontoGravadoI3")?.Value) ?? 0m, "MontoGravadoI3", items.Count);
        Cuadre(hallazgos, sumas.GetValueOrDefault("4"), Decimal(totales.Element("MontoExento")?.Value) ?? 0m, "MontoExento", items.Count);
    }

    private static void Cuadre(List<EcfHallazgo> hallazgos, decimal lineas, decimal total, string campo, int cantidad)
    {
        // Cada línea redondea su precio sin ITBIS: se admite 0.01 por línea, como mínimo la tolerancia general.
        var tolerancia = Math.Max(Tolerancia, 0.01m * cantidad);
        if (Math.Abs(lineas - total) > tolerancia)
            Advertencia(hallazgos, "Totales/" + campo, $"La suma de MontoItem ({EcfFormato.Monto(lineas)}) difiere de {campo} ({EcfFormato.Monto(total)}).");
    }

    private static void ValidarReferencia(List<EcfHallazgo> hallazgos, string tipo, XElement? referencia)
    {
        if (tipo is "33" or "34" && referencia is null)
        {
            Error(hallazgos, "InformacionReferencia", "Las notas de débito/crédito requieren la referencia al NCF modificado.");
            return;
        }

        if (referencia is null) return;
        Orden(hallazgos, referencia, OrdenReferencia, "InformacionReferencia");
        var modificado = referencia.Element("NCFModificado")?.Value ?? "";
        if (!(EncfRegex().IsMatch(modificado) || NcfRegex().IsMatch(modificado)))
            Error(hallazgos, "InformacionReferencia/NCFModificado", "NCF modificado inválido.");
        Fecha(hallazgos, referencia, "FechaNCFModificado", true);
        if (referencia.Element("CodigoModificacion")?.Value is not ("1" or "2" or "3" or "4" or "5"))
            Error(hallazgos, "InformacionReferencia/CodigoModificacion", "CodigoModificacion debe estar entre 1 y 5.");
    }

    private static void ValidarFirma(List<EcfHallazgo> hallazgos, XElement raiz, bool resumen, bool requiereFirma)
    {
        XNamespace ds = "http://www.w3.org/2000/09/xmldsig#";
        var firma = raiz.Element(ds + "Signature");
        if (firma is null)
        {
            if (requiereFirma) Error(hallazgos, "Signature", "Falta la firma XMLDSig.");
            return;
        }

        if (raiz.Elements().Last() != firma) Error(hallazgos, "Signature", "La firma debe ser el último elemento.");
        if (!resumen)
        {
            var fechaFirma = raiz.Element("FechaHoraFirma");
            if (fechaFirma is null || !DateTime.TryParseExact(fechaFirma.Value, "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                Error(hallazgos, "FechaHoraFirma", "Falta FechaHoraFirma (dd-MM-yyyy HH:mm:ss) antes de la firma.");
        }
    }

    private static XElement? Seccion(List<EcfHallazgo> hallazgos, XElement encabezado, string nombre, string[] orden)
    {
        var seccion = encabezado.Element(nombre);
        if (seccion is null) Error(hallazgos, "Encabezado/" + nombre, $"Falta la sección {nombre}.");
        else Orden(hallazgos, seccion, orden);
        return seccion;
    }

    private static void Orden(List<EcfHallazgo> hallazgos, XElement padre, string[] orden, string? ruta = null)
    {
        var posicion = -1;
        foreach (var hijo in padre.Elements())
        {
            var indice = Array.IndexOf(orden, hijo.Name.LocalName);
            var lugar = $"{ruta ?? padre.Name.LocalName}/{hijo.Name.LocalName}";
            if (indice < 0) Error(hallazgos, lugar, "Elemento no previsto en esta sección.");
            else if (indice <= posicion) Error(hallazgos, lugar, "Elemento fuera del orden oficial o repetido.");
            else posicion = indice;
        }
    }

    private static void Fecha(List<EcfHallazgo> hallazgos, XElement? padre, string nombre, bool obligatoria)
    {
        var valor = padre?.Element(nombre)?.Value;
        if (valor is null)
        {
            if (obligatoria) Error(hallazgos, nombre, $"Falta {nombre}.");
            return;
        }

        if (!DateTime.TryParseExact(valor, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            Error(hallazgos, nombre, $"{nombre} debe tener formato dd-MM-yyyy.");
    }

    private static decimal? Importe(List<EcfHallazgo> hallazgos, XElement padre, string nombre, bool obligatorioSiExiste)
    {
        var valor = padre.Element(nombre)?.Value;
        if (valor is null) return null;
        if (!ImporteRegex().IsMatch(valor) || Decimal(valor) is not { } numero)
        {
            if (obligatorioSiExiste || valor.Length > 0) Error(hallazgos, nombre, $"{nombre} debe ser un importe no negativo con hasta 2 decimales.");
            return null;
        }

        return numero;
    }

    private static decimal? Decimal(string? valor) =>
        decimal.TryParse(valor, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numero) ? numero : null;

    private static void Error(List<EcfHallazgo> hallazgos, string ruta, string mensaje) => hallazgos.Add(new(EcfSeveridad.Error, ruta, mensaje));

    private static void Advertencia(List<EcfHallazgo> hallazgos, string ruta, string mensaje) => hallazgos.Add(new(EcfSeveridad.Advertencia, ruta, mensaje));

    [GeneratedRegex(@"^E\d{12}$", RegexOptions.CultureInvariant)]
    private static partial Regex EncfRegex();

    [GeneratedRegex(@"^[A-Z]\d{10}$", RegexOptions.CultureInvariant)]
    private static partial Regex NcfRegex();

    [GeneratedRegex(@"^(\d{9}|\d{11})$", RegexOptions.CultureInvariant)]
    private static partial Regex RncRegex();

    [GeneratedRegex(@"^\d{1,16}(\.\d{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex ImporteRegex();
}
