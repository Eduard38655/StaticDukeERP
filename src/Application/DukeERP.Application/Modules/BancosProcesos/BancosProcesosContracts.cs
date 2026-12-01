using DukeERP.Application.Modules.CxpProcesos;

namespace DukeERP.Application.Modules.BancosProcesos;

/// <summary>
/// Proceso 425 (movimientos) y 427 (cheques): pa_ban_registros. El sentido del importe lo define
/// bandbftipos.funtip (1 = entrada/débito a la cuenta, 2 = salida/crédito).
/// </summary>
public sealed record MovimientoBancarioInput
{
    public DateTime Fecha { get; init; }
    public int Cuenta { get; init; }
    public int Tipo { get; init; }
    public decimal Monto { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    public string Nota1 { get; init; } = string.Empty;
    public string Nota2 { get; init; } = string.Empty;
    public string Nota3 { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string NcfModificado { get; init; } = string.Empty;
    public int Suplidor { get; init; }
    public int Sucursal { get; init; }
    public decimal Tasa { get; init; } = 1;
    public decimal RetencionIsr { get; init; }
    public decimal RetencionItbis { get; init; }
    public decimal Capital { get; init; }
    public decimal Interes { get; init; }
    public decimal Comision { get; init; }
    public bool ChequeEndosado { get; init; }
    public string NumeroSolicitud { get; init; } = string.Empty;
    /// <summary>Líneas impresas en el cheque (bandbfchequesConceptos); solo aplica al tipo 1.</summary>
    public IReadOnlyList<string> ConceptosCheque { get; init; } = [];
    public AsientoContableInput? Asiento { get; init; }
}

public sealed record ConciliacionLineaInput
{
    public int Registro { get; init; }
    /// <summary>true = conciliado ('C'); false = queda en tránsito ('T').</summary>
    public bool Conciliado { get; init; }
}

/// <summary>Proceso 428: conciliación bancaria (pa_ban_conciliacion).</summary>
public sealed record ConciliacionInput
{
    public int Cuenta { get; init; }
    public DateTime Fecha { get; init; }
    public decimal BalanceBanco { get; init; }
    public int Sucursal { get; init; }
    public IReadOnlyList<ConciliacionLineaInput> Lineas { get; init; } = [];
}

public sealed record ConciliacionMovimiento(
    int Registro,
    DateTime Fecha,
    decimal NumeroCheque,
    int Tipo,
    string Abreviatura,
    string Descripcion,
    decimal Debito,
    decimal Credito,
    string Estado);

public sealed record ConciliacionPreparada(
    int Cuenta,
    string NumeroCuenta,
    string Banco,
    DateTime? FechaAnterior,
    decimal BalanceAnterior,
    decimal BalanceLibro,
    IReadOnlyList<ConciliacionMovimiento> Movimientos);
