import { bankRegisterSchema } from "@/api/Banks";
import { solicitar } from "@/lib/http";
import { z } from "zod";

const nullableDate = z.preprocess(
  (value) => (value === null || value === "" ? null : value),
  z.coerce.date().nullable(),
);
const text = z.preprocess((value) => value ?? "", z.string());

const pageSchema = <T extends z.ZodTypeAny>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.coerce.number(),
    pageSize: z.coerce.number(),
    totalItems: z.coerce.number(),
    totalPages: z.coerce.number(),
  });

export const reconciliationMovementSchema = z.object({
  numreg: z.coerce.number(),
  fecreg: z.coerce.date(),
  codcue: z.coerce.number(),
  numcue: text.nullable(),
  descue: text.nullable(),
  numche: z.coerce.number().nullable(),
  totdeb: z.coerce.number(),
  totcre: z.coerce.number(),
  numcon: z.coerce.number().nullable(),
  feccon: nullableDate,
  estreg: text.nullable(),
  desreg: text.nullable(),
  codtra: text.nullable(),
  isReconciled: z.coerce.boolean(),
});

export const reconciliationResponseSchema = z.object({
  page: pageSchema(reconciliationMovementSchema),
  totals: z.object({
    totalItems: z.coerce.number(),
    totalDebit: z.coerce.number(),
    totalCredit: z.coerce.number(),
    reconciledItems: z.coerce.number(),
    pendingItems: z.coerce.number(),
  }),
});

export const reconciliationDetailsSchema = z.object({
  reconciliation: z.object({
    numcon: z.coerce.number(),
    feccon: z.coerce.date(),
    codcue: z.coerce.number(),
    totcon: z.coerce.number(),
    codusu: z.coerce.number(),
    feccan: z.coerce.date(),
    notcan: text,
    usucan: z.coerce.number(),
    nulo: z.coerce.number(),
    balAnt: z.coerce.number(),
    fecAnt: z.coerce.date(),
    fechaRegistro: nullableDate,
    balanceTransito: z.coerce.number().nullable(),
    balanceLibro: z.coerce.number().nullable(),
    sucursal: z.coerce.number().nullable(),
  }),
  details: z.array(z.object({
    numcon: z.coerce.number(),
    numreg: z.coerce.number(),
    mondeb: z.coerce.number(),
    moncre: z.coerce.number(),
    estreg: text,
    codtip: z.coerce.number(),
    desreg: text,
    numche: z.coerce.number().nullable(),
    nulo: z.coerce.number(),
  })),
});

export const initialBalanceSchema = z.object({
  codcue: z.coerce.number(),
  numcue: text,
  codban: z.coerce.number(),
  descue: text,
  dircue: text,
  telcue: text,
  gercue: text,
  ultche: z.coerce.number(),
  balini: z.coerce.number(),
  fecini: z.coerce.date(),
  forche: z.coerce.number(),
  tipcue: z.coerce.number(),
  nulo: z.coerce.number(),
  cuecon: text,
  codtar: z.coerce.number().nullable(),
  cuenta: z.coerce.number().nullable(),
  orden: z.coerce.number().nullable(),
  fornom: z.coerce.number().nullable(),
  cuepri: z.preprocess((value) => value ?? null, z.string().nullable()),
});

export const creditNoteSchema = z.object({
  numreg: text,
  fecreg: z.coerce.date(),
  numfac: text,
  codcli: z.coerce.number(),
  tipReg: z.coerce.number(),
  horreg: text.nullable(),
  refreg: text,
  conreg: text,
  totitb: z.coerce.number(),
  totreg: z.coerce.number(),
  ncfreg: text,
  ncffac: text,
  codven: z.coerce.number(),
  codusu: z.coerce.number(),
  codtra: text,
  balcli: z.coerce.number(),
  nulo: z.coerce.number(),
  feccan: z.coerce.date(),
  notcan: text,
  usucan: z.coerce.number(),
  tipcre: z.coerce.number(),
  totgra: z.coerce.number(),
  totexe: z.coerce.number(),
  monimp: z.coerce.number(),
  tipdoc: z.coerce.number().nullable(),
  moneda: z.coerce.number().nullable(),
  fechaRegistro: nullableDate,
  tasa: z.coerce.number().nullable(),
  rnccli: z.string().nullable(),
  encfTrackid: z.string().nullable(),
  encfEstatus: z.string().nullable(),
  encfCodigoSeguridad: z.string().nullable(),
  encfFechaFirma: nullableDate,
  fecVenNcf: nullableDate,
  sucursal: z.coerce.number().nullable(),
  totgraesp: z.coerce.number().nullable(),
});

export const checkRequestSchema = z.object({
  numsol: text,
  fecsol: z.coerce.date(),
  codsup: z.coerce.number(),
  horsol: text.nullable(),
  totsol: z.coerce.number(),
  codtra: text.nullable(),
  codusu: z.coerce.number(),
  nulo: z.coerce.number(),
  codcue: z.coerce.number(),
  feccan: z.coerce.date(),
  usucan: z.coerce.number(),
  notcan: text.nullable(),
  consol: text.nullable(),
  nomben: text.nullable(),
  numche: z.coerce.number().nullable(),
  numreg: z.coerce.number(),
  totretisr: z.coerce.number(),
  totretitb: z.coerce.number(),
  tipsol: z.coerce.number().nullable(),
  sucursal: z.coerce.number().nullable(),
});

export const checkRequestDetailSchema = z.object({
  numsol: text,
  numreg: text,
  monpag: z.coerce.number(),
  refreg: text,
  monretitb: z.coerce.number(),
  mondes: z.coerce.number(),
  monretisr: z.coerce.number(),
});

export const checkRequestDetailsSchema = z.object({
  request: checkRequestSchema,
  details: z.array(checkRequestDetailSchema),
});

const initialBalancePage = pageSchema(initialBalanceSchema);
const creditNotePage = pageSchema(creditNoteSchema);
const checkRequestPage = pageSchema(checkRequestSchema);
const issuedCheckPage = pageSchema(bankRegisterSchema);

export type BankFeaturePage<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};
export type BankFeatureFilterParams = {
  dateFrom?: string;
  dateTo?: string;
  accountId?: number;
  bankId?: number;
  customerId?: number;
  requesterId?: number;
  status?: number;
  search?: string;
  minAmount?: number;
  maxAmount?: number;
  page: number;
  pageSize: number;
  sortBy?: string;
  sortDirection?: "asc" | "desc";
};
export type ReconciliationResponse = z.infer<typeof reconciliationResponseSchema>;
export type ReconciliationMovement = z.infer<typeof reconciliationMovementSchema>;
export type ReconciliationDetails = z.infer<typeof reconciliationDetailsSchema>;
export type InitialBalance = z.infer<typeof initialBalanceSchema>;
export type CreditNote = z.infer<typeof creditNoteSchema>;
export type CheckRequest = z.infer<typeof checkRequestSchema>;
export type CheckRequestDetail = z.infer<typeof checkRequestDetailSchema>;
export type CheckRequestDetails = z.infer<typeof checkRequestDetailsSchema>;
export type IssuedCheck = z.infer<typeof bankRegisterSchema>;

const getPage = <T>(
  url: string,
  schema: z.ZodType<T>,
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
): Promise<T> =>
  solicitar<T>({ method: "GET", url, params: filters, signal }, schema);

export const getBankReconciliation = (
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/reconciliation",
    reconciliationResponseSchema,
    filters,
    signal,
  );

export const getBankReconciliationById = (
  reconciliationId: number,
  signal?: AbortSignal,
) =>
  solicitar(
    {
      method: "GET",
      url: `/api/banks/reconciliation/${reconciliationId}`,
      signal,
    },
    reconciliationDetailsSchema,
  );

export const getBankInitialBalances = (
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
) =>
  getPage(
    "/api/banks/initial-balances",
    initialBalancePage,
    filters,
    signal,
  );

export const getBankInitialBalanceById = (
  accountId: number,
  signal?: AbortSignal,
) =>
  solicitar(
    {
      method: "GET",
      url: `/api/banks/initial-balances/${accountId}`,
      signal,
    },
    initialBalanceSchema,
  );

export const getBankCreditNotes = (
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
) =>
  getPage("/api/banks/credit-notes", creditNotePage, filters, signal);

export const getBankCreditNoteById = (
  noteId: string,
  signal?: AbortSignal,
) =>
  solicitar(
    {
      method: "GET",
      url: `/api/banks/credit-notes/${encodeURIComponent(noteId)}`,
      signal,
    },
    creditNoteSchema,
  );

export const getBankCheckRequests = (
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
) =>
  getPage("/api/banks/check-requests", checkRequestPage, filters, signal);

export const getBankCheckRequestDetails = (
  requestId: string,
  signal?: AbortSignal,
) =>
  solicitar(
    {
      method: "GET",
      url: `/api/banks/check-requests/${encodeURIComponent(requestId)}/details`,
      signal,
    },
    checkRequestDetailsSchema,
  );

export const getBankIssuedChecks = (
  filters: BankFeatureFilterParams,
  signal?: AbortSignal,
) => getPage("/api/banks/checks", issuedCheckPage, filters, signal);
