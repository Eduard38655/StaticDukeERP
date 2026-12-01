namespace DukeERP.Application.Modules.Banks;

public sealed record BankAccountsGroup(
    List<BanksDto> Banco,
    List<BankAccount> Cuentas,
    List<TypesBanks> TiposCuentas,
    List<TypeCurrency> Monedas,
    BankBalance Balance);
