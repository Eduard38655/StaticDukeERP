// src/Types/Ordenes/Ordenes.type.ts
import { z } from "zod";
import {
  OrdenClienteSchema,
  OrdenDetalleRespuestaSchema,
  OrdenDetalleSchema,
  OrdenEmpleadoSchema,
  OrdenOriginalSchema,
  OrdenSchema,
  PaginaOrdenSchema,
} from "@/schema/OrdeneSchema"; // ajusta la ruta si es necesario

export type Orden = z.infer<typeof OrdenSchema>;
export type OrdenDetalle = z.infer<typeof OrdenDetalleSchema>;
export type OrdenOriginal = z.infer<typeof OrdenOriginalSchema>;
export type OrdenCliente = z.infer<typeof OrdenClienteSchema>;
export type OrdenEmpleado = z.infer<typeof OrdenEmpleadoSchema>;
export type PaginaOrden = z.infer<typeof PaginaOrdenSchema>;
export type OrdenDetalleRespuesta = z.infer<typeof OrdenDetalleRespuestaSchema>;
export type CalculosOrdenes = PaginaOrden["calculos"];
