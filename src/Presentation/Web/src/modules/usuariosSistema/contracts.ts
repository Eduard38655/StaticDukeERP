import { z } from "zod";

// Contratos de /api/system-users (programa 16). Fechas UTC en ISO; nunca incluyen hash ni versión de seguridad.
const fecha = z.string().nullable();

export const usuarioSistemaSchema = z.object({
  codigo: z.number(),
  nombre: z.string(),
  usuarioLegacy: z.string().nullable(),
  empleadoActivo: z.boolean(),
  tieneCuenta: z.boolean(),
  usuario: z.string().nullable(),
  bloqueado: z.boolean(),
  debeCambiarClave: z.boolean(),
  intentosFallidos: z.number(),
  claveCambiadaUtc: fecha,
  bloqueadoUtc: fecha,
  actualizadoUtc: fecha,
  actualizadoPor: z.number().nullable(),
  ultimoAccesoUtc: fecha,
  esAdministrador: z.boolean(),
});
export type UsuarioSistema = z.infer<typeof usuarioSistemaSchema>;

export const eventoAutenticacionSchema = z.object({
  id: z.number(),
  codigo: z.number().nullable(),
  nombre: z.string().nullable(),
  actor: z.number().nullable(),
  actorNombre: z.string().nullable(),
  evento: z.string(),
  direccionIp: z.string().nullable(),
  fechaUtc: z.string(),
});
export type EventoAutenticacion = z.infer<typeof eventoAutenticacionSchema>;

export const paginaEventosSchema = z.object({
  items: z.array(eventoAutenticacionSchema),
  page: z.number(),
  pageSize: z.number(),
  totalItems: z.number(),
  totalPages: z.number(),
});
export type PaginaEventos = z.infer<typeof paginaEventosSchema>;

export const estadosFiltro = ["todos", "con-cuenta", "sin-cuenta", "bloqueados", "cambio-pendiente"] as const;
export type EstadoFiltro = (typeof estadosFiltro)[number];

export interface FiltroAuditoria {
  codigo: string;
  evento: string;
  desde: string;
  hasta: string;
  page: number;
}
