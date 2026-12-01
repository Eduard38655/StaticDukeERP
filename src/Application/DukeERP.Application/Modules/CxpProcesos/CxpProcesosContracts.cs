namespace DukeERP.Application.Modules.CxpProcesos;

/// <summary>Línea de la codificación contable que acompaña un documento (se envía a pa_con_registros).</summary>
public sealed record LineaContableInput
{
    public string Cuenta { get; init; } = string.Empty;
    public decimal Debito { get; init; }
    public decimal Credito { get; init; }
}

/// <summary>
/// Asiento opcional. Si se omite, el procedimiento legacy no genera entrada contable
/// (comportamiento confirmado: la mayoría de registros CxP históricos no tienen codtra).
/// </summary>
public sealed record AsientoContableInput
{
    public string TipoEntrada { get; init; } = string.Empty;
    public IReadOnlyList<LineaContableInput> Lineas { get; init; } = [];
}

public sealed record MontosFiscalesInput
{
    public decimal Gravado { get; init; }
    public decimal Exento { get; init; }
    public decimal Isc { get; init; }
    public decimal Otros { get; init; }
    public decimal Propina { get; init; }
    public decimal Itbis { get; init; }

    public decimal Total => Gravado + Exento + Isc + Otros + Propina + Itbis;
}

/// <summary>Proceso 68: registro de facturas de suplidor (pa_cxp_registros_facturas).</summary>
public sealed record RegistroFacturaInput
{
    public DateTime Fecha { get; init; }
    public DateTime Vencimiento { get; init; }
    public string Referencia { get; init; } = string.Empty;
    public int Suplidor { get; init; }
    public int TipoGasto { get; init; }
    public int Concepto { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public string TipoNcf { get; init; } = string.Empty;
    public bool NcfInformal { get; init; }
    public bool NcfPagoExterior { get; init; }
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public decimal RetencionIsr { get; init; }
    public decimal RetencionItbis { get; init; }
    public int TipoRetencion { get; init; }
    public bool ItbisAlCosto { get; init; }
    public bool ItbisProporcionalidad { get; init; }
    public MontosFiscalesInput Servicios { get; init; } = new();
    public MontosFiscalesInput Bienes { get; init; } = new();
    public string Nota1 { get; init; } = string.Empty;
    public string Nota2 { get; init; } = string.Empty;
    public string Nota3 { get; init; } = string.Empty;
    public IReadOnlyList<string> Compras { get; init; } = [];
    public AsientoContableInput? Asiento { get; init; }
}

/// <summary>Cancelación (anulación) de un documento con motivo, como en el legacy (nulo = 1).</summary>
public sealed record CancelacionInput
{
    public string Motivo { get; init; } = string.Empty;
    public DateTime? Fecha { get; init; }
}

public sealed record PagoFacturaDetalleInput
{
    public string Registro { get; init; } = string.Empty;
    public decimal Monto { get; init; }
    public decimal Descuento { get; init; }
    public decimal RetencionItbis { get; init; }
    public decimal RetencionIsr { get; init; }
}

/// <summary>Datos del movimiento bancario que acompaña un pago o egreso (cheque o transferencia).</summary>
public sealed record MovimientoPagoInput
{
    public int Cuenta { get; init; }
    /// <summary>Tipo de movimiento bancario (bandbftipos): 1 = cheque (numera bandbfcuentas.ultche), 7 = transferencia.</summary>
    public int TipoMovimiento { get; init; }
    public string Beneficiario { get; init; } = string.Empty;
    public string Concepto { get; init; } = string.Empty;
}

/// <summary>Proceso 69: pago de facturas (pa_cxp_pagos + pa_ban_registros).</summary>
public sealed record PagoFacturasInput
{
    public DateTime Fecha { get; init; }
    public int Suplidor { get; init; }
    public string NumeroSolicitud { get; init; } = string.Empty;
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public decimal Efectivo { get; init; }
    public decimal Cheque { get; init; }
    public decimal Tarjeta { get; init; }
    public decimal Transferencia { get; init; }
    public int TipoRetencion { get; init; }
    public string Nota { get; init; } = string.Empty;
    public IReadOnlyList<PagoFacturaDetalleInput> Facturas { get; init; } = [];
    public MovimientoPagoInput? Banco { get; init; }
    public AsientoContableInput? Asiento { get; init; }
}

/// <summary>Pago adelantado a suplidor (pa_cxp_pagos_adelantados: egreso con tipreg = 1 y balance).</summary>
public sealed record PagoAdelantadoInput
{
    public DateTime Fecha { get; init; }
    public int Suplidor { get; init; }
    public string Referencia { get; init; } = string.Empty;
    public string Concepto { get; init; } = string.Empty;
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public decimal Efectivo { get; init; }
    public decimal Cheque { get; init; }
    public decimal Tarjeta { get; init; }
    public decimal Transferencia { get; init; }
    public MovimientoPagoInput? Banco { get; init; }
    public AsientoContableInput? Asiento { get; init; }
}

public sealed record AplicacionAdelantoDetalleInput
{
    public string Registro { get; init; } = string.Empty;
    public string Adelanto { get; init; } = string.Empty;
    public decimal Monto { get; init; }
    public decimal Descuento { get; init; }
    public decimal RetencionItbis { get; init; }
    public decimal RetencionIsr { get; init; }
}

/// <summary>Aplicación de pagos adelantados a facturas (pa_cxp_aplicar_depositos).</summary>
public sealed record AplicacionAdelantosInput
{
    public DateTime Fecha { get; init; }
    public int Suplidor { get; init; }
    public string Referencia { get; init; } = string.Empty;
    public string Nota { get; init; } = string.Empty;
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public int TipoRetencion { get; init; }
    public IReadOnlyList<AplicacionAdelantoDetalleInput> Detalle { get; init; } = [];
    public AsientoContableInput? Asiento { get; init; }
}

public sealed record NotaDetalleInput
{
    public string Registro { get; init; } = string.Empty;
    public decimal Monto { get; init; }
    public decimal Itbis { get; init; }
}

/// <summary>Proceso 70: nota de débito (tipo 1, rebaja balance) o crédito (tipo 2, aumenta balance) — pa_cxp_debcre.</summary>
public sealed record NotaDebCreInput
{
    public DateTime Fecha { get; init; }
    public int Tipo { get; init; }
    public int Suplidor { get; init; }
    public string Concepto { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string Referencia { get; init; } = string.Empty;
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public IReadOnlyList<NotaDetalleInput> Facturas { get; init; } = [];
    public AsientoContableInput? Asiento { get; init; }
}

/// <summary>Proceso 71: recibo de egreso (pa_cxp_egresos). El número lo genera el procedimiento.</summary>
public sealed record EgresoInput
{
    public DateTime Fecha { get; init; }
    public string Beneficiario { get; init; } = string.Empty;
    public string Concepto { get; init; } = string.Empty;
    public string Comentario { get; init; } = string.Empty;
    public string Referencia { get; init; } = string.Empty;
    public int Sucursal { get; init; }
    public int Moneda { get; init; }
    public decimal Tasa { get; init; }
    public decimal Efectivo { get; init; }
    public decimal Cheque { get; init; }
    public decimal Tarjeta { get; init; }
    public decimal Transferencia { get; init; }
    public bool FacturaCertificada { get; init; }
    public AsientoContableInput? Asiento { get; init; }
}

public sealed record SolicitudDetalleInput
{
    public string Registro { get; init; } = string.Empty;
    public string Referencia { get; init; } = string.Empty;
    public decimal Monto { get; init; }
    public decimal Descuento { get; init; }
    public decimal RetencionItbis { get; init; }
    public decimal RetencionIsr { get; init; }
}

/// <summary>
/// Solicitud de cheque (proceso 426). Con suplidor y facturas usa pa_ban_solicitud_cheques_cxp (tipsol 1);
/// sin facturas usa pa_ban_solicitud_cheques_egresos (tipsol 2).
/// </summary>
public sealed record SolicitudChequeInput
{
    public DateTime Fecha { get; init; }
    public int Suplidor { get; init; }
    public string Beneficiario { get; init; } = string.Empty;
    public string Concepto { get; init; } = string.Empty;
    public int Cuenta { get; init; }
    public int Sucursal { get; init; }
    public decimal Total { get; init; }
    public decimal RetencionIsr { get; init; }
    public decimal RetencionItbis { get; init; }
    public IReadOnlyList<SolicitudDetalleInput> Facturas { get; init; } = [];
    public AsientoContableInput? Asiento { get; init; }
}

public sealed record DocumentoGuardado(string Numero, string? NumeroEntrada = null, int? RegistroBanco = null, string? Advertencia = null);

public sealed record CxpCatalogoItem(string Codigo, string Descripcion);

public sealed record CxpMonedaItem(int Codigo, string Descripcion, string Abreviatura, decimal Tasa);

public sealed record CxpCuentaBancoItem(int Codigo, string Numero, string Banco, string Descripcion, string CuentaContable, decimal UltimoCheque);

public sealed record CxpTipoMovimientoItem(int Codigo, string Descripcion, int Funcion, string Abreviatura, string TipoEntrada, string CuentaContable);

public sealed record CxpProcesosContexto(
    IReadOnlyList<CxpCatalogoItem> Sucursales,
    IReadOnlyList<CxpMonedaItem> Monedas,
    IReadOnlyList<CxpCatalogoItem> Gastos,
    IReadOnlyList<CxpCatalogoItem> Conceptos,
    IReadOnlyList<CxpCatalogoItem> TiposRetencion,
    IReadOnlyList<CxpCatalogoItem> TiposEntrada,
    IReadOnlyList<CxpCuentaBancoItem> CuentasBanco,
    IReadOnlyList<CxpTipoMovimientoItem> TiposMovimiento);

public sealed record CxpSuplidorResumen(
    int Codigo,
    string Nombre,
    string Rnc,
    string Direccion,
    string Telefono,
    string CuentaContable,
    string CuentaGasto,
    int Gasto,
    decimal Balance,
    decimal BalanceAdelantos);

public sealed record CxpFacturaPendiente(
    string Registro,
    DateTime Fecha,
    DateTime? Vencimiento,
    string Referencia,
    string Ncf,
    decimal Total,
    decimal Itbis,
    decimal Balance,
    int Moneda);

public sealed record CxpAdelantoPendiente(string Numero, DateTime Fecha, string Concepto, decimal Total, decimal Balance, int Moneda);

public sealed record CxpCuentaContableItem(string Codigo, string Descripcion);

public sealed record CxpRegistroDetalle(
    string Numero,
    DateTime Fecha,
    DateTime? Vencimiento,
    string Referencia,
    int Suplidor,
    string NombreSuplidor,
    int TipoGasto,
    int Concepto,
    string Ncf,
    bool NcfInformal,
    int Sucursal,
    int Moneda,
    decimal Tasa,
    decimal Total,
    decimal Itbis,
    decimal Balance,
    decimal RetencionIsr,
    decimal RetencionItbis,
    int TipoRetencion,
    bool ItbisAlCosto,
    bool ItbisProporcionalidad,
    MontosFiscalesInput Servicios,
    MontosFiscalesInput Bienes,
    string Nota1,
    string Nota2,
    string Nota3,
    int Nulo,
    string NumeroEntrada,
    bool TieneAplicaciones);

public sealed record CxpPagoResumen(
    string Numero,
    DateTime Fecha,
    int Suplidor,
    string NombreSuplidor,
    decimal Total,
    decimal Descuento,
    decimal RetencionIsr,
    decimal RetencionItbis,
    decimal Efectivo,
    decimal Cheque,
    decimal Transferencia,
    decimal Tarjeta,
    decimal NumeroCheque,
    int RegistroBanco,
    string NumeroEntrada,
    string Moneda,
    int Nulo);

public sealed record CxpPagoDetalleLinea(
    string Registro,
    DateTime Fecha,
    string Referencia,
    string Ncf,
    decimal TotalFactura,
    decimal Monto,
    decimal Descuento,
    decimal RetencionItbis,
    decimal RetencionIsr);

public sealed record CxpPagoDetalle(CxpPagoResumen Pago, string Nota, string Cuenta, string Banco, IReadOnlyList<CxpPagoDetalleLinea> Lineas);

public sealed record CxpPagoFiltro
{
    public string? Search { get; init; }
    public int? Suplidor { get; init; }
    public DateTime? Desde { get; init; }
    public DateTime? Hasta { get; init; }
    public bool IncluirNulos { get; init; } = true;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
