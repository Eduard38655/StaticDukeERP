namespace DukeERP.Infrastructure.Modules.Banks;

internal sealed class OperationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

internal sealed class BanksPageRow
{
    public int Codban { get; set; }
    public string? Desban { get; set; }
    public string? Rncban { get; set; }
    public int Nulo { get; set; }
    public int TotalItems { get; set; }
}

internal sealed class BankTypeRow
{
    public int Codban { get; set; }
    public int Codtip { get; set; }
    public string Destip { get; set; } = string.Empty;
    public int Funtip { get; set; }
    public string Abrtip { get; set; } = string.Empty;
    public int Ncftip { get; set; }
    public decimal Ultsec { get; set; }
    public int Vertip { get; set; }
    public int Nulo { get; set; }
    public string Cuecon { get; set; } = string.Empty;
    public string Tipent { get; set; } = string.Empty;
    public int? Capint { get; set; }
    public int? SuplidorTarjeta { get; set; }
}

internal sealed class BankAccountJoinedRow
{
    public int Codcue { get; set; }
    public string Numcue { get; set; } = string.Empty;
    public int Codban { get; set; }
    public string Descue { get; set; } = string.Empty;
    public string Dircue { get; set; } = string.Empty;
    public string Telcue { get; set; } = string.Empty;
    public string Gercue { get; set; } = string.Empty;
    public int Ultche { get; set; }
    public decimal Balini { get; set; }
    public DateTime Fecini { get; set; }
    public int Forche { get; set; }
    public int Tipcue { get; set; }
    public int Nulo { get; set; }
    public string Cuecon { get; set; } = string.Empty;
    public int? Codtar { get; set; }
    public int? Cuenta { get; set; }
    public int? Orden { get; set; }
    public int? Fornom { get; set; }
    public string? Cuepri { get; set; }
    public string? Desban { get; set; }
    public string? Rncban { get; set; }
    public int BancoNulo { get; set; }
    public int Codmon { get; set; }
    public string? Desmon { get; set; }
    public string Abrmon { get; set; } = string.Empty;
    public decimal Tasmon { get; set; }
    public int? CodigoIso { get; set; }
    public int MonedaNulo { get; set; }
    public int Codtip { get; set; }
    public string Destip { get; set; } = string.Empty;
    public int Funtip { get; set; }
    public string Abrtip { get; set; } = string.Empty;
    public int Ncftip { get; set; }
    public decimal Ultsec { get; set; }
    public int Vertip { get; set; }
    public int TipoNulo { get; set; }
    public string TipoCuecon { get; set; } = string.Empty;
    public string TipoTipent { get; set; } = string.Empty;
    public int? Capint { get; set; }
    public int? SuplidorTarjeta { get; set; }
    public decimal SaldoAcumuladoCuenta { get; set; }
    public decimal SaldoAcumuladoBanco { get; set; }
    public decimal TotalCredito { get; set; }
    public decimal TotalDebito { get; set; }
    public int TotalItems { get; set; }
}