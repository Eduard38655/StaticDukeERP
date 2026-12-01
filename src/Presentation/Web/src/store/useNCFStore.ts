import { create } from "zustand";
import {
  electronicFiscalDocumentsApi,
  ncf606Api,
  ncf607Api,
  ncf608Api,
  saltosNcfApi,
  secuenciasNcfApi,
  tiposNcfApi,
  type ElectronicFiscalDocument,
} from "../Views/NCF/ncfApi";
import type {
  Ncf606,
  Ncf607,
  Ncf608,
  NcfDetalle606,
  NcfDetalle607,
  NcfDetalle608,
  GendbfNcfSalto,
  NcfEncfSecuencia,
  NcfEncfTipo,
} from "../schema/Ncf.schema";

type Ncf606Registro = { encabezado: Ncf606; detalle: NcfDetalle606 };
type Ncf607Registro = { encabezado: Ncf607; detalle: NcfDetalle607 };
type Ncf608Registro = { encabezado: Ncf608; detalle: NcfDetalle608 };

interface NCFState {
  NCF606datos: Ncf606Registro[];
  NCF607datos: Ncf607Registro[];
  NCF608datos: Ncf608Registro[];
  documentosElectronicos: ElectronicFiscalDocument[];
  documentoElectronicoSeleccionado: ElectronicFiscalDocument | null;
  secuencias: NcfEncfSecuencia[];
  tipos: NcfEncfTipo[];
  saltos: GendbfNcfSalto[];
  totalItems606: number;
  totalPages606: number;
  totalItems607: number;
  totalPages607: number;
  totalItems608: number;
  totalPages608: number;
  totalDocumentos: number;
  totalPaginasDocumentos: number;
  loadingDocumentos: boolean;
  loadingConfiguracion: boolean;
  loading606: boolean;
  loading607: boolean;
  loading608: boolean;
  errorDocumentos: string | null;
  errorDetalleDocumento: string | null;
  errorConfiguracion: string | null;
  error606: string | null;
  error607: string | null;
  error608: string | null;
  CargarDocumentosElectronicos: (filters: {
    startDate?: string;
    endDate?: string;
    search?: string;
    page?: number;
    pageSize?: number;
  }) => Promise<void>;
  ConsultarDocumentoElectronico: (trackId: string) => Promise<void>;
  CargarConfiguracionENCF: () => Promise<void>;
  CargarNCF606: (period: string, page: number, pageSize: number) => Promise<void>;
  CargarNCF607: (period: string, page: number, pageSize: number) => Promise<void>;
  CargarNCF608: (period: string, page: number, pageSize: number) => Promise<void>;
}

const errorMessage = (error: unknown) =>
  error instanceof Error ? error.message : "No se pudieron cargar los NCF.";

export const useNCFStore = create<NCFState>((set) => ({
  NCF606datos: [],
  NCF607datos: [],
  NCF608datos: [],
  documentosElectronicos: [],
  documentoElectronicoSeleccionado: null,
  secuencias: [],
  tipos: [],
  saltos: [],
  totalItems606: 0,
  totalPages606: 0,
  totalItems607: 0,
  totalPages607: 0,
  totalItems608: 0,
  totalPages608: 0,
  totalDocumentos: 0,
  totalPaginasDocumentos: 0,
  loadingDocumentos: false,
  loadingConfiguracion: false,
  loading606: false,
  loading607: false,
  loading608: false,
  errorDocumentos: null,
  errorDetalleDocumento: null,
  errorConfiguracion: null,
  error606: null,
  error607: null,
  error608: null,

  CargarDocumentosElectronicos: async (filters) => {
    set({
      loadingDocumentos: true,
      errorDocumentos: null,
      documentoElectronicoSeleccionado: null,
      errorDetalleDocumento: null,
    });

    try {
      const response = await electronicFiscalDocumentsApi.listar(filters);
      set({
        documentosElectronicos: response.items,
        totalDocumentos: response.totalItems,
        totalPaginasDocumentos: response.totalPages,
        loadingDocumentos: false,
      });
    } catch (error) {
      set({ loadingDocumentos: false, errorDocumentos: errorMessage(error) });
    }
  },

  ConsultarDocumentoElectronico: async (trackId) => {
    set({ documentoElectronicoSeleccionado: null, errorDetalleDocumento: null });

    try {
      const document = await electronicFiscalDocumentsApi.obtenerPorTrackId(trackId);
      set({ documentoElectronicoSeleccionado: document });
    } catch (error) {
      set({ errorDetalleDocumento: errorMessage(error) });
    }
  },

  CargarConfiguracionENCF: async () => {
    set({ loadingConfiguracion: true, errorConfiguracion: null });

    try {
      const [sequences, types, skips] = await Promise.all([
        secuenciasNcfApi.listar(),
        tiposNcfApi.listar(),
        saltosNcfApi.listar(),
      ]);
      set({
        secuencias: sequences.items,
        tipos: types.items,
        saltos: skips.items,
        loadingConfiguracion: false,
      });
    } catch (error) {
      set({ loadingConfiguracion: false, errorConfiguracion: errorMessage(error) });
    }
  },

  CargarNCF606: async (period, page, pageSize) => {
    set({ loading606: true, error606: null, NCF606datos: [], totalItems606: 0, totalPages606: 0 });

    try {
      const response = await ncf606Api.listar(period, page, pageSize);
      set({
        NCF606datos: response.items,
        totalItems606: response.totalItems,
        totalPages606: response.totalPages,
        loading606: false,
      });
    } catch (error) {
      set({ loading606: false, error606: errorMessage(error) });
    }
  },

  CargarNCF607: async (period, page, pageSize) => {
    set({ loading607: true, error607: null, NCF607datos: [], totalItems607: 0, totalPages607: 0 });

    try {
      const response = await ncf607Api.listar(period, page, pageSize);
      set({
        NCF607datos: response.items,
        totalItems607: response.totalItems,
        totalPages607: response.totalPages,
        loading607: false,
      });
    } catch (error) {
      set({ loading607: false, error607: errorMessage(error) });
    }
  },

  CargarNCF608: async (period, page, pageSize) => {
    set({ loading608: true, error608: null, NCF608datos: [], totalItems608: 0, totalPages608: 0 });

    try {
      const response = await ncf608Api.listar(period, page, pageSize);
      set({
        NCF608datos: response.items,
        totalItems608: response.totalItems,
        totalPages608: response.totalPages,
        loading608: false,
      });
    } catch (error) {
      set({ loading608: false, error608: errorMessage(error) });
    }
  },
}));
