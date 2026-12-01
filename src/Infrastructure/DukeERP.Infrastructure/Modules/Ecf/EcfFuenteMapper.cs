using DukeERP.Application.Modules.Ecf;

namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>
/// Normaliza las filas legacy de cada origen en <see cref="EcfDocumentoFuente"/>. Reglas contrastadas con los XML
/// guardados en gendbfencf_respuesta [C] o inferidas del formato DGII [I] (ver specs/migration/ecf-spec.md).
/// </summary>
public static class EcfFuenteMapper
{
    /// <summary>Cabecera común que devuelven todas las consultas de origen (columnas ausentes llegan como null/0).</summary>
    public sealed class Cabecera
    {
        public string Documento { get; init; } = "";
        public string Ncf { get; init; } = "";
        public DateTime Fecha { get; init; }
        public DateTime? VenceNcf { get; init; }
        public bool Credito { get; init; }
        public DateTime? FechaLimite { get; init; }
        public string? Termino { get; init; }
        public string? Vendedor { get; init; }
        public string? CodigoCliente { get; init; }
        public string? Nombre { get; init; }
        public string? Rnc { get; init; }
        public string? Direccion { get; init; }
        public string? Contacto { get; init; }
        public decimal Gravado { get; init; }
        public decimal Exento { get; init; }
        public decimal Itbis { get; init; }
        public decimal Total { get; init; }
        public decimal Efectivo { get; init; }
        public decimal Cheque { get; init; }
        public decimal Tarjeta { get; init; }
        public decimal ItbisRetenido { get; init; }
        public decimal IsrRetenido { get; init; }
        public int Nulo { get; init; }
        public string Estatus { get; init; } = "";
        public string TrackId { get; init; } = "";
        public string? NcfModificado { get; init; }
        public string? Razon { get; init; }
        public DateTime? FechaModificado { get; init; }
        public decimal? TotalModificado { get; init; }
        public string? NotaPago { get; init; }
    }

    public sealed class Detalle
    {
        public long Linea { get; init; }
        public string Codigo { get; init; } = "";
        public string? Nombre { get; init; }
        public int TipoProducto { get; init; }
        public decimal Cantidad { get; init; }
        public int Unidad { get; init; }
        public decimal Precio { get; init; }
        public decimal PorcentajeDescuento { get; init; }
        public decimal Importe { get; init; }
        public decimal Itbis { get; init; }
        public decimal Tasa { get; init; }
        public decimal ItbisRetenido { get; init; }
        public decimal IsrRetenido { get; init; }
    }

    /// <summary>Código de unidad que el legacy usa en líneas sintéticas de notas CxC [C: UnidadMedida 43].</summary>
    public const int UnidadServicio = 43;

    public static EcfDocumentoFuente Construir(EcfOrigen origen, Cabecera cabecera, IReadOnlyList<Detalle> lineas, EcfEmisor emisor)
    {
        ArgumentNullException.ThrowIfNull(cabecera);
        ArgumentNullException.ThrowIfNull(lineas);
        ArgumentNullException.ThrowIfNull(emisor);
        var tipo = EcfTipos.DesdeNcf(cabecera.Ncf) ?? "";
        // 43/44/47 reportan los montos sin ITBIS como exentos [C 44]; en el resto los exentos van como gravado 0 % (I3) [C].
        var soloExento = tipo is "43" or "44" or "47";
        var gravado18 = soloExento ? 0m : Math.Max(0m, cabecera.Gravado);
        var gravado0 = soloExento ? 0m : Math.Max(0m, cabecera.Exento);
        // E44 legacy: MontoExento = total facturado y precios con ITBIS incluido [C E440000000003: 560.00].
        var exento = soloExento ? Math.Max(0m, cabecera.Total) : 0m;

        var items = lineas.Count > 0
            ? lineas.Select(linea => Item(linea, origen, soloExento)).ToList()
            : [LineaUnica(origen, cabecera, tipo, gravado18, gravado0, exento)];

        // E41: la contraparte (vendedor informal) va en la sección Comprador; en 43 no hay comprador [I formato DGII].
        var comprador = tipo == "43"
            ? null
            : new EcfParte(cabecera.Rnc, tipo == "47" && EcfFormato.Rnc(cabecera.Rnc) is null ? cabecera.Rnc : null,
                cabecera.Nombre ?? "", cabecera.Contacto, cabecera.Direccion, cabecera.CodigoCliente);

        var formas = new List<EcfFormaPago>();
        if (!cabecera.Credito)
        {
            // [C] 1 efectivo (totefe, monto entregado), 2 cheque (totche), 3 tarjeta (tottar).
            if (cabecera.Efectivo > 0) formas.Add(new EcfFormaPago(1, cabecera.Efectivo));
            if (cabecera.Cheque > 0) formas.Add(new EcfFormaPago(2, cabecera.Cheque));
            if (cabecera.Tarjeta > 0) formas.Add(new EcfFormaPago(3, cabecera.Tarjeta));
            // Transferencias: solo quedan en notPag («Transf.: 7,340.00»); el legacy las envía como FormaPago 2 [C].
            if (cabecera.Cheque <= 0 && Transferencia(cabecera.NotaPago) is { } transferencia) formas.Add(new EcfFormaPago(2, transferencia));
        }

        return new EcfDocumentoFuente(origen, cabecera.Documento.Trim(), cabecera.Ncf.Trim(), cabecera.Fecha, cabecera.VenceNcf,
            cabecera.Credito, cabecera.Credito ? cabecera.FechaLimite : null, cabecera.Termino, cabecera.Vendedor, emisor, comprador, formas,
            gravado18, gravado0, exento, soloExento ? 0m : cabecera.Itbis, cabecera.Total, items, Referencia(origen, cabecera, tipo),
            cabecera.Nulo != 0, cabecera.Estatus.Trim(), cabecera.TrackId.Trim(), cabecera.ItbisRetenido, cabecera.IsrRetenido);
    }

    /// <summary>Monto de transferencia anotado en invdbfventas.notPag (p. ej. «Transf.: 7,340.00»).</summary>
    public static decimal? Transferencia(string? notaPago)
    {
        var coincidencia = System.Text.RegularExpressions.Regex.Match(notaPago ?? "", @"Transf\.?:\s*([\d,]+(\.\d{1,2})?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        return coincidencia.Success && decimal.TryParse(coincidencia.Groups[1].Value.Replace(",", "", StringComparison.Ordinal),
            System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var monto) && monto > 0
            ? monto
            : null;
    }

    private static EcfItem Item(Detalle linea, EcfOrigen origen, bool soloExento)
    {
        var conItbis = !soloExento && linea.Itbis != 0 && linea.Tasa > 0;
        // Ventas/devoluciones guardan precio con ITBIS: precio sin ITBIS = precio / (1 + tasa) [C 1890/1.18 = 1601.69].
        // Líneas sin ITBIS conservan el precio [C E44 500.00]. Compras: monimp / cantidad [I].
        var precio = origen == EcfOrigen.Compras || !conItbis ? linea.Precio : linea.Precio / (1m + linea.Tasa / 100m);
        // Descuento real = importe × porcentaje / 100. Diferencia deliberada: el legacy enviaba mondes, que guarda el
        // PORCENTAJE (1 580/1 580 líneas de venta e-CF con mondes = pordes; devoluciones igual), y la DGII lo aceptaba
        // condicionalmente. Las líneas de E44 no se descuentan del precio con ITBIS [I].
        var descuento = linea.PorcentajeDescuento > 0 && !soloExento ? EcfFormato.Redondear(linea.Importe * linea.PorcentajeDescuento / 100m) : 0m;
        if (descuento <= 0.01m) descuento = 0m;
        return new EcfItem((int)linea.Linea, linea.Codigo.Trim(), linea.Nombre ?? "", linea.TipoProducto == 2 ? 2 : 1, linea.Cantidad,
            // UnidadMedida = invdbfdetventas.coduni tal cual [C]; la tabla de unidades DGII no está homologada [P].
            linea.Unidad <= 0 ? 1 : linea.Unidad, precio, descuento,
            conItbis ? EcfIndicadorFacturacion.Itbis18 : EcfIndicadorFacturacion.Itbis0, linea.ItbisRetenido, linea.IsrRetenido);
    }

    /// <summary>Notas y registros CxC/CxP/caja no tienen detalle: una línea de servicio con el concepto [C nota CxC E34].</summary>
    private static EcfItem LineaUnica(EcfOrigen origen, Cabecera cabecera, string tipo, decimal gravado18, decimal gravado0, decimal exento)
    {
        var nombre = string.IsNullOrWhiteSpace(cabecera.Razon) ? EcfOrigenes.Proceso(origen) : cabecera.Razon;
        // Diferencia deliberada: el legacy volvía a dividir entre 1.18 un monto ya neto (precio 3546.03 sobre gravado 4184.32).
        var monto = gravado18 + gravado0 + exento;
        var indicador = gravado18 > 0 ? EcfIndicadorFacturacion.Itbis18 : tipo is "43" or "44" or "47" ? EcfIndicadorFacturacion.Exento : EcfIndicadorFacturacion.Itbis0;
        return new EcfItem(1, "1", nombre, 2, 1m, UnidadServicio, monto, 0m, indicador, cabecera.ItbisRetenido, cabecera.IsrRetenido);
    }

    private static EcfReferencia? Referencia(EcfOrigen origen, Cabecera cabecera, string tipo)
    {
        if (tipo is not ("33" or "34") || string.IsNullOrWhiteSpace(cabecera.NcfModificado)) return null;
        // Devoluciones: 1 si devuelve el total de la factura, 3 si es parcial [C 22/22]; notas de crédito CxC: 1 [C 7/7]; débito: 3 [I].
        var codigo = origen switch
        {
            EcfOrigen.NotasCredito => 1,
            EcfOrigen.Devoluciones when cabecera.TotalModificado is { } original && original == cabecera.Total => 1,
            _ => 3,
        };
        return new EcfReferencia(cabecera.NcfModificado.Trim(), cabecera.FechaModificado, codigo, cabecera.Razon ?? "");
    }
}
