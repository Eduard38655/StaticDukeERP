using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record BankResult(
    List<BankBalance> BankBalances,
    List<BanksDto> Banks,/*x*/

    List<BankRegister> BankRegisters,
    List<TypesBanks> TypesBanks,/*x*/
    List<BankAccount> BanksAccounts,
    List<TypeCurrency> Currencies
    // List<BankMovement> BankMovements


    );
