using System.Text.RegularExpressions;
using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.CxpProcesos;

/// <summary>
/// Reglas puras de los procesos de CxP. Replican las validaciones de los procedimientos legacy
/// (para responder 400 antes de tocar SQL) y las reglas de cálculo verificadas en datos históricos.
/// </summary>
public static partial class CxpProcesosRules
{
    public const int DiasFuturosPermitidosRegistro = 10;

    public static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static Error Invalido(string mensaje) => Error.Validation("CxpProcesos.Validacion", mensaje);

    /// <summary>
    /// Regla confirmada (562/562 registros tipreg 2 desde 2025): Totreg = suma de los 12 importes 606,
    /// Totitb = ITBIS de servicios + bienes y Monexe = exento de servicios + bienes.
    /// </summary>
    public static (decimal Total, decimal Itbis, decimal Exento) TotalesRegistro(RegistroFacturaInput input) =>
        (Redondear(input.Servicios.Total + input.Bienes.Total),
         Redondear(input.Servicios.Itbis + input.Bienes.Itbis),
         Redondear(input.Servicios.Exento + input.Bienes.Exento));

    public static Error? ValidarRegistro(RegistroFacturaInput input, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Suplidor <= 0) errores.Add("Seleccione el suplidor.");
        if (input.TipoGasto <= 0) errores.Add("Seleccione el tipo de gasto.");
        if (input.Concepto <= 0) errores.Add("Seleccione el concepto.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Fecha == default) errores.Add("La fecha del registro no es válida.");
        else if (input.Fecha.Date > hoy.Date.AddDays(DiasFuturosPermitidosRegistro))
            errores.Add("No puede registrar facturas con fecha futura (máximo 10 días).");
        if (input.Vencimiento != default && input.Fecha != default && input.Vencimiento.Date < input.Fecha.Date)
            errores.Add("El vencimiento no puede ser anterior a la fecha del registro.");
        if (input.Referencia.Trim().Length > 15) errores.Add("La referencia admite hasta 15 caracteres.");
        if (input.Nota1.Length > 75 || input.Nota2.Length > 75 || input.Nota3.Length > 75)
            errores.Add("Cada nota admite hasta 75 caracteres.");
        if (input.NcfInformal && input.NcfPagoExterior)
            errores.Add("El comprobante no puede ser de proveedor informal y de pago al exterior a la vez.");
        if (input.NcfInformal || input.NcfPagoExterior)
        {
            if (!TipoNcfRegex().IsMatch(input.TipoNcf.Trim()))
                errores.Add("Indique el tipo de comprobante (dos dígitos) para generar la secuencia.");
        }
        else if (!NcfValido(input.Ncf))
        {
            errores.Add("El NCF debe tener el formato B + 10 dígitos o E + 12 dígitos.");
        }

        var montos = new[] { input.Servicios, input.Bienes };
        if (montos.Any(m => m.Gravado < 0 || m.Exento < 0 || m.Isc < 0 || m.Otros < 0 || m.Propina < 0 || m.Itbis < 0))
            errores.Add("Los importes fiscales no pueden ser negativos.");
        var (total, itbis, _) = TotalesRegistro(input);
        if (total <= 0) errores.Add("El total del registro debe ser mayor que cero.");
        if (itbis > total) errores.Add("El ITBIS no puede superar el total.");
        if (input.RetencionIsr < 0 || input.RetencionItbis < 0) errores.Add("Las retenciones no pueden ser negativas.");
        if (input.RetencionItbis > itbis) errores.Add("La retención de ITBIS no puede superar el ITBIS facturado.");
        if (input.RetencionIsr + input.RetencionItbis > total) errores.Add("Las retenciones no pueden superar el total.");
        if (input.RetencionIsr > 0 && input.TipoRetencion <= 0) errores.Add("Seleccione el tipo de retención ISR.");

        var asiento = ValidarAsiento(input.Asiento, total);
        if (asiento is not null) errores.Add(asiento);

        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    public static bool NcfValido(string? ncf)
    {
        var valor = (ncf ?? string.Empty).Trim().ToUpperInvariant();
        return NcfRegex().IsMatch(valor);
    }

    /// <summary>
    /// Valida la codificación contable: tipo de entrada de 2 caracteres, al menos dos líneas, cada línea
    /// con débito o crédito (no ambos), cuadrada y por el importe del documento (regla observada en
    /// los asientos FT/CK generados por el legacy).
    /// </summary>
    public static string? ValidarAsiento(AsientoContableInput? asiento, decimal importeDocumento)
    {
        if (asiento is null) return null;
        var tipo = asiento.TipoEntrada.Trim();
        if (tipo.Length is 0 or > 2) return "Seleccione un tipo de entrada contable válido.";
        if (asiento.Lineas.Count < 2) return "La codificación contable requiere al menos dos líneas.";
        foreach (var linea in asiento.Lineas)
        {
            if (string.IsNullOrWhiteSpace(linea.Cuenta) || linea.Cuenta.Trim().Length > 25)
                return "Cada línea contable requiere una cuenta válida.";
            if (linea.Debito < 0 || linea.Credito < 0 || (linea.Debito > 0) == (linea.Credito > 0))
                return "Cada línea contable debe tener un débito o un crédito mayor que cero (no ambos).";
        }

        var debitos = Redondear(asiento.Lineas.Sum(l => l.Debito));
        var creditos = Redondear(asiento.Lineas.Sum(l => l.Credito));
        if (debitos != creditos) return "La codificación contable no está cuadrada (débitos y créditos).";
        if (importeDocumento > 0 && debitos != Redondear(importeDocumento))
            return "La codificación contable debe cuadrar con el importe del documento.";
        return null;
    }

    public static Error? ValidarCancelacion(CancelacionInput input, int usuario)
    {
        if (usuario <= 0) return Error.Unauthorized("CxpProcesos.Usuario", "No se pudo identificar al usuario.");
        var motivo = input.Motivo.Trim();
        if (motivo.Length == 0) return Invalido("Indique el motivo de la cancelación.");
        if (motivo.Length > 100) return Invalido("El motivo admite hasta 100 caracteres.");
        return null;
    }

    /// <summary>
    /// Regla confirmada con cxpdbfpagos: el detalle aplica a cada factura el monto bruto (Monpag, que
    /// rebaja balreg) y el encabezado guarda el neto: Totpag = Σmonpag − Σdescuentos − Σretenciones.
    /// pa_cxp_pagos exige además Totefe + Totche + Tottar + Tottra = Totpag.
    /// </summary>
    public static decimal NetoPago(IEnumerable<PagoFacturaDetalleInput> lineas) =>
        Redondear(lineas.Sum(l => l.Monto - l.Descuento - l.RetencionIsr - l.RetencionItbis));

    public static Error? ValidarPago(PagoFacturasInput input, IReadOnlyDictionary<string, decimal> balances, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Suplidor <= 0) errores.Add("Seleccione el suplidor.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Fecha == default) errores.Add("La fecha del pago no es válida.");
        else if (input.Fecha.Date > hoy.Date) errores.Add("No puede realizar pagos con fecha futura.");
        if (input.Nota.Length > 100) errores.Add("La nota admite hasta 100 caracteres.");
        if (input.Facturas.Count == 0) errores.Add("Seleccione al menos una factura.");
        if (input.Facturas.Select(f => f.Registro.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != input.Facturas.Count)
            errores.Add("Una factura no puede aplicarse dos veces en el mismo pago.");

        foreach (var linea in input.Facturas)
        {
            var registro = linea.Registro.Trim();
            if (!balances.TryGetValue(registro, out var balance))
            {
                errores.Add($"La factura {registro} no está pendiente para este suplidor y moneda.");
                continue;
            }

            if (linea.Monto <= 0) errores.Add($"El monto aplicado a {registro} debe ser mayor que cero.");
            if (Redondear(linea.Monto) > Redondear(balance)) errores.Add($"El monto aplicado a {registro} supera su balance ({balance:0.00}).");
            if (linea.Descuento < 0 || linea.RetencionIsr < 0 || linea.RetencionItbis < 0)
                errores.Add($"Descuentos y retenciones de {registro} no pueden ser negativos.");
            if (linea.Descuento + linea.RetencionIsr + linea.RetencionItbis >= linea.Monto && linea.Monto > 0)
                errores.Add($"Descuentos y retenciones de {registro} deben ser menores que el monto aplicado.");
        }

        var neto = NetoPago(input.Facturas);
        var formas = Redondear(input.Efectivo + input.Cheque + input.Tarjeta + input.Transferencia);
        if (input.Efectivo < 0 || input.Cheque < 0 || input.Tarjeta < 0 || input.Transferencia < 0)
            errores.Add("Las formas de pago no pueden ser negativas.");
        if (neto <= 0) errores.Add("El total neto del pago debe ser mayor que cero.");
        if (formas != neto) errores.Add($"El desglose de la forma de pago ({formas:0.00}) no coincide con el neto del pago ({neto:0.00}).");
        if (input.Facturas.Sum(f => f.RetencionIsr) > 0 && input.TipoRetencion <= 0)
            errores.Add("Seleccione el tipo de retención ISR.");

        var banco = ValidarBanco(input.Banco, input.Cheque, input.Transferencia);
        if (banco is not null) errores.Add(banco);

        var asiento = ValidarAsiento(input.Asiento, Redondear(input.Facturas.Sum(f => f.Monto)));
        if (asiento is not null) errores.Add(asiento);

        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    /// <summary>
    /// Cheque y transferencia generan un movimiento bancario (pa_ban_registros) y solo puede haber uno
    /// por documento: el legacy guarda un único numreg/numche en cxpdbfpagos y cxpdbfegresos.
    /// </summary>
    public static string? ValidarBanco(MovimientoPagoInput? banco, decimal cheque, decimal transferencia)
    {
        if (cheque > 0 && transferencia > 0) return "Un pago solo puede tener cheque o transferencia, no ambos.";
        var requiere = cheque > 0 || transferencia > 0;
        if (!requiere) return null;
        if (banco is null || banco.Cuenta <= 0) return "Seleccione la cuenta bancaria del cheque o transferencia.";
        if (cheque > 0 && banco.TipoMovimiento != 1) return "El pago con cheque requiere el tipo de movimiento 1 (cheque).";
        if (transferencia > 0 && banco.TipoMovimiento <= 1) return "Seleccione el tipo de movimiento de la transferencia.";
        if (banco.Beneficiario.Trim().Length is 0 or > 100) return "Indique el beneficiario (hasta 100 caracteres).";
        if (banco.Concepto.Trim().Length > 500) return "El concepto bancario admite hasta 500 caracteres.";
        return null;
    }

    /// <summary>
    /// Concepto bancario inferido de bandbfregistros.notre1: «Saldo Fac. X» cuando se liquida la factura
    /// y «Abono Fac. X Por Y» cuando es parcial.
    /// </summary>
    public static string ConceptoPago(IEnumerable<(string Referencia, decimal Monto, decimal Balance)> lineas)
    {
        var partes = lineas.Select(l => Redondear(l.Monto) >= Redondear(l.Balance)
            ? $"Saldo Fac. {l.Referencia.Trim()}"
            : $"Abono Fac. {l.Referencia.Trim()} Por {l.Monto.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");
        var texto = string.Join(", ", partes);
        return texto.Length <= 500 ? texto : texto[..500];
    }

    public static Error? ValidarNota(NotaDebCreInput input, IReadOnlyDictionary<string, decimal> balances, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Tipo is not (1 or 2)) errores.Add("Indique si es nota de débito (1) o de crédito (2).");
        if (input.Suplidor <= 0) errores.Add("Seleccione el suplidor.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Fecha == default) errores.Add("La fecha no es válida.");
        else if (input.Fecha.Date > hoy.Date.AddDays(10)) errores.Add("No puede realizar débito / crédito con fecha futura.");
        if (input.Concepto.Trim().Length is 0 or > 100) errores.Add("Indique el concepto (hasta 100 caracteres).");
        if (input.Ncf.Trim().Length > 19) errores.Add("El NCF admite hasta 19 caracteres.");
        if (input.Referencia.Trim().Length > 10) errores.Add("La referencia admite hasta 10 caracteres.");
        if (input.Facturas.Count == 0) errores.Add("Seleccione al menos una factura.");
        foreach (var linea in input.Facturas)
        {
            var registro = linea.Registro.Trim();
            if (!balances.TryGetValue(registro, out var balance))
            {
                errores.Add($"La factura {registro} no pertenece al suplidor o está anulada.");
                continue;
            }

            if (linea.Monto <= 0) errores.Add($"El monto de {registro} debe ser mayor que cero.");
            if (linea.Itbis < 0 || linea.Itbis > linea.Monto) errores.Add($"El ITBIS de {registro} no es válido.");
            if (input.Tipo == 1 && Redondear(linea.Monto) > Redondear(balance))
                errores.Add($"La nota de débito sobre {registro} supera su balance ({balance:0.00}).");
        }

        var total = Redondear(input.Facturas.Sum(f => f.Monto));
        var asiento = ValidarAsiento(input.Asiento, total);
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    public static Error? ValidarEgreso(EgresoInput input, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Fecha == default) errores.Add("La fecha del egreso no es válida.");
        else if (input.Fecha.Date > hoy.Date.AddDays(10)) errores.Add("La fecha del egreso no puede ser futura.");
        if (input.Beneficiario.Trim().Length is 0 or > 50) errores.Add("Indique el beneficiario (hasta 50 caracteres).");
        if (input.Concepto.Trim().Length is 0 or > 200) errores.Add("Indique el concepto (hasta 200 caracteres).");
        if (input.Referencia.Trim().Length > 10) errores.Add("La referencia admite hasta 10 caracteres.");
        if (input.Comentario.Length > 4000) errores.Add("El comentario es demasiado largo.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Efectivo < 0 || input.Cheque < 0 || input.Tarjeta < 0 || input.Transferencia < 0)
            errores.Add("Las formas de pago no pueden ser negativas.");
        var total = TotalEgreso(input);
        if (total <= 0) errores.Add("El total del egreso debe ser mayor que cero.");
        var asiento = ValidarAsiento(input.Asiento, total);
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    public static decimal TotalEgreso(EgresoInput input) =>
        Redondear(input.Efectivo + input.Cheque + input.Tarjeta + input.Transferencia);

    public static Error? ValidarSolicitud(SolicitudChequeInput input, IReadOnlyDictionary<string, decimal> balances, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Fecha == default) errores.Add("La fecha de la solicitud no es válida.");
        else if (input.Fecha.Date > hoy.Date.AddDays(10)) errores.Add("La fecha de la solicitud no puede ser futura.");
        if (input.Beneficiario.Trim().Length is 0 or > 100) errores.Add("Indique el beneficiario (hasta 100 caracteres).");
        if (input.Concepto.Trim().Length is 0 or > 300) errores.Add("Indique el concepto (hasta 300 caracteres).");
        if (input.Cuenta <= 0) errores.Add("Seleccione la cuenta bancaria.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.RetencionIsr < 0 || input.RetencionItbis < 0) errores.Add("Las retenciones no pueden ser negativas.");

        decimal total;
        if (input.Facturas.Count > 0)
        {
            if (input.Suplidor <= 0) errores.Add("La solicitud de facturas requiere el suplidor.");
            foreach (var linea in input.Facturas)
            {
                var registro = linea.Registro.Trim();
                if (!balances.TryGetValue(registro, out var balance))
                {
                    errores.Add($"La factura {registro} no está pendiente para este suplidor.");
                    continue;
                }

                if (linea.Monto <= 0 || Redondear(linea.Monto) > Redondear(balance))
                    errores.Add($"El monto solicitado para {registro} no es válido (balance {balance:0.00}).");
                if (linea.Descuento < 0 || linea.RetencionIsr < 0 || linea.RetencionItbis < 0)
                    errores.Add($"Descuentos y retenciones de {registro} no pueden ser negativos.");
            }

            total = Redondear(input.Facturas.Sum(f => f.Monto - f.Descuento - f.RetencionIsr - f.RetencionItbis));
        }
        else
        {
            total = Redondear(input.Total);
        }

        if (total <= 0) errores.Add("El total de la solicitud debe ser mayor que cero.");
        var asiento = ValidarAsiento(input.Asiento, total);
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    public static decimal TotalSolicitud(SolicitudChequeInput input) => input.Facturas.Count > 0
        ? Redondear(input.Facturas.Sum(f => f.Monto - f.Descuento - f.RetencionIsr - f.RetencionItbis))
        : Redondear(input.Total);

    public static Error? ValidarPagoAdelantado(PagoAdelantadoInput input, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Suplidor <= 0) errores.Add("Seleccione el suplidor.");
        if (input.Fecha == default) errores.Add("La fecha no es válida.");
        else if (input.Fecha.Date > hoy.Date) errores.Add("No puede realizar pagos con fecha futura.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Concepto.Trim().Length is 0 or > 200) errores.Add("Indique el concepto (hasta 200 caracteres).");
        if (input.Referencia.Trim().Length > 10) errores.Add("La referencia admite hasta 10 caracteres.");
        var total = Redondear(input.Efectivo + input.Cheque + input.Tarjeta + input.Transferencia);
        if (input.Efectivo < 0 || input.Cheque < 0 || input.Tarjeta < 0 || input.Transferencia < 0)
            errores.Add("Las formas de pago no pueden ser negativas.");
        if (total <= 0) errores.Add("El total del pago adelantado debe ser mayor que cero.");
        var banco = ValidarBanco(input.Banco, input.Cheque, input.Transferencia);
        if (banco is not null) errores.Add(banco);
        var asiento = ValidarAsiento(input.Asiento, total);
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    public static Error? ValidarAplicacion(
        AplicacionAdelantosInput input,
        IReadOnlyDictionary<string, decimal> facturas,
        IReadOnlyDictionary<string, decimal> adelantos,
        DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Suplidor <= 0) errores.Add("Seleccione el suplidor.");
        if (input.Fecha == default) errores.Add("La fecha no es válida.");
        else if (input.Fecha.Date > hoy.Date) errores.Add("La fecha de aplicación no puede ser futura.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Moneda <= 0) errores.Add("Seleccione la moneda.");
        if (input.Tasa <= 0) errores.Add("La tasa de la moneda debe ser mayor que cero.");
        if (input.Detalle.Count == 0) errores.Add("Indique al menos una aplicación.");
        foreach (var grupo in input.Detalle.GroupBy(d => d.Registro.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (!facturas.TryGetValue(grupo.Key, out var balance)) errores.Add($"La factura {grupo.Key} no está pendiente.");
            else if (Redondear(grupo.Sum(d => d.Monto)) > Redondear(balance)) errores.Add($"Lo aplicado a {grupo.Key} supera su balance.");
        }

        foreach (var grupo in input.Detalle.GroupBy(d => d.Adelanto.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (!adelantos.TryGetValue(grupo.Key, out var balance)) errores.Add($"El pago adelantado {grupo.Key} no tiene balance.");
            else if (Redondear(grupo.Sum(d => d.Monto)) > Redondear(balance)) errores.Add($"Lo aplicado del adelanto {grupo.Key} supera su balance.");
        }

        if (input.Detalle.Any(d => d.Monto <= 0 || d.Descuento < 0 || d.RetencionIsr < 0 || d.RetencionItbis < 0))
            errores.Add("Los montos aplicados deben ser positivos.");
        if (input.Detalle.Sum(d => d.RetencionIsr) > 0 && input.TipoRetencion <= 0)
            errores.Add("Seleccione el tipo de retención ISR.");
        var asiento = ValidarAsiento(input.Asiento, Redondear(input.Detalle.Sum(d => d.Monto)));
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : Invalido(string.Join(" ", errores));
    }

    [GeneratedRegex("^(B\\d{10}|E\\d{12})$")]
    private static partial Regex NcfRegex();

    [GeneratedRegex("^\\d{2}$")]
    private static partial Regex TipoNcfRegex();
}
