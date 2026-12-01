using System.Globalization;

namespace DukeERP.Application.Modules.Accounting;

/// <summary>Etiqueta de evidencia de cada regla del pase (633).</summary>
public enum PostingRuleLabel
{
    /// <summary>Reproducida exactamente por los asientos «PASE ... DEL DIA» históricos de duke.</summary>
    Confirmada = 0,

    /// <summary>Estructura confirmada, pero la cuenta o el importe se deducen de la configuración actual.</summary>
    Inferida = 1,
}

public enum PostingSide
{
    Debito = 0,
    Credito = 1,
}

/// <summary>Renglón de la regla: lado, número de cuenta de <c>invdbfcuentas</c> e importe agregado del día que lo alimenta.</summary>
public sealed record PostingLineRule(int Order, PostingSide Side, int ConfigNumber, string AmountKey, string Description,
    PostingRuleLabel Label, string Evidence);

/// <summary>Regla de pase de una clase de documento (VE, CP, IG, DV): un asiento por día de documento.</summary>
public sealed record PostingClassRule(string Class, string Description, string EntryType, string ConceptPrefix, string SourceTable,
    string DateColumn, IReadOnlyList<PostingLineRule> Lines, IReadOnlyList<string> Notes);

/// <summary>Clase de documento cuyo asiento no se puede generar desde el pase (regla no confirmada).</summary>
public sealed record BlockedPostingClass(string Class, string Description, string Procedure, string Reason);

/// <summary>
/// Reglas del pase a contabilidad (633), reconstruidas el 2026-11-05 a partir de los 1 257 asientos «PASE ... DEL DIA»
/// de duke (527 VE, 480 CP, 220 IG, 30 DV) comparados con los documentos que apuntan a ellos por <c>codtra</c>, y de la
/// tabla de configuración <c>invdbfcuentas</c> (número → cuenta). Ningún objeto SQL contiene estas reglas: el cliente
/// FoxPro armaba el XML de <c>pa_con_registros</c>.
/// </summary>
public static class AccountingPostingRules
{
    public const int ConceptMaxLength = 70;

    private const string ConfirmedVe = "526 de 527 asientos VE: importe idéntico al agregado del día.";
    private const string ConfirmedCp = "474–476 de 476 asientos CP con documentos: importe idéntico.";
    private const string ConfirmedIg = "219 de 220 asientos IG: importe idéntico.";
    private const string ConfirmedDv = "30 de 30 asientos DV: importe idéntico.";

    public static IReadOnlyList<PostingClassRule> Classes { get; } =
    [
        new("VE", "Ventas", "VE", "PASE DE VENTAS DEL DIA", "invdbfventas", "fecfac",
        [
            new(1, PostingSide.Debito, 10, "CajaContado", "Caja: total de facturas de contado (tipfac = 0)", PostingRuleLabel.Confirmada, ConfirmedVe),
            new(2, PostingSide.Debito, 81, "DescuentoContado", "Descuentos sobre ventas de contado", PostingRuleLabel.Confirmada, ConfirmedVe),
            new(3, PostingSide.Debito, 81, "DescuentoCredito", "Descuentos sobre ventas a crédito", PostingRuleLabel.Confirmada, ConfirmedVe),
            new(4, PostingSide.Debito, 30, "CxcCredito", "Cuentas por cobrar: total de facturas a crédito", PostingRuleLabel.Confirmada, ConfirmedVe),
            new(5, PostingSide.Credito, 70, "VentasCredito", "Ventas a crédito: subtotal antes de descuento", PostingRuleLabel.Inferida,
                "Importe confirmado; la cuenta (config. 70) coincide solo con el último pase (VE00000528); los anteriores usaron otra configuración."),
            new(6, PostingSide.Credito, 20, "Itbis", "ITBIS en ventas", PostingRuleLabel.Confirmada, ConfirmedVe),
            new(7, PostingSide.Credito, 60, "VentasContado", "Ventas de contado: subtotal antes de descuento", PostingRuleLabel.Inferida,
                "Importe confirmado; la cuenta (config. 60) coincide solo con el último pase (VE00000528); los anteriores usaron otra configuración."),
        ],
        ["Cuadre por documento confirmado: totfac = subtot − totdes + totitb en el 100 % de las facturas pendientes desde 2024."]),
        new("CP", "Compras", "CP", "PASE DE COMPRAS DEL DIA", "invdbfcompras", "fecfac",
        [
            new(1, PostingSide.Debito, 99, "Compras", "Compras: subtotal antes de descuento", PostingRuleLabel.Confirmada, ConfirmedCp),
            new(2, PostingSide.Debito, 21, "Itbis", "ITBIS en compras", PostingRuleLabel.Confirmada, ConfirmedCp),
            new(3, PostingSide.Debito, 100, "Flete", "Flete", PostingRuleLabel.Confirmada, "Un solo pase histórico con flete (51.02 = config. 100)."),
            new(4, PostingSide.Credito, 101, "Descuento", "Descuentos en compras", PostingRuleLabel.Confirmada, ConfirmedCp),
            new(5, PostingSide.Credito, 50, "CuentasPorPagar", "Cuentas por pagar: total de la factura", PostingRuleLabel.Confirmada, ConfirmedCp),
        ],
        ["Todas las compras se acreditan a cuentas por pagar (no hubo compras de contado en el pase histórico).",
         "Retenciones de ISR/ITBIS no forman parte del pase (ninguna compra pendiente las tiene)."]),
        new("IG", "Cobros", "IG", "PASE DE COBROS DEL DIA", "cxcdbfcobros", "feccob",
        [
            new(1, PostingSide.Debito, 10, "Caja", "Caja: total cobrado menos descuento", PostingRuleLabel.Confirmada, ConfirmedIg),
            new(2, PostingSide.Debito, 81, "Descuento", "Descuentos concedidos en cobros", PostingRuleLabel.Confirmada, ConfirmedIg),
            new(3, PostingSide.Credito, 30, "CuentasPorCobrar", "Cuentas por cobrar: total del cobro", PostingRuleLabel.Confirmada, ConfirmedIg),
        ],
        ["Defecto heredado: el pase no separa las retenciones de ISR/ITBIS del cobro (122 pases históricos con retenciones las " +
         "dejaron en caja). Se conserva por paridad; los cobros registrados con pa_cxc_cobros sí las separan."]),
        new("DV", "Devoluciones de ventas", "DV", "PASE DE DEVOLUCIONES DEL DIA", "invdbfdevventas", "fecdev",
        [
            new(1, PostingSide.Debito, 80, "Devolucion", "Devoluciones de ventas: total menos ITBIS", PostingRuleLabel.Inferida,
                "Importe confirmado; el pase histórico usó 42.01 y los asientos por documento recientes 42.02 (= config. 80 actual)."),
            new(2, PostingSide.Debito, 20, "Itbis", "ITBIS de la devolución", PostingRuleLabel.Confirmada, ConfirmedDv),
            new(3, PostingSide.Credito, 82, "Voucher", "Devoluciones por voucher (tipdev = 1)", PostingRuleLabel.Confirmada, "11 pases tipdev 1: crédito a 42.01 = config. 82."),
            new(4, PostingSide.Credito, 10, "Caja", "Caja: devoluciones en efectivo (tipdev = 2)", PostingRuleLabel.Confirmada, "16 pases tipdev 2: crédito a caja."),
            new(5, PostingSide.Credito, 30, "CuentasPorCobrar", "Cuentas por cobrar: devoluciones a crédito (tipdev = 3)", PostingRuleLabel.Confirmada, "3 pases tipdev 3: crédito a cuentas por cobrar."),
        ],
        ["Todos los pases históricos tenían un solo documento por día; la agregación por día se infiere de las demás clases."]),
    ];

    /// <summary>Clases sin pase: su asiento lo arma el cliente al registrar el documento y lo envía en Contabilidad_xml a su SP.</summary>
    public static IReadOnlyList<BlockedPostingClass> BlockedClasses { get; } =
    [
        new("CXC", "Registros de CxC (facturas manuales, notas, cheques devueltos)", "pa_cxc_registros, pa_cxc_debcre, pa_cxc_cheques_devueltos", Reason("CxC")),
        new("OI", "Otros ingresos", "pa_cxc_otros_ingresos", Reason("OI")),
        new("CXP", "Facturas, pagos y egresos de CxP", "pa_cxp_registros_facturas, pa_cxp_pagos, pa_cxp_egresos, pa_cxp_debcre", Reason("FT/CK/EG/ND")),
        new("BAN", "Movimientos bancarios", "pa_ban_registros", Reason("CK/DP/TR/CB")),
        new("CAJ", "Caja chica y gastos menores", "pa_caj_registros_facturas, pa_caj_procesar_gastos_menores, pa_caj_reposicion_caja_chica", Reason("CC/GM")),
        new("NOM", "Nómina y préstamos", "pa_nom_nomina_cierre, pa_nom_prestamos_empleados, pa_nom_cobros", Reason("NO/PR")),
        new("DC", "Devoluciones de compras", "pa_Inv_devoluciones_compras", Reason("ND")),
        new("AI", "Ajustes de inventario", "pa_inv_ajustes (sin Contabilidad_xml)",
            "No existe ningún asiento histórico de ajustes (tipo AI con secuencia 0) ni SP que lo arme: la regla no se puede confirmar."),
    ];

    private static string Reason(string types) =>
        $"El asiento ({types}) se registra con el documento: el cliente FoxPro arma el XML y el SP llama pa_con_registros. " +
        "El pase legacy no incluye esta clase (0 asientos «PASE») y las cuentas que usa el cliente no se reconstruyeron.";

    public static PostingClassRule? Find(string? postingClass) =>
        Classes.FirstOrDefault(rule => string.Equals(rule.Class, postingClass?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static BlockedPostingClass? FindBlocked(string? postingClass) =>
        BlockedClasses.FirstOrDefault(rule => string.Equals(rule.Class, postingClass?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Números de <c>invdbfcuentas</c> que usa alguna regla.</summary>
    public static IReadOnlyList<int> ConfigNumbers { get; } =
        Classes.SelectMany(rule => rule.Lines).Select(line => line.ConfigNumber).Distinct().Order().ToArray();

    /// <summary>Concepto legacy: «PASE DE VENTAS DEL DIA:01/09/2025».</summary>
    public static string Concept(PostingClassRule rule, DateOnly date) =>
        $"{rule.ConceptPrefix}:{date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
}
