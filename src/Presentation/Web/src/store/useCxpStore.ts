import { create } from "zustand";
import { cancelarEgreso, crearEgreso, modificarEgreso, type EgresoInput } from "@/modules/cxpBancos/cxpBancosApi";
import {
  createCxpGasto,
  getCxpGastos,
  getCxpRegistros,
  getCxpRegistrosPorSuplidor,
  updateCxpGasto,
  deleteCxpGasto,
  getCxpConceptos,
  deleteCxpConcepto,
  createCxpConcepto,
  updateCxpConcepto,
  getCxpRetenciones,
  deleteCxpRetencion,
  createCxpRetencion,
  updateCxpRetencion,
  getCxpEgresos,
  getCxpFacturas,
  getCxpDetalle,
  getCxpCompra,
  getCxpCompraPorRegistro,
  type CxpRegistroInput,
} from "@/modules/cxp/cxpApi";

import type {
  CxpConcepto,
  CxpCompraCompleta,
  CxpEgreso,
  CxpEgresosRegistro,
  CxpEgresosCalculos,
  CxpFactura,
  CxpGasto,
  CxpRegistro,
  CxpUnionRegister,
  CxpRetencion,
  PaginaCxp,
  PaginaCxpGasto,
} from "@/Types/cxp/index";

/*Modulo de registro*/
interface CxpStoreRegistro {
  Registros: PaginaCxp | null;
  RegistrosPorSuplidor: CxpRegistro[];
  CargandoRegistrosPorSuplidor: boolean;
  ErrorRegistrosPorSuplidor: string | null;
  CompraSeleccionada: CxpCompraCompleta | null;
  CargandoCompra: boolean;
  ErrorCompra: string | null;
  Detalle: CxpUnionRegister | null;
  Items: CxpUnionRegister[];
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;

  CargarRegistros: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
  CargarRegistrosPorSuplidor: (supcod: number) => Promise<void>;
  LimpiarRegistrosPorSuplidor: () => void;
  CargarCompra: (
    identificador: string,
    tipo: "compra" | "registro",
    signal?: AbortSignal,
  ) => Promise<void>;
  LimpiarCompra: () => void;
  CargarDetalle: (numreg: string) => Promise<void>;
  LimpiarDetalle: () => void;
  DeleteRegistro: (numreg: string) => Promise<void>;
  UpdateRegistro: (
    numreg: string,
    data: Partial<CxpRegistroInput>,
  ) => Promise<void>;
  CreateRegistro: (data: CxpRegistroInput) => Promise<void>;
}

let solicitudRegistrosPorSuplidor = 0;
let solicitudCompra = 0;

export const useCxpStore = create<CxpStoreRegistro>((set) => ({
  Registros: null,
  RegistrosPorSuplidor: [],
  CargandoRegistrosPorSuplidor: false,
  ErrorRegistrosPorSuplidor: null,
  CompraSeleccionada: null,
  CargandoCompra: false,
  ErrorCompra: null,
  Detalle: null,
  Items: [] as CxpUnionRegister[],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  /*Modulo De registros    */
  CargarRegistros: async (search: string, pagina: number, pageSize: number) => {
    try {
      set({ loading: true, error: null });
      const response = await getCxpRegistros(search, pagina, pageSize);
      console.log("response", response);
      set({
        Registros: response,
        Items: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los registros.",
      });
    }
  },

  CargarRegistrosPorSuplidor: async (supcod: number) => {
    const solicitud = ++solicitudRegistrosPorSuplidor;
    set({
      RegistrosPorSuplidor: [],
      CargandoRegistrosPorSuplidor: true,
      ErrorRegistrosPorSuplidor: null,
    });
    try {
      const registros = await getCxpRegistrosPorSuplidor(supcod);
      if (solicitud !== solicitudRegistrosPorSuplidor) return;
      set({
        RegistrosPorSuplidor: registros,
        CargandoRegistrosPorSuplidor: false,
      });
    } catch (error) {
      if (solicitud !== solicitudRegistrosPorSuplidor) return;
      set({
        CargandoRegistrosPorSuplidor: false,
        ErrorRegistrosPorSuplidor:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los registros del suplidor.",
      });
    }
  },
  LimpiarRegistrosPorSuplidor: () => {
    solicitudRegistrosPorSuplidor++;
    set({
      RegistrosPorSuplidor: [],
      CargandoRegistrosPorSuplidor: false,
      ErrorRegistrosPorSuplidor: null,
    });
  },

  CargarCompra: async (
    identificador: string,
    tipo: "compra" | "registro",
    signal?: AbortSignal,
  ) => {
    const solicitud = ++solicitudCompra;
    set({
      CompraSeleccionada: null,
      CargandoCompra: true,
      ErrorCompra: null,
    });

    try {
      const compra =
        tipo === "compra"
          ? await getCxpCompra(identificador, signal)
          : await getCxpCompraPorRegistro(identificador, signal);
      if (solicitud !== solicitudCompra || signal?.aborted) return;
      set({
        CompraSeleccionada: compra,
        CargandoCompra: false,
      });
    } catch (error) {
      if (solicitud !== solicitudCompra || signal?.aborted) return;
      set({
        CargandoCompra: false,
        ErrorCompra:
          error instanceof Error
            ? error.message
            : "No se pudo cargar el detalle de la compra.",
      });
    }
  },
  LimpiarCompra: () => {
    solicitudCompra++;
    set({
      CompraSeleccionada: null,
      CargandoCompra: false,
      ErrorCompra: null,
    });
  },

  CargarDetalle: async (numreg: string) => {
    set({ loading: true, error: null });
    try {
      const detalle = await getCxpDetalle(numreg);
      set({ Detalle: detalle, loading: false });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo cargar el detalle.",
      });
    }
  },
  LimpiarDetalle: () => set({ Detalle: null }),

  DeleteRegistro: async (numreg: string) => {
    set({ saving: true, error: null });

    try {
      void numreg;
      throw new Error("Use la cancelación del registro (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el registro.",
      });
    }
  },

  UpdateRegistro: async (numreg: string, data: Partial<CxpRegistroInput>) => {
    set({ saving: true, error: null });

    try {
      void numreg; void data;
      throw new Error("Use el formulario de registro de facturas (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el registro.",
      });
    }
  },

  CreateRegistro: async (data: CxpRegistroInput) => {
    set({ saving: true, error: null });

    try {
      void data;
      throw new Error("Use el formulario de registro de facturas (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el registro.",
      });
    }
  },
}));

/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
/*MODULO DE GASTOS*/
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

interface CxpStoreGasto {
  Gastos: PaginaCxpGasto | null;
  Items: CxpGasto[];
  loading: boolean;
  saving: boolean;
  error: string | null;
  totalItems: number;
  totalPages: number;

  CargarGastos: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
  CreateGasto: (data: CxpGasto) => Promise<void>;
  UpdateGasto: (id: number, data: Partial<CxpGasto>) => Promise<void>;
  DeleteGasto: (id: number) => Promise<void>;
}

export const useCxpGastoStore = create<CxpStoreGasto>((set) => ({
  Gastos: null,
  Items: [] as CxpGasto[],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  CargarGastos: async (search: string, pagina: number, pageSize: number) => {
    set({ loading: true, error: null });

    try {
      const response = await getCxpGastos(search, pagina, pageSize);

      set({
        Gastos: response,
        Items: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los gastos.",
      });
    }
  },

  CreateGasto: async (data: CxpGasto) => {
    set({ saving: true, error: null });

    try {
      await createCxpGasto(data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error ? error.message : "No se pudo crear el gasto.",
      });
    }
  },
  UpdateGasto: async (id: number, data: Partial<CxpGasto>) => {
    set({ saving: true, error: null });
    try {
      await updateCxpGasto(id, data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el gasto.",
      });
    }
  },
  DeleteGasto: async (id: number) => {
    set({ saving: true, error: null });

    try {
      await deleteCxpGasto(id);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el gasto.",
      });
    }
  },
}));

/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
/*MODULO DE CONCEPTOS*/
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

interface CxpStoreConcepto {
  Conceptos: CxpConcepto[];
  loading: boolean;
  saving: boolean;
  error: string | null;
  totalItems: number;
  totalPages: number;

  CargarConceptos: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
  CreateConcepto: (data: CxpConcepto) => Promise<void>;
  UpdateConcepto: (id: number, data: Partial<CxpConcepto>) => Promise<void>;
  DeleteConcepto: (id: number) => Promise<void>;
}

export const useCxpConceptoStore = create<CxpStoreConcepto>((set) => ({
  Conceptos: [] as CxpConcepto[],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  CargarConceptos: async (search: string, pagina: number, pageSize: number) => {
    set({ loading: true, error: null });

    try {
      const response = await getCxpConceptos(search, pagina, pageSize);

      set({
        Conceptos: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los conceptos.",
      });
    }
  },

  DeleteConcepto: async (id: number) => {
    set({ saving: true, error: null });

    try {
      await deleteCxpConcepto(id);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el concepto.",
      });
    }
  },
  CreateConcepto: async (data: CxpConcepto) => {
    set({ saving: true, error: null });

    try {
      await createCxpConcepto(data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo crear el concepto.",
      });
    }
  },

  UpdateConcepto: async (id: number, data: Partial<CxpConcepto>) => {
    set({ saving: true, error: null });
    try {
      await updateCxpConcepto(id, data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el concepto.",
      });
    }
  },
}));

/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
/*MODULO DE RETENCIONES*/
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

interface CxpStoreRetencion {
  Retenciones: CxpRetencion[];
  loading: boolean;
  saving: boolean;
  error: string | null;
  totalItems: number;
  totalPages: number;

  CargarRetenciones: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
  CreateRetencion: (data: CxpRetencion) => Promise<void>;
  UpdateRetencion: (id: number, data: Partial<CxpRetencion>) => Promise<void>;
  DeleteRetencion: (id: number) => Promise<void>;
}

export const useCxpRetencionStore = create<CxpStoreRetencion>((set) => ({
  Retenciones: [] as CxpRetencion[],
  totalItems: 0,
  totalPages: 0,
  saving: false,
  loading: false,
  error: null,

  CargarRetenciones: async (
    search: string,
    pagina: number,
    pageSize: number,
  ) => {
    set({ loading: true, error: null });

    try {
      const response = await getCxpRetenciones(search, pagina, pageSize);
      set({
        saving: false,
        Retenciones: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar las retenciones.",
      });
    }
  },

  DeleteRetencion: async (id: number) => {
    set({ saving: true, error: null });

    try {
      await deleteCxpRetencion(id);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar la retencion.",
      });
    }
  },
  CreateRetencion: async (data: CxpRetencion) => {
    set({ saving: true, error: null });

    try {
      await createCxpRetencion(data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar las retenciones.",
      });
    }
  },

  UpdateRetencion: async (id: number, data: Partial<CxpRetencion>) => {
    set({ saving: true, error: null });

    try {
      await updateCxpRetencion(id, data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar la retencion.",
      });
    }
  },
}));
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
/*MODULO DE EGRESOS*/
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

interface CxpStoreEgreso {
  Egresos: CxpEgresosRegistro[];
  Calculos: CxpEgresosCalculos | null;
  loading: boolean;
  saving: boolean;
  error: string | null;
  totalItems: number;
  totalPages: number;

  CrearEgreso: (data: CxpEgreso) => Promise<void>;
  UpdateEgreso: (numreg: string, data: Partial<CxpEgreso>) => Promise<void>;
  DeleteEgreso: (
    numreg: string,
    usuario: number,
    motivo: string,
  ) => Promise<void>;
  CargarEgresos: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
}

export const useCxpEgresoStore = create<CxpStoreEgreso>((set) => ({
  Egresos: [],
  Calculos: null,
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  CargarEgresos: async (search: string, pagina: number, pageSize: number) => {
    set({
      loading: true,
      error: null,
    });

    try {
      const response = await getCxpEgresos(search, pagina, pageSize);

      set({
        loading: false,
        Egresos: response.items,
        Calculos: response.calculos,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los egresos.",
      });
    }
  },

  CrearEgreso: async (data: CxpEgreso) => {
    set({
      saving: true,
      error: null,
    });

    try {
      await crearEgreso(aEgresoInput(data));

      set({
        saving: false,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo crear el egreso.",
      });
    }
  },

  UpdateEgreso: async (numreg: string, data: Partial<CxpEgreso>) => {
    set({
      saving: true,
      error: null,
    });

    try {
      await modificarEgreso(numreg, aEgresoInput(data));

      set({
        saving: false,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el egreso.",
      });
    }
  },

  DeleteEgreso: async (numreg: string, usuario: number, motivo: string) => {
    set({
      saving: true,
      error: null,
    });

    try {
      void usuario; // el usuario lo toma la API de la sesión
      await cancelarEgreso(numreg, { motivo });

      set({
        saving: false,
      });
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el egreso.",
      });
    }
  },
}));

/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
/*MODULO DE FACTURAS*/
/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

interface CxpStoreFactura {
  Facturas: CxpFactura[];
  loading: boolean;
  saving: boolean;
  error: string | null;
  totalItems: number;
  totalPages: number;
  CargarFacturas: (
    search: string,
    pagina: number,
    pageSize: number,
  ) => Promise<void>;
  CreateFactura: (data: CxpRegistroInput) => Promise<void>;
  UpdateFactura: (
    numreg: string,
    data: Partial<CxpRegistroInput>,
  ) => Promise<void>;
  DeleteFactura: (numreg: string) => Promise<void>;
}

export const useCxpFacturaStore = create<CxpStoreFactura>((set) => ({
  Facturas: [],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  CargarFacturas: async (search: string, pagina: number, pageSize: number) => {
    set({
      loading: true,
      error: null,
    });
    try {
      const response = await getCxpFacturas(search, pagina, pageSize);
      set({
        Facturas: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar las facturas.",
      });
    }
  },
  CreateFactura: async (data: CxpRegistroInput) => {
    set({ saving: true, error: null });
    try {
      void data;
      throw new Error("Use el formulario de registro de facturas (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo crear la factura.",
      });
    }
  },
  UpdateFactura: async (numreg: string, data: Partial<CxpRegistroInput>) => {
    set({
      saving: true,
      error: null,
    });

    try {
      void numreg; void data;
      throw new Error("Use el formulario de registro de facturas (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar la factura.",
      });
    }
  },
  DeleteFactura: async (numreg: string) => {
    set({
      saving: true,
      error: null,
    });

    try {
      void numreg;
      throw new Error("Use la cancelación del registro (proceso 68).");
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar la factura.",
      });
    }
  },
}));

/** Adapta el formulario histórico de egresos al contrato de pa_cxp_egresos (el número lo genera la secuencia 44). */
function aEgresoInput(data: Partial<CxpEgreso>): EgresoInput {
  return {
    fecha: (data.fecreg ?? new Date().toISOString()).slice(0, 10),
    beneficiario: (data.nomsup ?? "").trim(),
    concepto: (data.conreg ?? "").trim(),
    comentario: (data.comreg ?? "").trim(),
    referencia: (data.refreg ?? "").trim(),
    sucursal: data.sucursal || 1,
    moneda: data.moneda || 1,
    tasa: data.tasa || 1,
    efectivo: data.totefe ?? 0,
    cheque: data.totche ?? 0,
    tarjeta: data.tottar ?? 0,
    transferencia: data.tottra ?? 0,
    facturaCertificada: Boolean(data.faccer),
    asiento: null,
  };
}
