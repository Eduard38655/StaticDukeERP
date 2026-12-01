import { solicitar } from "@/lib/http";
import {
  OrdenDetalleRespuestaSchema,
  PaginaOrdenSchema,
} from "@/schema/OrdeneSchema";
import type {
  OrdenDetalleRespuesta,
  PaginaOrden,
} from "@/Types/Ordenes/Ordenes.type";

export const GetAllOrdenes = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaOrden> =>
  solicitar(
    {
      method: "GET",
      url: "/api/orders/get-all-orders",
      params: { search, page, pageSize },
      signal,
    },
    PaginaOrdenSchema,
  );

export const GetOrdenById = (
  numfac: number,
  signal?: AbortSignal,
): Promise<OrdenDetalleRespuesta> =>
  solicitar(
    {
      method: "GET",
      url: `/api/orders/get-order-by/${numfac}`,
      signal,
    },
    OrdenDetalleRespuestaSchema,
  );
