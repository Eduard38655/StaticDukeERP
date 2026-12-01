using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.Banks;

public interface IBanksQueries
{

    Task<PagedResult<BankResult>> GetAllBanksAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<BanksDto>> GetBanksAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BanksDto?> GetBankByIdAsync(int bankId, CancellationToken cancellationToken = default);
    Task<PagedResult<BankAccountsGroup>> GetAccountsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BankAccount?> GetAccountByIdAsync(int accountId, CancellationToken cancellationToken = default);
    Task<PagedResult<TypesBanks>> GetAccountTypesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<TypesBanks?> GetAccountTypeByIdAsync(int typeId, CancellationToken cancellationToken = default);
    Task<PagedResult<BankRegister>> GetRegistersAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BankRegister?> GetRegisterByIdAsync(int registerId, CancellationToken cancellationToken = default);
    Task<PagedResult<TypeCurrency>> GetCurrenciesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<TypeCurrency?> GetCurrencyByIdAsync(int currencyId, CancellationToken cancellationToken = default);
    Task<PagedResult<TypeCards>> GetCardsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<TypeCards?> GetCardByIdAsync(int cardId, CancellationToken cancellationToken = default);

    Task<BankReconciliationPage> GetReconciliationAsync(BankFeatureFilter filter, CancellationToken cancellationToken = default);
    Task<BankReconciliationDetails?> GetReconciliationByIdAsync(int reconciliationId, CancellationToken cancellationToken = default);
    Task<PagedResult<BandbfCuentasDto>> GetInitialBalancesAsync(BankFeatureFilter filter, CancellationToken cancellationToken = default);
    Task<BandbfCuentasDto?> GetInitialBalanceByIdAsync(int accountId, CancellationToken cancellationToken = default);
    Task<PagedResult<CxcDebCreDto>> GetCreditNotesAsync(BankFeatureFilter filter, CancellationToken cancellationToken = default);
    Task<CxcDebCreDto?> GetCreditNoteByIdAsync(string noteId, CancellationToken cancellationToken = default);
    Task<PagedResult<BandbfSolicitudDto>> GetCheckRequestsAsync(BankFeatureFilter filter, CancellationToken cancellationToken = default);
    Task<BankCheckRequestDetails?> GetCheckRequestDetailsAsync(string requestId, CancellationToken cancellationToken = default);
    Task<PagedResult<BankRegister>> GetIssuedChecksAsync(BankFeatureFilter filter, CancellationToken cancellationToken = default);

    /*Modulo Bank*/
    /* Actualizar Bank*/
    Task<(string Message, bool Success)> UpdateBank(
            int bankId,
            BanksDto banks,
         CancellationToken cancellationToken = default);


    /*Eliminar Bank*/
    Task<(string Message, bool Success)> DeleteBank(
        int bankId,
        CancellationToken cancellationToken = default);

    /*Insertar Bank*/
    Task<(string Message, bool Success)> InsertBank(
 BanksDto banks,
  CancellationToken cancellationToken = default);



    /*Modulo Account*/
    /* Actualizar Account*/
    Task<(string Message, bool Success)> UpdateAccount(
        int accountId,
        BankAccount account,
        CancellationToken cancellationToken = default);

    /*Eliminar Account*/
    Task<(string Message, bool Success)> DeleteAccount(
        int accountId,
        CancellationToken cancellationToken = default);

    /*Insertar Account*/
    Task<(string Message, bool Success)> InsertAccount(
     BankAccount account,
    CancellationToken cancellationToken = default);


    /*Tipos de cuentas*/
    /*Actualizar Tipos de cuentas*/
    Task<(string Message, bool Success)> UpdateTypesAccount(
        int typesId,
        TypesBanks types,
        CancellationToken cancellationToken = default);

    /*Eliminar Account*/
    Task<(string Message, bool Success)> DeleteTypesAccount(
        int typesId,
        CancellationToken cancellationToken = default);

    /*Insertar Account*/
    Task<(string Message, bool Success, int? TypeId)> InsertarTypesAccount(
     TypesBanks types,
    CancellationToken cancellationToken = default);

    /*ModuloRegistros*/

    /*Insertar Registros*/

    /*Eliminar Registro*/


    /*Actualizar Registros*/


    /*Modulo Monedas*/
    /*Actualizar Monedas*/
    Task<(string Message, bool Success)> UpdateTypeCurrency(
        int currencyId,
        TypeCurrency currency,
        CancellationToken cancellationToken = default);

    /*Eliminar Monedas*/
    Task<(string Message, bool Success)> DeleteTypeCurrency(
        int currencyId,
        CancellationToken cancellationToken = default);

    /*Insertar Monedas*/
    Task<(string Message, bool Success)> InsertTypeCurrency(
        TypeCurrency currency,
        CancellationToken cancellationToken = default);


    /*Modulo Tipos de Tarjetas*/
    /*Actualizar Tipos de Tarjetas*/
    Task<(string Message, bool Success)> UpdateTargeta(
        int cardsId,
        TypeCards cards,
        CancellationToken cancellationToken = default);

    /*Eliminar Tipos de Tarjetas*/
    Task<(string Message, bool Success)> DeleteTargeta(
        int cardsId,
        CancellationToken cancellationToken = default);

    /*Insertar Tipos de Tarjetas*/
    Task<(string Message, bool Success)> InsertarTargeta(
        TypeCards cards,
        CancellationToken cancellationToken = default);




}
