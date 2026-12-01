import { z } from "zod";

export const valorCampoSchema = z.union([z.number(), z.string(), z.null()]);

export const catalogoItemSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  nulo: z.number(),
  campos: z.record(z.string(), valorCampoSchema),
});
export type CatalogoItem = z.infer<typeof catalogoItemSchema>;

export const paginaSchema = <T extends z.ZodType>(item: T) =>
  z.object({
    items: z.array(item),
    page: z.number(),
    pageSize: z.number(),
    totalItems: z.number(),
    totalPages: z.number(),
  });

export const paginaCatalogoSchema = paginaSchema(catalogoItemSchema);
export type PaginaCatalogo = z.infer<typeof paginaCatalogoSchema>;

export const opcionSchema = z.object({ valor: z.string(), texto: z.string() });
export type Opcion = z.infer<typeof opcionSchema>;

// ---------- 17 Configuración general ----------
export const configuracionItemSchema = z.object({
  numero: z.number(),
  descripcion: z.string(),
  tipo: z.string(),
  modulo: z.number(),
  valor1: z.number(),
  valor2: z.string().nullable(),
  valor3: z.string().nullable(),
  opciones: z.array(z.string()),
  secreto: z.boolean(),
  editable: z.boolean(),
});
export type ConfiguracionItem = z.infer<typeof configuracionItemSchema>;

export interface CambioConfiguracion {
  numero: number;
  valor1?: number | null;
  valor2?: string | null;
  valor3?: string | null;
}

// ---------- 705 Fecha y tasa ----------
export const fechaTasaSchema = z.object({
  fechaProcesos: z.string().nullable(),
  tasaDolar: z.number(),
  historial: z.array(
    z.object({ id: z.number(), fecha: z.string(), hora: z.string(), tasa: z.number(), fuente: z.string() }),
  ),
});
export type FechaTasa = z.infer<typeof fechaTasaSchema>;

// ---------- 16 Permisos ----------
export const usuarioPermisosSchema = z.object({
  codigo: z.number(),
  nombre: z.string(),
  usuario: z.string().nullable(),
  activo: z.boolean(),
});
export type UsuarioPermisos = z.infer<typeof usuarioPermisosSchema>;

export const permisoProgramaSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  menu: z.string(),
  tipo: z.number(),
  modulo: z.number(),
  orden: z.number(),
  consultar: z.boolean(),
  crear: z.boolean(),
  modificar: z.boolean(),
  cancelar: z.boolean(),
  imprimir: z.boolean(),
  asignado: z.boolean(),
});
export type PermisoPrograma = z.infer<typeof permisoProgramaSchema>;

export const otroPermisoSchema = z.object({ numero: z.number(), descripcion: z.string(), valor: z.number() });
export type OtroPermiso = z.infer<typeof otroPermisoSchema>;

export const permisosDeUsuarioSchema = z.object({
  usuario: usuarioPermisosSchema,
  programas: z.array(permisoProgramaSchema),
  otros: z.array(otroPermisoSchema),
});
export type PermisosDeUsuario = z.infer<typeof permisosDeUsuarioSchema>;

export type BanderaPermiso = "consultar" | "crear" | "modificar" | "cancelar" | "imprimir";

// ---------- 700 Empresa ----------
export const empresaDatosSchema = z.object({
  nombre: z.string(),
  direccion: z.string(),
  telefono: z.string(),
  correo: z.string(),
  rnc: z.string(),
  razonSocial: z.string().nullable(),
  nombreComercial: z.string().nullable(),
  actividadEconomica: z.string().nullable(),
  telefonoEmisor: z.string().nullable(),
  telefonoEmisor2: z.string().nullable(),
  sitioWeb: z.string().nullable(),
});
export type EmpresaDatos = z.infer<typeof empresaDatosSchema>;
export const empresaSchema = z.object({ codigo: z.number(), datos: empresaDatosSchema, nulo: z.number() });
export type Empresa = z.infer<typeof empresaSchema>;

// ---------- 704 Cambio de precio ----------
export const productoPrecioSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  referencia: z.string().nullable(),
  departamento: z.number(),
  departamentoDescripcion: z.string().nullable(),
  marca: z.number(),
  marcaDescripcion: z.string().nullable(),
  costo: z.number(),
  precioContado: z.number(),
  precioCredito: z.number(),
  precioEspecial: z.number(),
});
export type ProductoPrecio = z.infer<typeof productoPrecioSchema>;

const preciosSchema = z.object({ precioContado: z.number(), precioCredito: z.number(), precioEspecial: z.number() });
export type Precios = z.infer<typeof preciosSchema>;

export const nuevoPrecioSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  costo: z.number(),
  anterior: preciosSchema,
  nuevo: preciosSchema,
  bajoCosto: z.boolean(),
});
export type NuevoPrecio = z.infer<typeof nuevoPrecioSchema>;

export const resumenCambioPrecioSchema = z.object({
  total: z.number(),
  bajoCosto: z.number(),
  muestra: z.array(nuevoPrecioSchema),
});
export type ResumenCambioPrecio = z.infer<typeof resumenCambioPrecioSchema>;

export interface CambioPrecioSolicitud {
  departamento: number | null;
  marca: number | null;
  search: string | null;
  productos: number[] | null;
  contado: boolean;
  credito: boolean;
  especial: boolean;
  tipo: "porcentaje" | "monto";
  valor: number;
}

// ---------- 707 Tasas de ITBIS ----------
export const tasaItbisSchema = z.object({
  numero: z.number(),
  desde: z.string(),
  hasta: z.string(),
  tasa1: z.number(),
  tasa2: z.number(),
});
export type TasaItbis = z.infer<typeof tasaItbisSchema>;

// ---------- 6 Componentes ----------
export const componenteSchema = z.object({
  producto: z.number(),
  componente: z.number(),
  descripcion: z.string().nullable(),
  referencia: z.string().nullable(),
  cantidad: z.number(),
});
export type Componente = z.infer<typeof componenteSchema>;

// ---------- 708 Acerca de ----------
export const acercaDeSchema = z.object({
  sistema: z.string(),
  version: z.string(),
  entorno: z.string(),
  fechaServidorUtc: z.string(),
  descripcion: z.string(),
});
export type AcercaDe = z.infer<typeof acercaDeSchema>;
