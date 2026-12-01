import { create } from "zustand";
import {
  getBankAccounts,
  updateBank,
  createBankAccount,
  createBank,
  updateBankAccount,
  deleteBankAccount,
  deleteBank,
  updateCard,
  getCards,
  insertCard,
  type Bank,
  type BankAccount,
  type OperationResponse,
  type PaginaBankAccountsGroup,
  type PaginaCard,
  deleteCard,
} from "@/api/Banks";

interface BanksStore {
  datos: PaginaBankAccountsGroup | null;
  cards: PaginaCard | null;
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;

  CargarTargetas: (
    search: string,
    page: number,
    limit: number,
  ) => Promise<void>;
  CargarBanks: (search: string, page: number, limit: number) => Promise<void>;
  UpdateBank: (bankId: number, bankData: Bank) => Promise<OperationResponse>;
  InsertBank: (bankData: BankAccount) => Promise<void>;
  UpdateBankAccount: (bankData: BankAccount) => Promise<void>;
  createBank: (bankData: Bank) => Promise<OperationResponse>;
  DeleteBank: (id: number) => Promise<OperationResponse>;
  DeleteBankAccount: (id: number) => Promise<void>;
  updateCard: (cardId: number, cardData: any) => Promise<void>;
  InsertCard: (cardData: any) => Promise<void>;
  deleteCard: (cardId: number) => Promise<void>;
}

export const useBanksStore = create<BanksStore>((set) => ({
  datos: null,
  cards: null,
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  CargarBanks: async (search, page, pageSize) => {
    try {
      set({ loading: true, error: null });

      const response = await getBankAccounts(search, page, pageSize);
      set({
        datos: response,
        loading: false,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        error: null,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los colores.",
      });
    }
  },
  UpdateBank: async (bankId, bankData) => {
    try {
      set({ saving: true, error: null });

      const response = await updateBank(bankId, bankData);

      set({
        saving: false,
        error: null,
      });

      return response;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos del banco.",
      });

      throw error;
    }
  },

  createBank: async (bankData) => {
    try {
      set({ saving: true, error: null });

      const response = await createBank(bankData);

      set({
        saving: false,
        error: null,
      });

      return response;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos del banco.",
      });

      throw error;
    }
  },

  DeleteBank: async (id: number) => {
    try {
      set({ saving: true, error: null });

      const response = await deleteBank(id);

      set({
        saving: false,
        error: null,
      });

      return response;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos del banco.",
      });

      throw error;
    }
  },

  /*Modulo Account */
  InsertBank: async (bankData) => {
    try {
      set({ saving: true, error: null });
      const response = await createBankAccount(bankData);
      console.log("Respuesta de la API al crear el banco:", response);

      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron insertar los datos del banco.",
      });
      throw error;
    }
  },

  UpdateBankAccount: async (bankData) => {
    try {
      set({ saving: true, error: null });
      const response = await updateBankAccount(bankData.codcue, bankData);
      console.log(
        "Respuesta de la API al actualizar la cuenta bancaria:",
        response,
      );

      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron insertar los datos del banco.",
      });
      throw error;
    }
  },

  DeleteBankAccount: async (id: number) => {
    try {
      set({ saving: true, error: null });
      const response = await deleteBankAccount(id);
      console.log(
        "Respuesta de la API al actualizar la cuenta bancaria:",
        response,
      );

      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron insertar los datos del banco.",
      });
      throw error;
    }
  },

  /*Modulo Targetas */

  CargarTargetas: async (search, page, pageSize) => {
    try {
      set({ loading: true, error: null });

      const response = await getCards(search, page, pageSize);
      console.log("Respuesta de la API al cargar las tarjetas:", response);
      set({
        cards: response,
        loading: false,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        error: null,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los colores.",
      });
    }
  },

  updateCard: async (cardId, cardData) => {
    try {
      set({ saving: true, error: null });
      const response = await updateCard(cardId, cardData);
      console.log("Respuesta de la API al actualizar la tarjeta:", response);
      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos de la tarjeta.",
      });
      throw error;
    }
  },
  InsertCard: async (cardData) => {
    try {
      set({ saving: true, error: null });
      const response = await insertCard(cardData);
      console.log("Respuesta de la API al insertar la tarjeta:", response);
      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos de la tarjeta.",
      });
      throw error;
    }
  },

  deleteCard: async (cardId) => {
    try {
      set({ saving: true, error: null });
      const response = await deleteCard(cardId);
      console.log("Respuesta de la API al eliminar la tarjeta:", response);
      set({
        saving: false,
        error: null,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron actualizar los datos de la tarjeta.",
      });
      throw error;
    }
  },
}));
