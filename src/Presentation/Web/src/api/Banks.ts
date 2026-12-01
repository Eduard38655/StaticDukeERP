import { solicitar } from "@/lib/http";
import { z } from "zod";

const paginaSchema = <T extends z.ZodTypeAny>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.coerce.number(),
    pageSize: z.coerce.number(),
    totalItems: z.coerce.number(),
    totalPages: z.coerce.number(),
  });

const texto = z.preprocess((value) => value ?? "", z.string());
const fechaOpcional = z.preprocess(
  (value) => (value === null || value === "" ? null : value),
  z.coerce.date().nullable(),
);

export const bankSchema = z.object({
  codban: z.coerce.number(),
  desban: z.string().nullable(),
  rncban: z.string().nullable(),
  nulo: z.coerce.number(),
});

export const bankAccountSchema = z.object({
  codcue: z.coerce.number(),
  numcue: texto,
  codban: z.coerce.number(),
  descue: texto,
  dircue: texto,
  telcue: texto,
  gercue: texto,
  ultche: z.coerce.number(),
  balini: z.coerce.number(),
  fecini: z.coerce.date(),
  forche: z.coerce.number(),
  tipcue: z.coerce.number(),
  nulo: z.coerce.number(),
  cuecon: texto,
  codtar: z.coerce.number().nullable(),
  cuenta: z.coerce.number().nullable(),
  orden: z.coerce.number().nullable(),
  fornom: z.coerce.number().nullable(),
  cuepri: z.preprocess((value) => value ?? null, z.string().nullable()),
});

export const accountTypeSchema = z.object({
  codtip: z.coerce.number(),
  destip: texto,
  funtip: z.coerce.number(),
  abrtip: texto,
  ncftip: z.coerce.number(),
  ultsec: z.coerce.number(),
  vertip: z.coerce.number(),
  nulo: z.coerce.number(),
  cuecon: texto,
  tipent: texto,
  capint: z.coerce.number().nullable(),
  suplidorTarjeta: z.coerce.number().nullable(),
});

export const bankRegisterSchema = z.object({
  numreg: z.coerce.number(),
  fecreg: z.coerce.date(),
  numche: z.coerce.number().nullable(),
  codcue: z.coerce.number(),
  numcue: texto.nullable(),
  descue: texto.nullable(),
  banco: texto.nullable(),
  codtip: z.coerce.number(),
  totdeb: z.coerce.number(),
  totcre: z.coerce.number(),
  impche: z.coerce.number(),
  notre1: texto,
  notre2: texto,
  notre3: texto,
  nulo: z.coerce.number(),
  codtra: texto,
  ncfreg: texto,
  feccan: fechaOpcional,
  notcan: texto,
  usucan: z.coerce.number(),
  estreg: texto,
  marcar: z.coerce.number(),
  regini: z.coerce.number(),
  proceso: z.coerce.number(),
  codusu: z.coerce.number(),
  ncfmod: texto,
  totcap: z.coerce.number().nullable(),
  totint: z.coerce.number().nullable(),
  cheend: z.coerce.number().nullable(),
  totretisr: z.coerce.number().nullable(),
  totretitb: z.coerce.number().nullable(),
  sucursal: z.coerce.number().nullable(),
  tipent: texto,
  desreg: texto,
  tasa: z.coerce.number().nullable(),
  totcom: z.coerce.number().nullable(),
  codsup: z.coerce.number().nullable(),
  fechaRegistro: fechaOpcional,
});

export const currencySchema = z.object({
  codmon: z.coerce.number(),
  desmon: z.string().nullable(),
  abrmon: texto,
  tasmon: z.coerce.number(),
  codigoIso: z.coerce.number().nullable(),
  nulo: z.coerce.number(),
});

export const cardSchema = z.object({
  codtar: z.coerce.number(),
  destar: z.string().nullable(),
  nulo: z.coerce.number(),
});

export const operationResponseSchema = z.object({
  message: z.string(),
  success: z.coerce.boolean(),
});

export const bankBalanceSchema = z.object({
  idBanco: z.coerce.number(),
  saldoAcumuladoCuenta: z.coerce.number(),
  saldoAcumuladoBanco: z.coerce.number(),
  totalCredito: z.coerce.number(),
  totalDebito: z.coerce.number(),
});

export const bankResultSchema = z.object({
  bankBalances: z.array(bankBalanceSchema),
  banks: z.array(bankSchema),
  bankRegisters: z.array(bankRegisterSchema),
  typesBanks: z.array(accountTypeSchema),
  banksAccounts: z.array(bankAccountSchema),
  currencies: z.array(currencySchema),
});

export const bankAccountsGroupSchema = z.object({
  banco: z.array(bankSchema),
  cuentas: z.array(bankAccountSchema),
  tiposCuentas: z.array(accountTypeSchema),
  monedas: z.array(currencySchema),
  balance: bankBalanceSchema,
});

export const bankPaginaSchema = paginaSchema(bankSchema);
export const bankAccountPaginaSchema = paginaSchema(bankAccountSchema);
export const accountTypePaginaSchema = paginaSchema(accountTypeSchema);
export const bankRegisterPaginaSchema = paginaSchema(bankRegisterSchema);
export const currencyPaginaSchema = paginaSchema(currencySchema);
export const cardPaginaSchema = paginaSchema(cardSchema);
export const bankResultPaginaSchema = paginaSchema(bankResultSchema);
export const bankAccountsGroupPaginaSchema = paginaSchema(
  bankAccountsGroupSchema,
);

export type Bank = z.infer<typeof bankSchema>;
export type BankAccount = z.infer<typeof bankAccountSchema>;
export type AccountType = z.infer<typeof accountTypeSchema>;
export type BankRegister = z.infer<typeof bankRegisterSchema>;
export type Currency = z.infer<typeof currencySchema>;
export type Card = z.infer<typeof cardSchema>;
export type OperationResponse = z.infer<typeof operationResponseSchema>;
export type PaginaBank = z.infer<typeof bankPaginaSchema>;
export type PaginaBankAccount = z.infer<typeof bankAccountPaginaSchema>;
export type PaginaAccountType = z.infer<typeof accountTypePaginaSchema>;
export type PaginaBankRegister = z.infer<typeof bankRegisterPaginaSchema>;
export type PaginaCurrency = z.infer<typeof currencyPaginaSchema>;
export type PaginaCard = z.infer<typeof cardPaginaSchema>;
export type PaginaBankResult = z.infer<typeof bankResultPaginaSchema>;
export type PaginaBankAccountsGroup = z.infer<
  typeof bankAccountsGroupPaginaSchema
>;

const getPage = <T>(
  url: string,
  schema: z.ZodType<T>,
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<T> =>
  solicitar(
    { method: "GET", url, params: { search, page, pageSize }, signal },
    schema,
  );

export const getBanks = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/get-all-banks",
    bankPaginaSchema,
    search,
    page,
    pageSize,
    signal,
  );
export const getBankById = (bankId: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/banks/${bankId}`, signal }, bankSchema);

export const getBankAccounts = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/accounts",
    bankAccountsGroupPaginaSchema,
    search,
    page,
    pageSize,
    signal,
  );

export const getBankAccountById = (accountId: number, signal?: AbortSignal) =>
  solicitar(
    { method: "GET", url: `/api/banks/accounts/${accountId}`, signal },
    bankAccountSchema,
  );
export const getAccountTypes = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/account-types",
    accountTypePaginaSchema,
    search,
    page,
    pageSize,
    signal,
  );
export const getAccountTypeById = (typeId: number, signal?: AbortSignal) =>
  solicitar(
    { method: "GET", url: `/api/banks/account-types/${typeId}`, signal },
    accountTypeSchema,
  );
export const getBankRegisters = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/registers",
    bankRegisterPaginaSchema,
    search,
    page,
    pageSize,
    signal,
  );
export const getBankRegisterById = (registerId: number, signal?: AbortSignal) =>
  solicitar(
    { method: "GET", url: `/api/banks/registers/${registerId}`, signal },
    bankRegisterSchema,
  );
export const getCurrencies = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/currencies",
    currencyPaginaSchema,
    search,
    page,
    pageSize,
    signal,
  );
export const getCurrencyById = (currencyId: number, signal?: AbortSignal) =>
  solicitar(
    { method: "GET", url: `/api/banks/currencies/${currencyId}`, signal },
    currencySchema,
  );
export const getCards = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) =>
  getPage("/api/banks/cards", cardPaginaSchema, search, page, pageSize, signal);

export const getCardById = (cardId: number, signal?: AbortSignal) =>
  solicitar(
    { method: "GET", url: `/api/banks/cards/${cardId}`, signal },
    cardSchema,
  );

export const updateBank = (
  bankId: number,
  bank: Bank,

  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "PUT",
      url: `/api/banks/update-bank/${bankId}`,
      data: bank,
      signal,
    },
    operationResponseSchema,
  );

export const createBank = (
  bank: Bank,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    { method: "POST", url: "/api/banks/insert-bank", data: bank, signal },
    operationResponseSchema,
  );

export const deleteBank = (
  bankId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    { method: "DELETE", url: `/api/banks/${bankId}`, signal },
    operationResponseSchema,
  );

export const updateBankAccount = (
  accountId: number,
  account: BankAccount,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "PUT",
      url: `/api/banks/accounts/${accountId}`,
      data: account,
      signal,
    },
    operationResponseSchema,
  );

export const updateAccountType = (
  typeId: number,
  accountType: AccountType,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "PUT",
      url: `/api/banks/account-types/${typeId}`,
      data: accountType,
      signal,
    },
    operationResponseSchema,
  );

export const updateCurrency = (
  currencyId: number,
  currency: Currency,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "PUT",
      url: `/api/banks/currencies/${currencyId}`,
      data: currency,
      signal,
    },
    operationResponseSchema,
  );

export const createCurrency = (
  currency: Currency,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    { method: "POST", url: "/api/banks/currencies", data: currency, signal },
    operationResponseSchema,
  );

export const deleteCurrency = (
  currencyId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    { method: "DELETE", url: `/api/banks/currencies/${currencyId}`, signal },
    operationResponseSchema,
  );

export const updateCard = (
  cardId: number,
  card: Card,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "PUT",
      url: `/api/banks/cards/${cardId}`,
      data: card,
      signal,
    },
    operationResponseSchema,
  );

export const deleteCard = (
  cardId: number,
  card?: Card,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "DELETE",
      url: `/api/banks/delete-targeta/${cardId}`,
      data: card,
      signal,
    },
    operationResponseSchema,
  );

export const insertCard = (
  card: Card,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "POST",
      url: `/api/banks/insert-targeta`,
      data: card,
      signal,
    },
    operationResponseSchema,
  );

export const createBankAccount = (
  account: BankAccount,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    {
      method: "POST",
      url: "/api/banks/insert-account",
      data: account,
      signal,
    },
    operationResponseSchema,
  );

export const deleteBankAccount = (
  accountId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> =>
  solicitar(
    { method: "DELETE", url: `/api/banks/accounts/${accountId}`, signal },
    operationResponseSchema,
  );
