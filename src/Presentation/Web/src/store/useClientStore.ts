import axios from "axios";
import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

import {
  Customer,
  obtenerCustomer,
  deleteCustomer,
  findCustomerById,
  updatebyId,
  InsertarCliente,
  type PaginaCustomer,
  type UpdateCustomer,
} from "@/api/Customer";

interface ClientState {
  // ==========================================
  // ESTADO
  // ==========================================

  clientes: PaginaCustomer | null;

  clienteSeleccionado: Customer | null;

  cargando: boolean;

  eliminando: boolean;

  buscandoCliente: boolean;

  actualizandoCliente: boolean;

  error: string | null;
  errorDetalle: ErrorCarga | null;

  // ==========================================
  // FUNCIONES
  // ==========================================

  cargarCustomer: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;

  eliminarCliente: (customerId: number) => Promise<void>;

  buscarPorId: (customerId: number) => Promise<void>;

  actualizarCliente: (
    customerId: number,
    customer: UpdateCustomer,
  ) => Promise<boolean>;

  crearCliente: (customer: UpdateCustomer) => Promise<boolean>;
}

// ==========================================
// ABORT CONTROLLERS
// ==========================================

let controladorClientes: AbortController | null = null;

let controladorClienteId: AbortController | null = null;

// ==========================================
// STORE
// ==========================================

export const useClientStore = create<ClientState>((set) => ({
  // ==========================================
  // ESTADO INICIAL
  // ==========================================

  clientes: null,

  clienteSeleccionado: null,

  cargando: false,

  eliminando: false,

  buscandoCliente: false,

  actualizandoCliente: false,

  error: null,
  errorDetalle: null,

  // ==========================================
  // OBTENER CLIENTES
  // ==========================================

  cargarCustomer: async (search, page, pageSize) => {
    // ------------------------------------------
    // Cancelar petición anterior
    // ------------------------------------------

    controladorClientes?.abort();

    // ------------------------------------------
    // Crear nuevo controller
    // ------------------------------------------

    const controller = new AbortController();

    controladorClientes = controller;

    set({
      cargando: true,
      error: null,
    });

    try {
      const datos = await obtenerCustomer(
        search,
        page,
        pageSize,
        controller.signal,
      );

      // ------------------------------------------
      // Verificar que sea la petición actual
      // ------------------------------------------

      if (controladorClientes !== controller) {
        return;
      }

      set({
        clientes: datos,
        cargando: false,
        error: null,
      });
    } catch (error) {
      // ------------------------------------------
      // Petición cancelada
      // ------------------------------------------

      if (axios.isCancel(error)) {
        if (controladorClientes === controller) {
          set({
            cargando: false,
          });
        }

        return;
      }

      console.error("Error al cargar clientes:", error);

      set({
        cargando: false,
        error: "No se pudieron cargar los clientes",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  // ==========================================
  // ELIMINAR CLIENTE
  // ==========================================

  eliminarCliente: async (customerId) => {
    set({
      eliminando: true,
      error: null,
    });

    try {
      await deleteCustomer(customerId);

      set((state) => ({
        // --------------------------------------
        // Eliminar de la lista
        // --------------------------------------

        clientes: state.clientes
          ? {
              ...state.clientes,

              items: state.clientes.items.filter(
                (cliente) => cliente.codcli !== customerId,
              ),

              totalItems: Math.max(0, state.clientes.totalItems - 1),
            }
          : null,

        // --------------------------------------
        // Si era el cliente seleccionado
        // --------------------------------------

        clienteSeleccionado:
          state.clienteSeleccionado?.codcli === customerId
            ? null
            : state.clienteSeleccionado,

        eliminando: false,

        error: null,
      }));
    } catch (error) {
      console.error("Error al eliminar cliente:", error);

      set({
        eliminando: false,
        error: "No se pudo eliminar el cliente",
      });
    }
  },

  // ==========================================
  // ACTUALIZAR CLIENTE
  // ==========================================

  actualizarCliente: async (customerId, customer) => {
    set({
      actualizandoCliente: true,
      error: null,
    });

    try {
      await updatebyId(customerId, customer);

      set((state) => ({
        clienteSeleccionado: state.clienteSeleccionado
          ? {
              ...state.clienteSeleccionado,
              ...customer,
            }
          : null,

        clientes: state.clientes
          ? {
              ...state.clientes,
              items: state.clientes.items.map((cliente) =>
                cliente.codcli === customerId
                  ? {
                      ...cliente,
                      ...customer,
                    }
                  : cliente,
              ),
            }
          : null,

        actualizandoCliente: false,
        error: null,
      }));
      return true;
    } catch (error) {
      console.error(error);

      set({
        actualizandoCliente: false,
        error: "No se pudo actualizar el cliente",
      });
      return false;
    }
  },

  // ==========================================
  // CREAR CLIENTE
  // ==========================================

  crearCliente: async (customer) => {
    set({ actualizandoCliente: true, error: null });

    try {
      const nuevoCliente = await InsertarCliente({
        nomcli: customer.nomcli,
        dircli: customer.dircli,
        telcli: customer.telcli,
        celcli: customer.celcli,
        emacli: customer.emacli,
        rnccli: customer.rnccli,
        codciu: customer.codciu || 29,
        codtip: 2,
        codcon: 1,
        limcre: customer.limcre,
        discounts: [],
      });

      set((state) => ({
        clientes: state.clientes
          ? {
              ...state.clientes,
              items: [nuevoCliente, ...state.clientes.items],
              totalItems: state.clientes.totalItems + 1,
            }
          : {
              items: [nuevoCliente],
              page: 1,
              pageSize: 10,
              totalItems: 1,
              totalPages: 1,
            },
        actualizandoCliente: false,
        error: null,
      }));

      return true;
    } catch (error) {
      console.error(error);
      set({
        actualizandoCliente: false,
        error: "No se pudo crear el cliente",
      });
      return false;
    }
  },

  // ==========================================
  // BUSCAR CLIENTE POR ID
  // ==========================================

  buscarPorId: async (customerId) => {
    // ------------------------------------------
    // Cancelar búsqueda anterior
    // ------------------------------------------

    controladorClienteId?.abort();

    // ------------------------------------------
    // Crear nuevo controller
    // ------------------------------------------

    const controller = new AbortController();

    controladorClienteId = controller;

    set({
      buscandoCliente: true,
      error: null,
    });

    try {
      const cliente = await findCustomerById(customerId);

      // ----------------------------------------
      // Evitar respuesta vieja
      // ----------------------------------------

      if (controladorClienteId !== controller) {
        return;
      }

      set({
        clienteSeleccionado: cliente,
        buscandoCliente: false,
        error: null,
      });
    } catch (error) {
      // ----------------------------------------
      // Petición cancelada
      // ----------------------------------------

      if (axios.isCancel(error)) {
        if (controladorClienteId === controller) {
          set({
            buscandoCliente: false,
          });
        }

        return;
      }

      console.error("Error al buscar cliente:", error);

      set({
        buscandoCliente: false,

        clienteSeleccionado: null,

        error: "No se pudo obtener el cliente",
      });
    }
  },
}));
