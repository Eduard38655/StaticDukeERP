import { z } from "zod";
import { ErrorApi, solicitar } from "@/lib/http";

const pagina = <T extends z.ZodType>(item: T) => z.object({
  items: z.array(item),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

// ==========================================
// VEHÍCULOS
// ==========================================

export const vehiculoSchema = z.object({
  codVeh: z.coerce.number(),
  plaVeh: z.string(),
  anoVeh: z.coerce.number(),
  codCli: z.coerce.number(),
  nulo: z.coerce.number(),
  desVeh: z.string(),
  kmsCam: z.coerce.number(),
  tieCam: z.coerce.number(),
  desMar: z.string(),
  desMod: z.string(),
  desCol: z.string(),
  nomCli: z.string(),
});

export type Vehiculo = z.infer<typeof vehiculoSchema>;

export const buscarVehiculos = (search: string, signal?: AbortSignal) =>
  solicitar({ url: "/api/vehiculos", params: { search: search.trim(), page: 1, pageSize: 30 }, signal }, pagina(vehiculoSchema));

export const obtenerVehiculo = (id: number, signal?: AbortSignal) =>
  solicitar({ url: `/api/vehiculos/${id}`, signal }, vehiculoSchema);

export const descripcionVehiculo = (vehiculo: Vehiculo) =>
  vehiculo.desVeh.trim() || `${vehiculo.desMar.trim()} ${vehiculo.desMod.trim()}`.trim();

// ==========================================
// PRODUCTOS
// ==========================================

export const productoSchema = z.object({
  codPro: z.coerce.number(),
  desPro: z.string(),
  exiPro: z.coerce.number(),
  refPro: z.string(),
  barPro: z.string(),
  itbPro: z.coerce.number(),
  preCon: z.coerce.number(),
  prePro: z.coerce.number(),
  nulo: z.coerce.number(),
  abrUni: z.string(),
});

export type Producto = z.infer<typeof productoSchema>;

export const precioSugerido = (producto: Producto) => producto.preCon > 0 ? producto.preCon : producto.prePro;

export const obtenerProducto = (id: number, signal?: AbortSignal) =>
  solicitar({ url: `/api/inventario/obtener-item/${id}`, signal }, productoSchema);

// Solo productos activos (nulo = 0) pueden ir en una pre-factura; el backend rechaza los demás.
// Si se escribe un código numérico se resuelve también por código exacto y se pone primero.
export async function buscarProductos(search: string, signal?: AbortSignal): Promise<Producto[]> {
  const texto = search.trim();
  const porCodigo = /^\d{1,9}$/.test(texto)
    ? obtenerProducto(Number(texto), signal).catch((error: unknown) => {
      if (error instanceof ErrorApi && error.status === 404) return null;
      throw error;
    })
    : Promise.resolve(null);
  const [exacto, respuesta] = await Promise.all([
    porCodigo,
    solicitar({ url: "/api/inventario/obtener-items", params: { search: texto, page: 1, pageSize: 30 }, signal }, pagina(productoSchema)),
  ]);
  const activos = respuesta.items.filter((item) => item.nulo === 0);
  if (exacto && exacto.nulo === 0) return [exacto, ...activos.filter((item) => item.codPro !== exacto.codPro)];
  return activos;
}
