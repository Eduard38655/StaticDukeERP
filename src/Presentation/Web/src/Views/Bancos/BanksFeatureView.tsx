import { getBankAccounts, type Bank, type BankAccount } from "@/api/Banks";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice } from "@/components/ui/StatusViews";
import { useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import {
  getBankCheckRequestDetails,
  getBankCheckRequests,
  getBankCreditNoteById,
  getBankCreditNotes,
  getBankInitialBalanceById,
  getBankInitialBalances,
  getBankIssuedChecks,
  getBankReconciliation,
  getBankReconciliationById,
  type BankFeatureFilterParams,
  type BankFeaturePage,
  type CheckRequest,
  type CheckRequestDetails,
  type CreditNote,
  type InitialBalance,
  type IssuedCheck,
  type ReconciliationDetails,
  type ReconciliationResponse,
} from "./api/BanksFeatures";

type Feature = "reconciliation" | "initial-balances" | "credit-notes" | "check-requests" | "checks";
type FeatureResponse =
  | { feature: "reconciliation"; page: ReconciliationResponse["page"]; totals: ReconciliationResponse["totals"] }
  | { feature: "initial-balances"; page: BankFeaturePage<InitialBalance> }
  | { feature: "credit-notes"; page: BankFeaturePage<CreditNote> }
  | { feature: "check-requests"; page: BankFeaturePage<CheckRequest> }
  | { feature: "checks"; page: BankFeaturePage<IssuedCheck> };
type RecordDetails =
  | { feature: "reconciliation"; value: ReconciliationDetails }
  | { feature: "initial-balances"; value: InitialBalance }
  | { feature: "credit-notes"; value: CreditNote };

type Filters = {
  dateFrom: string;
  dateTo: string;
  accountId: string;
  bankId: string;
  customerId: string;
  requesterId: string;
  status: string;
  search: string;
  minAmount: string;
  maxAmount: string;
  sortBy: string;
  sortDirection: "asc" | "desc";
};

const emptyFilters = (): Filters => ({
  dateFrom: "",
  dateTo: "",
  accountId: "",
  bankId: "",
  customerId: "",
  requesterId: "",
  status: "",
  search: "",
  minAmount: "",
  maxAmount: "",
  sortBy: "date",
  sortDirection: "desc",
});

const money = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
  minimumFractionDigits: 2,
});
const date = new Intl.DateTimeFormat("es-DO");
const dateLabel = (value: Date | string | null | undefined) => {
  if (!value) return "—";
  const parsed = value instanceof Date ? value : new Date(value);
  return Number.isNaN(parsed.getTime()) ? "—" : date.format(parsed);
};
const textLabel = (value: string | null | undefined) => value?.trim() || "—";
const titles: Record<Feature, { title: string; description: string }> = {
  reconciliation: {
    title: "Conciliación bancaria",
    description: "Consulta los movimientos internos y su estado de conciliación registrado.",
  },
  "initial-balances": {
    title: "Balance inicial",
    description: "Consulta el balance y la fecha inicial definidos para cada cuenta bancaria.",
  },
  "credit-notes": {
    title: "Notas de crédito NCF",
    description: "Consulta documentos de crédito identificados por su tipo de NCF.",
  },
  "check-requests": {
    title: "Solicitudes de cheques",
    description: "Consulta las solicitudes y sus detalles sin cambiar su flujo de aprobación.",
  },
  checks: {
    title: "Cheques emitidos",
    description: "Consulta los movimientos bancarios que tienen un número de cheque emitido.",
  },
};

const filterOptions: Record<Feature, {
  dates: boolean;
  account: boolean;
  bank: boolean;
  status: boolean;
  amount: boolean;
  customer: boolean;
  requester: boolean;
  searchPlaceholder: string;
  sortOptions: Array<{ value: string; label: string }>;
}> = {
  reconciliation: {
    dates: true,
    account: true,
    bank: false,
    status: true,
    amount: true,
    customer: false,
    requester: false,
    searchPlaceholder: "Movimiento, cheque, descripción o referencia",
    sortOptions: [
      { value: "date", label: "Fecha" },
      { value: "number", label: "Número de movimiento" },
      { value: "amount", label: "Importe" },
    ],
  },
  "initial-balances": {
    dates: true,
    account: true,
    bank: true,
    status: true,
    amount: true,
    customer: false,
    requester: false,
    searchPlaceholder: "Código, cuenta o descripción",
    sortOptions: [
      { value: "account", label: "Cuenta" },
      { value: "date", label: "Fecha" },
      { value: "amount", label: "Balance" },
    ],
  },
  "credit-notes": {
    dates: true,
    account: false,
    bank: false,
    status: true,
    amount: true,
    customer: true,
    requester: false,
    searchPlaceholder: "Documento, referencia, NCF o cliente",
    sortOptions: [
      { value: "date", label: "Fecha" },
      { value: "number", label: "Documento" },
      { value: "amount", label: "Importe" },
    ],
  },
  "check-requests": {
    dates: true,
    account: true,
    bank: false,
    status: true,
    amount: true,
    customer: false,
    requester: true,
    searchPlaceholder: "Solicitud, beneficiario, concepto o suplidor",
    sortOptions: [
      { value: "date", label: "Fecha" },
      { value: "number", label: "Solicitud" },
      { value: "amount", label: "Importe" },
    ],
  },
  checks: {
    dates: true,
    account: true,
    bank: false,
    status: true,
    amount: true,
    customer: false,
    requester: false,
    searchPlaceholder: "Cheque, movimiento, referencia o descripción",
    sortOptions: [
      { value: "date", label: "Fecha" },
      { value: "number", label: "Número de cheque" },
      { value: "amount", label: "Importe" },
    ],
  },
};

async function cargarCatalogosCuenta(
  signal: AbortSignal,
): Promise<{ accounts: BankAccount[]; banks: Bank[] }> {
  const firstPage = await getBankAccounts("", 1, 100, signal);
  const groups = [...firstPage.items];
  for (let page = 2; page <= firstPage.totalPages; page += 1) {
    const response = await getBankAccounts("", page, 100, signal);
    groups.push(...response.items);
  }
  const banks = new Map<number, Bank>();
  groups.forEach((group) => group.banco.forEach((bank) => banks.set(bank.codban, bank)));
  return {
    accounts: groups.flatMap((group) => group.cuentas),
    banks: [...banks.values()],
  };
}

function toQueryFilters(filters: Filters, page: number): BankFeatureFilterParams {
  const query: BankFeatureFilterParams = {
    page,
    pageSize: 25,
    sortBy: filters.sortBy,
    sortDirection: filters.sortDirection,
  };
  if (filters.dateFrom) query.dateFrom = filters.dateFrom;
  if (filters.dateTo) query.dateTo = filters.dateTo;
  if (filters.accountId) query.accountId = Number(filters.accountId);
  if (filters.bankId) query.bankId = Number(filters.bankId);
  if (filters.customerId) query.customerId = Number(filters.customerId);
  if (filters.requesterId) query.requesterId = Number(filters.requesterId);
  if (filters.status) query.status = Number(filters.status);
  if (filters.search.trim()) query.search = filters.search.trim();
  if (filters.minAmount) query.minAmount = Number(filters.minAmount);
  if (filters.maxAmount) query.maxAmount = Number(filters.maxAmount);
  return query;
}

function FilterField({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) {
  return (
    <label className="grid gap-1 text-sm">
      <span className="font-medium text-foreground">{label}</span>
      {children}
    </label>
  );
}

function BankFeatureView({ feature }: { feature: Feature }) {
  const [draft, setDraft] = useState<Filters>(emptyFilters);
  const [applied, setApplied] = useState<Filters>(emptyFilters);
  const [page, setPage] = useState(1);
  const [data, setData] = useState<FeatureResponse | null>(null);
  const [accounts, setAccounts] = useState<BankAccount[]>([]);
  const [banks, setBanks] = useState<Bank[]>([]);
  const [loading, setLoading] = useState(false);
  const [accountsError, setAccountsError] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [reload, setReload] = useState(0);
  const [filterError, setFilterError] = useState<string | null>(null);
  const [selectedRequest, setSelectedRequest] = useState<CheckRequestDetails | null>(null);
  const [requestDetailsError, setRequestDetailsError] = useState<string | null>(null);
  const [loadingRequestDetails, setLoadingRequestDetails] = useState(false);
  const [selectedRecord, setSelectedRecord] = useState<RecordDetails | null>(null);
  const [recordDetailsError, setRecordDetailsError] = useState<string | null>(null);
  const [loadingRecordDetails, setLoadingRecordDetails] = useState(false);
  const detailRequest = useRef<AbortController | null>(null);
  const config = filterOptions[feature];
  const heading = titles[feature];

  useEffect(() => {
    if (!config.account && !config.bank) return;
    const controller = new AbortController();
    setAccountsError(null);
    void cargarCatalogosCuenta(controller.signal)
      .then(({ accounts: loadedAccounts, banks: loadedBanks }) => {
        setAccounts(loadedAccounts);
        setBanks(loadedBanks);
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setAccountsError(
            reason instanceof Error ? reason.message : "No se pudieron cargar las cuentas bancarias.",
          );
        }
      });
    return () => controller.abort();
  }, [config.account, config.bank]);

  useEffect(() => () => detailRequest.current?.abort(), []);

  useEffect(() => {
    const controller = new AbortController();
    const query = toQueryFilters(applied, page);
    setLoading(true);
    setError(null);
    setData(null);

    const load = async (): Promise<FeatureResponse> => {
      switch (feature) {
        case "reconciliation": {
          const value = await getBankReconciliation(query, controller.signal);
          return { feature, page: value.page, totals: value.totals };
        }
        case "initial-balances":
          return {
            feature,
            page: await getBankInitialBalances(query, controller.signal),
          };
        case "credit-notes":
          return {
            feature,
            page: await getBankCreditNotes(query, controller.signal),
          };
        case "check-requests":
          return {
            feature,
            page: await getBankCheckRequests(query, controller.signal),
          };
        case "checks":
          return {
            feature,
            page: await getBankIssuedChecks(query, controller.signal),
          };
      }
    };

    void load()
      .then((result) => setData(result))
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setError(reason instanceof Error ? reason : new Error("No se pudieron cargar los datos bancarios."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [applied, feature, page, reload]);

  const pagina = useMemo(() => {
    if (!data || data.feature !== feature) return null;
    return data.page;
  }, [data, feature]);

  const actualizarDraft = (key: keyof Filters, value: string) => {
    setDraft((current) => ({ ...current, [key]: value }));
  };

  const aplicarFiltros = () => {
    if (draft.dateFrom && draft.dateTo && draft.dateFrom > draft.dateTo) {
      setFilterError("La fecha inicial no puede ser posterior a la fecha final.");
      return;
    }
    const minAmount = draft.minAmount ? Number(draft.minAmount) : null;
    const maxAmount = draft.maxAmount ? Number(draft.maxAmount) : null;
    if (
      (minAmount !== null && !Number.isFinite(minAmount)) ||
      (maxAmount !== null && !Number.isFinite(maxAmount))
    ) {
      setFilterError("Los importes deben ser números válidos.");
      return;
    }
    if (minAmount !== null && maxAmount !== null && minAmount > maxAmount) {
      setFilterError("El importe mínimo no puede superar el importe máximo.");
      return;
    }
    const numericFields = [
      ["accountId", draft.accountId],
      ["bankId", draft.bankId],
      ["customerId", draft.customerId],
      ["requesterId", draft.requesterId],
      ["status", draft.status],
    ] as const;
    if (numericFields.some(([, value]) => value && !Number.isInteger(Number(value)))) {
      setFilterError("Los códigos de cuenta, banco, cliente, solicitante y estado deben ser enteros.");
      return;
    }

    setFilterError(null);
    detailRequest.current?.abort();
    setSelectedRequest(null);
    setRequestDetailsError(null);
    setLoadingRequestDetails(false);
    setSelectedRecord(null);
    setRecordDetailsError(null);
    setLoadingRecordDetails(false);
    setApplied({ ...draft });
    setPage(1);
  };

  const limpiarFiltros = () => {
    detailRequest.current?.abort();
    setDraft(emptyFilters());
    setApplied(emptyFilters());
    setFilterError(null);
    setSelectedRequest(null);
    setRequestDetailsError(null);
    setLoadingRequestDetails(false);
    setSelectedRecord(null);
    setRecordDetailsError(null);
    setLoadingRecordDetails(false);
    setPage(1);
  };

  const verDetalleSolicitud = async (requestId: string) => {
    detailRequest.current?.abort();
    const controller = new AbortController();
    detailRequest.current = controller;
    setSelectedRequest(null);
    setRequestDetailsError(null);
    setLoadingRequestDetails(true);
    try {
      setSelectedRequest(await getBankCheckRequestDetails(requestId, controller.signal));
    } catch (reason) {
      if (!controller.signal.aborted) {
        setRequestDetailsError(
          reason instanceof Error ? reason.message : "No se pudo cargar el detalle de la solicitud.",
        );
      }
    } finally {
      if (!controller.signal.aborted) setLoadingRequestDetails(false);
    }
  };

  const verDetalleRegistro = async (recordId: string | number) => {
    detailRequest.current?.abort();
    const controller = new AbortController();
    detailRequest.current = controller;
    setSelectedRequest(null);
    setRequestDetailsError(null);
    setSelectedRecord(null);
    setRecordDetailsError(null);
    setLoadingRecordDetails(true);
    try {
      switch (feature) {
        case "reconciliation":
          setSelectedRecord({
            feature,
            value: await getBankReconciliationById(Number(recordId), controller.signal),
          });
          break;
        case "initial-balances":
          setSelectedRecord({
            feature,
            value: await getBankInitialBalanceById(Number(recordId), controller.signal),
          });
          break;
        case "credit-notes":
          setSelectedRecord({
            feature,
            value: await getBankCreditNoteById(String(recordId), controller.signal),
          });
          break;
      }
    } catch (reason) {
      if (!controller.signal.aborted) {
        setRecordDetailsError(
          reason instanceof Error ? reason.message : "No se pudo cargar el detalle.",
        );
      }
    } finally {
      if (!controller.signal.aborted) setLoadingRecordDetails(false);
    }
  };

  const filas = () => {
    if (!data || data.feature !== feature) return null;
    switch (data.feature) {
      case "reconciliation":
        return data.page.items.map((movement) => (
          <tr key={movement.numreg}>
            <td>{dateLabel(movement.fecreg)}</td>
            <td>{movement.numreg}</td>
            <td>{movement.numche ?? "—"}</td>
            <td>{movement.numcue?.trim() || movement.codcue}</td>
            <td>{textLabel(movement.desreg)}</td>
            <td className="text-right">{money.format(movement.totdeb)}</td>
            <td className="text-right">{money.format(movement.totcre)}</td>
            <td>{movement.isReconciled ? "Conciliado" : "Pendiente"}</td>
            <td>{textLabel(movement.estreg)}</td>
            <td>
              {movement.numcon !== null && (
                <button
                  type="button"
                  className="rounded-lg border border-border px-3 py-1.5 text-sm hover:bg-muted pointer-coarse:min-h-11"
                  onClick={() => {
                    if (movement.numcon !== null) {
                      void verDetalleRegistro(movement.numcon);
                    }
                  }}
                >
                  Ver detalle
                </button>
              )}
            </td>
          </tr>
        ));
      case "initial-balances":
        return data.page.items.map((account) => (
          <tr key={account.codcue}>
            <td>{account.codcue}</td>
            <td>{account.numcue.trim()}</td>
            <td>{account.descue.trim()}</td>
            <td>{account.codban}</td>
            <td>{dateLabel(account.fecini)}</td>
            <td className="text-right">{money.format(account.balini)}</td>
            <td>{account.nulo}</td>
            <td>
              <button
                type="button"
                className="rounded-lg border border-border px-3 py-1.5 text-sm hover:bg-muted pointer-coarse:min-h-11"
                onClick={() => void verDetalleRegistro(account.codcue)}
              >
                Ver detalle
              </button>
            </td>
          </tr>
        ));
      case "credit-notes":
        return data.page.items.map((note) => (
          <tr key={note.numreg}>
            <td>{dateLabel(note.fecreg)}</td>
            <td>{note.numreg.trim()}</td>
            <td>{note.numfac.trim()}</td>
            <td>{note.ncfreg.trim()}</td>
            <td>{note.ncffac.trim()}</td>
            <td>{note.codcli}</td>
            <td>{note.tipReg}</td>
            <td className="text-right">{money.format(note.totreg)}</td>
            <td className="text-right">{money.format(note.totitb)}</td>
            <td>{note.nulo}</td>
            <td>
              <button
                type="button"
                className="rounded-lg border border-border px-3 py-1.5 text-sm hover:bg-muted pointer-coarse:min-h-11"
                onClick={() => void verDetalleRegistro(note.numreg.trim())}
              >
                Ver detalle
              </button>
            </td>
          </tr>
        ));
      case "check-requests":
        return data.page.items.map((request) => (
          <tr key={request.numsol}>
            <td>{request.numsol.trim()}</td>
            <td>{dateLabel(request.fecsol)}</td>
            <td>{request.codcue}</td>
            <td>{request.codsup}</td>
            <td>{textLabel(request.nomben)}</td>
            <td>{textLabel(request.consol)}</td>
            <td className="text-right">{money.format(request.totsol)}</td>
            <td>{request.nulo}</td>
            <td>{request.numche ?? "—"}</td>
            <td>
              <button
                type="button"
                className="rounded-lg border border-border px-3 py-1.5 text-sm hover:bg-muted pointer-coarse:min-h-11"
                onClick={() => void verDetalleSolicitud(request.numsol)}
              >
                Ver detalle
              </button>
            </td>
          </tr>
        ));
      case "checks":
        return data.page.items.map((check) => (
          <tr key={check.numreg}>
            <td>{check.numche ?? "—"}</td>
            <td>{dateLabel(check.fecreg)}</td>
            <td>{check.codcue}</td>
            <td>{check.codsup ?? "—"}</td>
            <td>{textLabel(check.desreg ?? check.notre1)}</td>
            <td className="text-right">{money.format(check.totdeb)}</td>
            <td className="text-right">{money.format(check.totcre)}</td>
            <td>{check.nulo}</td>
            <td>{textLabel(check.estreg)}</td>
          </tr>
        ));
    }
  };

  const encabezados: Record<Feature, string[]> = {
    reconciliation: ["Fecha", "Movimiento", "Cheque", "Cuenta", "Descripción", "Débito", "Crédito", "Conciliación", "Código de estado", "Detalle"],
    "initial-balances": ["Código", "Número de cuenta", "Descripción", "Banco", "Fecha inicial", "Balance inicial", "Estado", "Detalle"],
    "credit-notes": ["Fecha", "Documento", "Factura", "NCF", "NCF de factura", "Cliente", "Tipo", "Importe", "ITBIS", "Estado", "Detalle"],
    "check-requests": ["Solicitud", "Fecha", "Cuenta", "Suplidor", "Beneficiario", "Concepto", "Importe", "Estado", "Cheque", "Detalle"],
    checks: ["Cheque", "Fecha", "Cuenta", "Código suplidor", "Descripción", "Débito", "Crédito", "Estado", "Código de estado"],
  };

  return (
    <section aria-labelledby="banks-feature-title" className="space-y-4">
      <header>
        <h1 id="banks-feature-title" className="text-xl font-semibold tracking-[-0.02em] sm:text-[1.4rem]">{heading.title}</h1>
        <p className="mt-1 text-sm text-muted-foreground">{heading.description}</p>
      </header>

      {feature === "reconciliation" && (
        <p className="rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-950">
          La base actual contiene movimientos internos y conciliaciones registradas, pero no una fuente de estados de cuenta importados.
          Por eso esta pantalla compara el registro interno con sus vínculos de conciliación; no calcula diferencias contra el banco ni crea conciliaciones.
        </p>
      )}

      <div className="grid gap-3 rounded-2xl border border-border bg-card p-4 sm:grid-cols-2 lg:grid-cols-4">
        <FilterField label="Buscar">
          <input
            type="search"
            value={draft.search}
            onChange={(event) => actualizarDraft("search", event.target.value)}
            placeholder={config.searchPlaceholder}
            className="rounded-lg border border-border bg-background px-3 py-2"
          />
        </FilterField>
        {config.dates && (
          <>
            <FilterField label="Fecha inicial">
              <input
                type="date"
                value={draft.dateFrom}
                onChange={(event) => actualizarDraft("dateFrom", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              />
            </FilterField>
            <FilterField label="Fecha final">
              <input
                type="date"
                value={draft.dateTo}
                onChange={(event) => actualizarDraft("dateTo", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              />
            </FilterField>
          </>
        )}
        {config.account && (
          <SearchableSelect
            label="Cuenta bancaria"
            placeholder="Todas las cuentas"
            value={draft.accountId}
            sheet={{ title: "Cuenta bancaria", touch: true }}
            options={[{ value: "", text: "Todas las cuentas" }, ...accounts.map((account) => ({
              value: String(account.codcue),
              text: `${account.numcue.trim()} · ${account.descue.trim()}`,
            }))]}
            onChange={(value) => actualizarDraft("accountId", value)}
          />
        )}
        {config.bank && (
          <SearchableSelect
            label="Banco"
            placeholder="Todos los bancos"
            value={draft.bankId}
            sheet={{ title: "Banco", touch: true }}
            options={[{ value: "", text: "Todos los bancos" }, ...banks.map((bank) => ({
              value: String(bank.codban),
              text: `${bank.desban?.trim() || "Banco"} · ${bank.codban}`,
            }))]}
            onChange={(value) => actualizarDraft("bankId", value)}
          />
        )}
        {config.customer && (
          <FilterField label="Código de cliente">
            <input
              type="number"
              min="1"
              value={draft.customerId}
              onChange={(event) => actualizarDraft("customerId", event.target.value)}
              className="rounded-lg border border-border bg-background px-3 py-2"
            />
          </FilterField>
        )}
        {config.requester && (
          <FilterField label="Código de solicitante">
            <input
              type="number"
              min="1"
              value={draft.requesterId}
              onChange={(event) => actualizarDraft("requesterId", event.target.value)}
              className="rounded-lg border border-border bg-background px-3 py-2"
            />
          </FilterField>
        )}
        {config.status && (
          feature === "reconciliation" ? (
            <FilterField label="Estado de conciliación">
              <select
                value={draft.status}
                onChange={(event) => actualizarDraft("status", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              >
                <option value="">Todos</option>
                <option value="0">Pendiente</option>
                <option value="1">Conciliado</option>
              </select>
            </FilterField>
          ) : (
            <FilterField label="Código de estado">
              <input
                type="number"
                value={draft.status}
                onChange={(event) => actualizarDraft("status", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              />
            </FilterField>
          )
        )}
        {config.amount && (
          <>
            <FilterField label="Importe mínimo">
              <input
                type="number"
                step="0.01"
                value={draft.minAmount}
                onChange={(event) => actualizarDraft("minAmount", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              />
            </FilterField>
            <FilterField label="Importe máximo">
              <input
                type="number"
                step="0.01"
                value={draft.maxAmount}
                onChange={(event) => actualizarDraft("maxAmount", event.target.value)}
                className="rounded-lg border border-border bg-background px-3 py-2"
              />
            </FilterField>
          </>
        )}
        <FilterField label="Ordenar por">
          <select
            value={draft.sortBy}
            onChange={(event) => actualizarDraft("sortBy", event.target.value)}
            className="rounded-lg border border-border bg-background px-3 py-2"
          >
            {config.sortOptions.map((option) => (
              <option key={option.value} value={option.value}>{option.label}</option>
            ))}
          </select>
        </FilterField>
        <FilterField label="Dirección">
          <select
            value={draft.sortDirection}
            onChange={(event) => actualizarDraft("sortDirection", event.target.value as "asc" | "desc")}
            className="rounded-lg border border-border bg-background px-3 py-2"
          >
            <option value="desc">Descendente</option>
            <option value="asc">Ascendente</option>
          </select>
        </FilterField>
        <div className="flex items-end gap-2 sm:col-span-2 lg:col-span-4">
          <button
            type="button"
            onClick={aplicarFiltros}
            className="rounded-lg bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground pointer-coarse:min-h-11 active:opacity-80"
          >
            Aplicar filtros
          </button>
          <button
            type="button"
            onClick={limpiarFiltros}
            className="rounded-lg border border-border px-4 py-2 text-sm font-semibold hover:bg-muted pointer-coarse:min-h-11 active:bg-muted"
          >
            Limpiar
          </button>
        </div>
        {filterError && <p role="alert" className="text-sm text-destructive sm:col-span-2 lg:col-span-4">{filterError}</p>}
        {accountsError && <p role="alert" className="text-sm text-destructive sm:col-span-2 lg:col-span-4">{accountsError}</p>}
      </div>

      {data?.feature === "reconciliation" && (
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4" aria-label="Totales de conciliación">
          <div className="rounded-xl border border-border bg-card p-4"><p className="text-sm text-muted-foreground">Movimientos</p><p className="mt-1 font-semibold">{data.totals.totalItems}</p></div>
          <div className="rounded-xl border border-border bg-card p-4"><p className="text-sm text-muted-foreground">Débitos</p><p className="mt-1 font-semibold">{money.format(data.totals.totalDebit)}</p></div>
          <div className="rounded-xl border border-border bg-card p-4"><p className="text-sm text-muted-foreground">Créditos</p><p className="mt-1 font-semibold">{money.format(data.totals.totalCredit)}</p></div>
          <div className="rounded-xl border border-border bg-card p-4"><p className="text-sm text-muted-foreground">Conciliados / pendientes</p><p className="mt-1 font-semibold">{data.totals.reconciledItems} / {data.totals.pendingItems}</p></div>
        </div>
      )}

      {error ? <ErrorNotice error={error} fallback="No se pudieron cargar los datos bancarios." onRetry={() => setReload((current) => current + 1)} retrying={loading} /> : null}
      <div className="rounded-2xl border border-border bg-card">
        <ResponsiveTable cardsBelow="lg" wrapperClassName="overflow-x-auto rounded-2xl" className="w-full min-w-[900px] text-sm">
          <thead className="bg-muted/50 text-left">
            <tr>{encabezados[feature].map((header) => <th key={header} data-role={header === "Detalle" ? "actions" : undefined} className="px-3 py-3 font-semibold">{header}</th>)}</tr>
          </thead>
          <tbody className="divide-y divide-border">
            {loading ? (
              <tr><td colSpan={encabezados[feature].length} className="px-3 py-12 text-center text-muted-foreground">Cargando...</td></tr>
            ) : error ? (
              <tr><td colSpan={encabezados[feature].length} className="px-3 py-12 text-center text-muted-foreground">No se pudo cargar el listado.</td></tr>
            ) : !pagina || pagina.items.length === 0 ? (
              <tr><td colSpan={encabezados[feature].length} className="px-3 py-12 text-center text-muted-foreground">No hay resultados para los filtros seleccionados.</td></tr>
            ) : filas()}
          </tbody>
        </ResponsiveTable>
      </div>

      {feature === "check-requests" && (loadingRequestDetails || requestDetailsError || selectedRequest) && (
        <section aria-labelledby="bank-request-detail-title" className="space-y-3 rounded-2xl border border-border bg-card p-4">
          <div className="flex items-center justify-between gap-3">
            <h3 id="bank-request-detail-title" className="font-semibold">
              {selectedRequest ? `Detalle de solicitud ${selectedRequest.request.numsol.trim()}` : "Detalle de solicitud"}
            </h3>
            <button
              type="button"
              onClick={() => {
                detailRequest.current?.abort();
                setSelectedRequest(null);
                setRequestDetailsError(null);
              }}
              className="rounded-lg border border-border px-3 py-1.5 text-sm"
            >
              Cerrar
            </button>
          </div>
          {loadingRequestDetails && <p role="status">Cargando detalle...</p>}
          {requestDetailsError && <p role="alert" className="text-sm text-destructive">{requestDetailsError}</p>}
          {selectedRequest && (
            <>
              <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
                <div><dt className="text-muted-foreground">Beneficiario</dt><dd>{textLabel(selectedRequest.request.nomben)}</dd></div>
                <div><dt className="text-muted-foreground">Concepto</dt><dd>{textLabel(selectedRequest.request.consol)}</dd></div>
                <div><dt className="text-muted-foreground">Importe solicitado</dt><dd>{money.format(selectedRequest.request.totsol)}</dd></div>
                <div><dt className="text-muted-foreground">Estado (código)</dt><dd>{selectedRequest.request.nulo}</dd></div>
              </dl>
              <ResponsiveTable wrapperClassName="overflow-x-auto" className="w-full min-w-[600px] text-sm">
                  <thead><tr><th className="py-2 text-left">Registro</th><th className="py-2 text-left">Referencia</th><th className="py-2 text-right">Pago</th><th className="py-2 text-right">Retención ITBIS</th><th className="py-2 text-right">Descuento</th><th className="py-2 text-right">Retención ISR</th></tr></thead>
                  <tbody>
                    {selectedRequest.details.length === 0 ? (
                      <tr><td colSpan={6} className="py-4 text-center text-muted-foreground">La solicitud no tiene detalle.</td></tr>
                    ) : selectedRequest.details.map((detail, index) => (
                      <tr key={`${detail.numsol}-${detail.numreg}-${index}`}>
                        <td className="py-2">{detail.numreg}</td>
                        <td className="py-2">{detail.refreg.trim()}</td>
                        <td className="py-2 text-right">{money.format(detail.monpag)}</td>
                        <td className="py-2 text-right">{money.format(detail.monretitb)}</td>
                        <td className="py-2 text-right">{money.format(detail.mondes)}</td>
                        <td className="py-2 text-right">{money.format(detail.monretisr)}</td>
                      </tr>
                    ))}
                  </tbody>
              </ResponsiveTable>
            </>
          )}
        </section>
      )}

      {feature !== "check-requests" &&
        (loadingRecordDetails || recordDetailsError || selectedRecord?.feature === feature) && (
          <section aria-labelledby="bank-record-detail-title" className="space-y-3 rounded-2xl border border-border bg-card p-4">
            <div className="flex items-center justify-between gap-3">
              <h3 id="bank-record-detail-title" className="font-semibold">
                Detalle de {heading.title.toLocaleLowerCase("es-DO")}
              </h3>
              <button
                type="button"
                onClick={() => {
                  detailRequest.current?.abort();
                  setSelectedRecord(null);
                  setRecordDetailsError(null);
                  setLoadingRecordDetails(false);
                }}
                className="rounded-lg border border-border px-3 py-1.5 text-sm"
              >
                Cerrar
              </button>
            </div>
            {loadingRecordDetails && <p role="status">Cargando detalle...</p>}
            {recordDetailsError && <p role="alert" className="text-sm text-destructive">{recordDetailsError}</p>}
            {selectedRecord?.feature === "reconciliation" && (
              <>
                <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
                  <div><dt className="text-muted-foreground">Conciliación</dt><dd>{selectedRecord.value.reconciliation.numcon}</dd></div>
                  <div><dt className="text-muted-foreground">Fecha</dt><dd>{dateLabel(selectedRecord.value.reconciliation.feccon)}</dd></div>
                  <div><dt className="text-muted-foreground">Cuenta</dt><dd>{selectedRecord.value.reconciliation.codcue}</dd></div>
                  <div><dt className="text-muted-foreground">Total</dt><dd>{money.format(selectedRecord.value.reconciliation.totcon)}</dd></div>
                  <div><dt className="text-muted-foreground">Balance anterior</dt><dd>{money.format(selectedRecord.value.reconciliation.balAnt)}</dd></div>
                  <div><dt className="text-muted-foreground">Fecha anterior</dt><dd>{dateLabel(selectedRecord.value.reconciliation.fecAnt)}</dd></div>
                  <div><dt className="text-muted-foreground">Balance en tránsito</dt><dd>{selectedRecord.value.reconciliation.balanceTransito === null ? "—" : money.format(selectedRecord.value.reconciliation.balanceTransito)}</dd></div>
                  <div><dt className="text-muted-foreground">Balance libro</dt><dd>{selectedRecord.value.reconciliation.balanceLibro === null ? "—" : money.format(selectedRecord.value.reconciliation.balanceLibro)}</dd></div>
                </dl>
                <ResponsiveTable wrapperClassName="overflow-x-auto" className="w-full min-w-[560px] text-sm">
                    <thead><tr><th className="py-2 text-left">Movimiento</th><th className="py-2 text-left">Cheque</th><th className="py-2 text-right">Débito</th><th className="py-2 text-right">Crédito</th><th className="py-2 text-left">Descripción</th><th className="py-2 text-left">Estado</th></tr></thead>
                    <tbody>
                      {selectedRecord.value.details.length === 0 ? (
                        <tr><td colSpan={6} className="py-4 text-center text-muted-foreground">La conciliación no tiene movimientos activos.</td></tr>
                      ) : selectedRecord.value.details.map((detail) => (
                        <tr key={`${detail.numcon}-${detail.numreg}`}>
                          <td className="py-2">{detail.numreg}</td>
                          <td className="py-2">{detail.numche ?? "—"}</td>
                          <td className="py-2 text-right">{money.format(detail.mondeb)}</td>
                          <td className="py-2 text-right">{money.format(detail.moncre)}</td>
                          <td className="py-2">{textLabel(detail.desreg)}</td>
                          <td className="py-2">{textLabel(detail.estreg)}</td>
                        </tr>
                      ))}
                    </tbody>
                </ResponsiveTable>
              </>
            )}
            {selectedRecord?.feature === "initial-balances" && (
              <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
                <div><dt className="text-muted-foreground">Número de cuenta</dt><dd>{selectedRecord.value.numcue.trim()}</dd></div>
                <div><dt className="text-muted-foreground">Descripción</dt><dd>{selectedRecord.value.descue.trim()}</dd></div>
                <div><dt className="text-muted-foreground">Banco</dt><dd>{selectedRecord.value.codban}</dd></div>
                <div><dt className="text-muted-foreground">Balance inicial</dt><dd>{money.format(selectedRecord.value.balini)}</dd></div>
                <div><dt className="text-muted-foreground">Fecha inicial</dt><dd>{dateLabel(selectedRecord.value.fecini)}</dd></div>
                <div><dt className="text-muted-foreground">Estado (código)</dt><dd>{selectedRecord.value.nulo}</dd></div>
              </dl>
            )}
            {selectedRecord?.feature === "credit-notes" && (
              <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
                <div><dt className="text-muted-foreground">Documento</dt><dd>{selectedRecord.value.numreg.trim()}</dd></div>
                <div><dt className="text-muted-foreground">Factura</dt><dd>{selectedRecord.value.numfac.trim()}</dd></div>
                <div><dt className="text-muted-foreground">NCF</dt><dd>{selectedRecord.value.ncfreg.trim()}</dd></div>
                <div><dt className="text-muted-foreground">NCF de factura</dt><dd>{selectedRecord.value.ncffac.trim()}</dd></div>
                <div><dt className="text-muted-foreground">Referencia</dt><dd>{selectedRecord.value.refreg.trim()}</dd></div>
                <div><dt className="text-muted-foreground">Concepto</dt><dd>{selectedRecord.value.conreg.trim()}</dd></div>
                <div><dt className="text-muted-foreground">ITBIS</dt><dd>{money.format(selectedRecord.value.totitb)}</dd></div>
                <div><dt className="text-muted-foreground">Total</dt><dd>{money.format(selectedRecord.value.totreg)}</dd></div>
                <div><dt className="text-muted-foreground">Estado e-CF</dt><dd>{textLabel(selectedRecord.value.encfEstatus)}</dd></div>
                <div><dt className="text-muted-foreground">Estado (código)</dt><dd>{selectedRecord.value.nulo}</dd></div>
              </dl>
            )}
          </section>
        )}

      {pagina && (
        <nav aria-label={`Paginación: ${heading.title}`} className="flex items-center justify-between gap-3">
          <button
            type="button"
            disabled={page <= 1 || loading}
            onClick={() => setPage((current) => current - 1)}
            className="rounded-lg border border-border px-3 py-2 pointer-coarse:min-h-11 active:bg-muted disabled:opacity-50"
          >
            Anterior
          </button>
          <span className="text-sm text-muted-foreground">
            Página {page} de {Math.max(pagina.totalPages, 1)} · {pagina.totalItems} resultados
          </span>
          <button
            type="button"
            disabled={loading || page >= pagina.totalPages}
            onClick={() => setPage((current) => current + 1)}
            className="rounded-lg border border-border px-3 py-2 pointer-coarse:min-h-11 active:bg-muted disabled:opacity-50"
          >
            Siguiente
          </button>
        </nav>
      )}
    </section>
  );
}

export default BankFeatureView;
