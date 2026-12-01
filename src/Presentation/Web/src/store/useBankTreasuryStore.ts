import { create } from "zustand";
import {
  createCurrency,
  deleteCurrency,
  getBankAccounts,
  getBankRegisters,
  getCurrencies,
  updateCurrency,
  type BankAccount,
  type BankRegister,
  type Currency,
  type OperationResponse,
} from "@/api/Banks";

interface BankTreasuryStore {
  registers: BankRegister[];
  currencies: Currency[];
  accounts: BankAccount[];
  bankNames: Map<number, string>;
  totalCurrencies: number;
  totalCurrencyPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  loadRegisters: () => Promise<void>;
  loadCurrencies: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;
  saveCurrency: (
    currency: Currency,
    editingId: number | null,
  ) => Promise<OperationResponse>;
  removeCurrency: (currencyId: number) => Promise<OperationResponse>;
}

const loadAll = async <T>(
  loadPage: (page: number) => Promise<{ items: T[]; totalPages: number }>,
) => {
  const first = await loadPage(1);
  const items = [...first.items];
  for (let page = 2; page <= first.totalPages; page += 1) {
    const next = await loadPage(page);
    items.push(...next.items);
  }
  return items;
};

export const useBankTreasuryStore = create<BankTreasuryStore>((set) => ({
  registers: [],
  currencies: [],
  accounts: [],
  bankNames: new Map(),
  totalCurrencies: 0,
  totalCurrencyPages: 0,
  loading: false,
  saving: false,
  error: null,

  loadRegisters: async () => {
    try {
      set({ loading: true, error: null });
      const [registers, accountPages] = await Promise.all([
        loadAll((page) => getBankRegisters("", page, 100)),
        loadAll((page) => getBankAccounts("", page, 100)),
      ]);
      const accounts = accountPages.flatMap((group) => group.cuentas);
      const bankNames = new Map<number, string>();
      registers.forEach((register) => {
        if (register.banco) {
          bankNames.set(register.codcue, register.banco.trim());
        }
      });
      accountPages.forEach((group) =>
        group.banco.forEach((bank) =>
          bankNames.set(bank.codban, bank.desban?.trim() ?? ""),
        ),
      );
      set({ registers, accounts, bankNames, loading: false });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los movimientos.",
      });
    }
  },

  loadCurrencies: async (search, page, pageSize) => {
    try {
      set({ loading: true, error: null });
      const response = await getCurrencies(search, page, pageSize);
      set({
        currencies: response.items,
        totalCurrencies: response.totalItems,
        totalCurrencyPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar las monedas.",
      });
    }
  },

  saveCurrency: async (currency, editingId) => {
    set({ saving: true, error: null });
    try {
      const response = editingId
        ? await updateCurrency(editingId, currency)
        : await createCurrency(currency);
      set({ saving: false });
      return response;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo guardar la moneda.",
      });
      throw error;
    }
  },

  removeCurrency: async (currencyId) => {
    set({ saving: true, error: null });
    try {
      const response = await deleteCurrency(currencyId);
      set({ saving: false });
      return response;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo desactivar la moneda.",
      });
      throw error;
    }
  },
}));
