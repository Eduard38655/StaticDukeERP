import { solicitar } from "@/lib/http";
import {
  gendbfNcfSaltosSchema,
  gendbfNcfSchema,
  ncf606Schema,
  ncf607Schema,
  ncf608Schema,
  ncfDet606Schema,
  ncfDet607Schema,
  ncfDet608Schema,
  ncfEncfSecuenciaSchema,
  ncfEncfTiposSchema,
} from "@/schema/Ncf.schema";
import { z } from "zod";
import { createSequence, updateSequence, type SequenceForm } from "@/modules/contabilidadFiscal/fiscalApi";

const paginaSchema = <T extends z.ZodTypeAny>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.coerce.number(),
    pageSize: z.coerce.number(),
    totalItems: z.coerce.number(),
    totalPages: z.coerce.number(),
  });

const crearApiCatalogo = <T extends z.ZodTypeAny>(
  recurso: string,
  itemSchema: T,
) => ({
  listar: (search = "", page = 1, pageSize = 50, signal?: AbortSignal) =>
    solicitar(
      {
        method: "GET",
        url: `/api/ncf/${recurso}`,
        params: { search, page, pageSize },
        signal,
      },
      paginaSchema(itemSchema),
    ),
});

export const registrosNcfApi = crearApiCatalogo("registros", gendbfNcfSchema);
export const tiposNcfApi = crearApiCatalogo("tipos", ncfEncfTiposSchema);
export const saltosNcfApi = crearApiCatalogo("saltos", gendbfNcfSaltosSchema);

export const secuenciasNcfApi = {
  listar: (search = "", page = 1, pageSize = 50, signal?: AbortSignal) =>
    solicitar(
      {
        method: "GET",
        url: "/api/tax/sequences",
        params: { search, page, pageSize },
        signal,
      },
      paginaSchema(ncfEncfSecuenciaSchema),
    ),
  /** 800: alta por pa_ncf_encf_registro_secuencia (la API valida solapes y asigna secuencia = inicio - 1). */
  crear: (form: SequenceForm) => createSequence(form),
  /** 800: modificación de solicitud, autorización, final y vencimiento. */
  actualizar: (id: number, form: SequenceForm) => updateSequence(id, form),
};

const crearApiConsultaReporteNcf = <T extends z.ZodTypeAny>(
  tipo: "606" | "607" | "608",
  registroSchema: T,
) => ({
  listar: (period: string, page = 1, pageSize = 10, signal?: AbortSignal) =>
    solicitar(
      {
        method: "GET",
        url: `/api/tax/reports/${tipo}`,
        params: { period, page, pageSize },
        signal,
      },
      paginaSchema(registroSchema),
    ),
});

const ncf606RegistroSchema = z.object({
  encabezado: ncf606Schema,
  detalle: ncfDet606Schema,
});

const ncf607RegistroSchema = z.object({
  encabezado: ncf607Schema,
  detalle: ncfDet607Schema,
});

const ncf608RegistroSchema = z.object({
  encabezado: ncf608Schema,
  detalle: ncfDet608Schema,
});

export const ncf606Api = crearApiConsultaReporteNcf("606", ncf606RegistroSchema);
export const ncf607Api = crearApiConsultaReporteNcf("607", ncf607RegistroSchema);
export const ncf608Api = crearApiConsultaReporteNcf("608", ncf608RegistroSchema);

export const electronicFiscalDocumentSchema = z.object({
  idRegistro: z.coerce.number(),
  documento: z.string(),
  trackId: z.string().nullable(),
  idEncf: z.coerce.number(),
  origen: z.string(),
  estado: z.string(),
  encf: z.string(),
  url: z.string(),
  mensaje: z.string().nullable(),
  fecha: z.coerce.date(),
  fechaUltimaActualizacion: z.coerce.date().nullable(),
  fechaFirma: z.coerce.date().nullable(),
  fechaRecepcion: z.coerce.date().nullable(),
});

export const electronicFiscalDocumentsApi = {
  listar: (
    filters: {
      startDate?: string;
      endDate?: string;
      search?: string;
      page?: number;
      pageSize?: number;
    },
    signal?: AbortSignal,
  ) =>
    solicitar(
      {
        method: "GET",
        url: "/api/tax/electronic-documents",
        params: filters,
        signal,
      },
      paginaSchema(electronicFiscalDocumentSchema),
    ),
  obtenerPorTrackId: (trackId: string, signal?: AbortSignal) =>
    solicitar(
      {
        method: "GET",
        url: `/api/tax/electronic-documents/${encodeURIComponent(trackId)}`,
        signal,
      },
      electronicFiscalDocumentSchema,
    ),
};

export type ElectronicFiscalDocument = z.infer<
  typeof electronicFiscalDocumentSchema
>;
