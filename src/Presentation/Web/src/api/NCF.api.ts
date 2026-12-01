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
    ncfTiposRetencionSchema,
} from "@/schema/Ncf.schema";
import { z } from "zod";
import { createSequence, updateSequence, type SequenceForm } from "@/modules/contabilidadFiscal/fiscalApi";

const operacionNcfSchema = z.object({
  success: z.coerce.boolean(),
  message: z.string(),
});

const paginaNcfSchema = <T extends z.ZodTypeAny>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.coerce.number(),
    pageSize: z.coerce.number(),
    totalItems: z.coerce.number(),
    totalPages: z.coerce.number(),
  });

const crearApiCrudNcf = <T extends z.ZodTypeAny>(
  recurso: string,
  itemSchema: T,
) => {
  const paginaSchema = paginaNcfSchema(itemSchema);
  const url = `/api/ncf/${recurso}`;

  return {
    listar: (
      search: string,
      page: number,
      pageSize: number,
      signal?: AbortSignal,
    ) =>
      solicitar(
        { method: "GET", url, params: { search, page, pageSize }, signal },
        paginaSchema,
      ),
    obtenerPorId: (id: number | string, signal?: AbortSignal) =>
      solicitar(
        { method: "GET", url: `${url}/${encodeURIComponent(String(id))}`, signal },
        itemSchema,
      ),
    crear: (item: z.infer<T>, signal?: AbortSignal) =>
      solicitar(
        { method: "POST", url, data: item, signal },
        operacionNcfSchema,
      ),
    actualizar: (id: number | string, item: z.infer<T>, signal?: AbortSignal) =>
      solicitar(
        {
          method: "PUT",
          url: `${url}/${encodeURIComponent(String(id))}`,
          data: item,
          signal,
        },
        operacionNcfSchema,
      ),
    eliminar: (id: number | string, signal?: AbortSignal) =>
      solicitar(
        {
          method: "DELETE",
          url: `${url}/${encodeURIComponent(String(id))}`,
          signal,
        },
        operacionNcfSchema,
      ),
  };
};

export const saltosNcfApi = crearApiCrudNcf(
  "saltos",
  gendbfNcfSaltosSchema,
);

export const tiposNcfApi = crearApiCrudNcf(
  "tipos",
  ncfEncfTiposSchema,
);

export const tiposRetencionNcfApi = crearApiCrudNcf(
  "tipos-retencion",
  ncfTiposRetencionSchema,
);

export const registrosNcfApi = crearApiCrudNcf(
  "registros",
  gendbfNcfSchema,
);

export const secuenciasNcfApi = (() => {
  const url = "/api/tax/sequences";
  const paginaSchema = paginaNcfSchema(ncfEncfSecuenciaSchema);

  return {
    listar: (search: string, page: number, pageSize: number, signal?: AbortSignal) =>
      solicitar(
        { method: "GET", url, params: { search, page, pageSize }, signal },
        paginaSchema,
      ),
    /** 800: alta por pa_ncf_encf_registro_secuencia (la API valida solapes y asigna secuencia = inicio - 1). */
    crear: (form: SequenceForm) => createSequence(form),
    /** 800: modificación de solicitud, autorización, final y vencimiento. */
    actualizar: (id: number, form: SequenceForm) => updateSequence(id, form),
  };
})();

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

const crearApiConsultaReporteNcf = <T extends z.ZodTypeAny>(
  tipo: "606" | "607" | "608",
  registroSchema: T,
) => {
  const url = `/api/tax/reports/${tipo}`;

  return {
    listar: (period: string, page: number, pageSize: number, signal?: AbortSignal) =>
      solicitar(
        { method: "GET", url, params: { period, page, pageSize }, signal },
        paginaNcfSchema(registroSchema),
      ),
  };
};

export const ncf606Api = crearApiConsultaReporteNcf("606", ncf606RegistroSchema);
export const ncf607Api = crearApiConsultaReporteNcf("607", ncf607RegistroSchema);
export const ncf608Api = crearApiConsultaReporteNcf("608", ncf608RegistroSchema);
