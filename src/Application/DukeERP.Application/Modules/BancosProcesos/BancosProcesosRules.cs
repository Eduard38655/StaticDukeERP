using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.BancosProcesos;

public static class BancosProcesosRules
{
    public const int TipoCheque = 1;

    /// <summary>
    /// bandbftipos.funtip: 1 = entrada (Totdeb), 2 = salida (Totcre). Confirmado con bandbftipos
    /// (depósitos funtip 1, cheques/cargos/transferencias funtip 2) y con el reporte banrepregistros.
    /// </summary>
    public static (decimal Debito, decimal Credito) Importes(int funcionTipo, decimal monto) =>
        funcionTipo == 1 ? (CxpProcesosRules.Redondear(monto), 0m) : (0m, CxpProcesosRules.Redondear(monto));

    public static Error? ValidarMovimiento(MovimientoBancarioInput input, DateTime hoy)
    {
        var errores = new List<string>();
        if (input.Cuenta <= 0) errores.Add("Seleccione la cuenta bancaria.");
        if (input.Tipo <= 0) errores.Add("Seleccione el tipo de movimiento.");
        if (input.Fecha == default) errores.Add("La fecha del movimiento no es válida.");
        else if (input.Fecha.Date > hoy.Date.AddDays(30)) errores.Add("La fecha del movimiento es demasiado lejana.");
        if (input.Monto <= 0) errores.Add("El monto debe ser mayor que cero.");
        if (input.Descripcion.Trim().Length is 0 or > 150) errores.Add("Indique la descripción (hasta 150 caracteres).");
        if (input.Nota1.Length > 500 || input.Nota2.Length > 500 || input.Nota3.Length > 500) errores.Add("Las notas admiten hasta 500 caracteres.");
        if (input.Ncf.Trim().Length > 19 || input.NcfModificado.Trim().Length > 19) errores.Add("El NCF admite hasta 19 caracteres.");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Tasa <= 0) errores.Add("La tasa debe ser mayor que cero.");
        if (input.RetencionIsr < 0 || input.RetencionItbis < 0 || input.Capital < 0 || input.Interes < 0 || input.Comision < 0)
            errores.Add("Los importes complementarios no pueden ser negativos.");
        if (input.Capital + input.Interes > 0 && CxpProcesosRules.Redondear(input.Capital + input.Interes) != CxpProcesosRules.Redondear(input.Monto))
            errores.Add("Capital más interés debe coincidir con el monto del pago de préstamo.");
        if (input.ConceptosCheque.Count > 0 && input.Tipo != TipoCheque)
            errores.Add("Los conceptos de cheque solo aplican a movimientos tipo cheque.");
        if (input.ConceptosCheque.Any(c => c.Trim().Length > 200)) errores.Add("Cada concepto del cheque admite hasta 200 caracteres.");
        if (input.NumeroSolicitud.Trim().Length > 10) errores.Add("El número de solicitud no es válido.");
        var asiento = CxpProcesosRules.ValidarAsiento(input.Asiento, input.Monto);
        if (asiento is not null) errores.Add(asiento);
        return errores.Count == 0 ? null : CxpProcesosRules.Invalido(string.Join(" ", errores));
    }

    /// <summary>
    /// Regla confirmada con la única conciliación histórica (numcon 1): Totcon = balance anterior +
    /// Σdébitos conciliados − Σcréditos conciliados (2,327,306.41 + 5,439,588.89 − 4,865,744.36 = 2,901,150.94).
    /// </summary>
    public static decimal BalanceConciliado(decimal balanceAnterior, IEnumerable<ConciliacionMovimiento> conciliados) =>
        CxpProcesosRules.Redondear(balanceAnterior + conciliados.Sum(m => m.Debito - m.Credito));

    public static Error? ValidarConciliacion(ConciliacionInput input, ConciliacionPreparada preparada)
    {
        var errores = new List<string>();
        if (input.Cuenta <= 0) errores.Add("Seleccione la cuenta bancaria.");
        if (input.Fecha == default) errores.Add("La fecha de la conciliación no es válida.");
        if (preparada.FechaAnterior is { } anterior && input.Fecha.Date <= anterior.Date)
            errores.Add($"La fecha debe ser posterior a la última conciliación ({anterior:dd/MM/yyyy}).");
        if (input.Sucursal <= 0) errores.Add("Seleccione la sucursal.");
        if (input.Lineas.Count == 0) errores.Add("No hay movimientos para conciliar.");
        var disponibles = preparada.Movimientos.Select(m => m.Registro).ToHashSet();
        if (input.Lineas.Any(l => !disponibles.Contains(l.Registro)))
            errores.Add("Hay movimientos que no pertenecen a la cuenta o ya están conciliados.");
        if (input.Lineas.Select(l => l.Registro).Distinct().Count() != input.Lineas.Count)
            errores.Add("Un movimiento aparece más de una vez.");
        if (!input.Lineas.Any(l => l.Conciliado)) errores.Add("Marque al menos un movimiento como conciliado.");
        return errores.Count == 0 ? null : CxpProcesosRules.Invalido(string.Join(" ", errores));
    }
}
