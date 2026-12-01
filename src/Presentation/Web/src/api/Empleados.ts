import { solicitar } from "@/lib/http";
import { z } from "zod";

// ==========================================
// 1. HORARIO
// ==========================================

export const horarioSchema = z.object({
  codHor: z.coerce.number(),

  desHor: z.string(),

  entMan: z.string(),

  entTar: z.string(),

  salMan: z.string(),

  salTar: z.string(),

  nulo: z.coerce.number().default(0),
});

export type Horario = z.infer<typeof horarioSchema>;

// ==========================================
// 2. PERMISO
// ==========================================

export const permisoSchema = z.object({
  numReg: z.coerce.number(),

  codUsu: z.coerce.number(),

  desReg: z.string(),

  perUsu: z.coerce.number(),

  perCre: z.coerce.number(),

  perMod: z.coerce.number(),

  perCan: z.coerce.number(),

  perImp: z.coerce.number(),

  perCod: z.coerce.number(),

  seccion: z.string(),
});

export type Permiso = z.infer<typeof permisoSchema>;

// ==========================================
// 3. DETALLE DE NÓMINA
// ==========================================

export const detalleNominaSchema = z.object({
  numNom: z.coerce.number(),

  codEmp: z.coerce.number(),

  monNom: z.coerce.number(),

  numChe: z.coerce.number().nullable().optional(),

  numReg: z.coerce.number(),
});

export type DetalleNomina = z.infer<typeof detalleNominaSchema>;

// ==========================================
// 4. DETALLE DE NÓMINA 2
// ==========================================

export const detalleNomina2Schema = z.object({
  numNom: z.coerce.number(),

  codEmp: z.coerce.number(),

  codTip: z.coerce.number(),

  valor: z.coerce.number(),
});

export type DetalleNomina2 = z.infer<typeof detalleNomina2Schema>;

// ==========================================
// 5. EMPLEADO
// ==========================================

export const empleadoSchema = z.object({
  codEmp: z.coerce.number(),

  nomEmp: z.string(),

  dirEmp: z.string(),

  telEmp: z.string(),

  cedEmp: z.string(),

  celEmp: z.string().nullable().optional(),

  codDep: z.coerce.number(),

  codHor: z.coerce.number(),


  carEmp: z.string(),

  sueEmp: z.coerce.number(),

  venEmp: z.coerce.number(),

  tipNom: z.coerce.number(),

  tipPag: z.coerce.number(),

  refEmp: z.string(),

  cueBan: z.string(),

  cuoPre: z.coerce.number(),

  fecIng: z.string(),

  fecNac: z.string(),

  sinAfp: z.coerce.number(),

  sinArs: z.coerce.number(),

  sinIsr: z.coerce.number(),

  nulo: z.coerce.number().default(0),

  balEmp: z.coerce.number(),

  empMec: z.coerce.number().nullable().optional(),

  vacEmp: z.coerce.number().nullable().optional(),

  codAlm: z.coerce.number().nullable().optional(),

  disEmp: z.string().nullable().optional(),

  nomUsu: z.string().nullable().optional(),

  pantalla: z.coerce.number().nullable().optional(),

  noNomina: z.coerce.number().nullable().optional(),

  motSal: z.string().nullable().optional(),

  emaEmp: z.string().nullable().optional(),

  fecSal: z.string().nullable().optional(),

  carnet: z.string().nullable().optional(),

  tipEmp: z.coerce.number().nullable().optional(),

  codNac: z.string().nullable().optional(),

  codCar: z.string().nullable().optional(),
});

export type Empleado = z.infer<typeof empleadoSchema>;

// ==========================================
// 6. EMPLEADO CON RELACIONES
// ==========================================

export const empleadoDetalleSchema = empleadoSchema.extend({
  horario: horarioSchema.nullable().optional(),

  permisos: z.array(permisoSchema).default([]),

  detallesNomina: z.array(detalleNominaSchema).default([]),

  detallesNomina2: z.array(detalleNomina2Schema).default([]),
});

export type EmpleadoDetalle = z.infer<typeof empleadoDetalleSchema>;

// ==========================================
// 7. RESPUESTA ELIMINAR EMPLEADO
// ==========================================

export const eliminarEmpleadoSchema = z.object({
  success: z.boolean(),

  message: z.string(),
});

export type EliminarEmpleadoResponse = z.infer<typeof eliminarEmpleadoSchema>;

// ==========================================
// 8. RESPUESTA PAGINACIÓN
// ==========================================

export const empleadosPaginaSchema = z.object({
  items: z.array(empleadoSchema),

  page: z.coerce.number(),

  pageSize: z.coerce.number(),

  totalItems: z.coerce.number(),

  totalPages: z.coerce.number(),
});

export type PaginaEmpleados = z.infer<typeof empleadosPaginaSchema>;

// ==========================================
// 9. OBTENER EMPLEADOS
// ==========================================

export function obtenerEmpleados(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaEmpleados> {
  return solicitar(
    {
      method: "GET",

      url: "/employees/users",

      params: {
        search,
        page,
        pageSize,
      },

      signal,
    },

    empleadosPaginaSchema,
  );
}

// ==========================================
// 10. ELIMINAR EMPLEADO
// ==========================================

export function eliminarEmpleado(
  EmployeeId: number,
): Promise<EliminarEmpleadoResponse> {
  return solicitar(
    {
      method: "DELETE",

      url: `/employees/delete-users/${EmployeeId}`,
    },

    eliminarEmpleadoSchema,
  );
}

// ==========================================
// 11. BUSCAR EMPLEADO POR ID
// ==========================================

export function EncontrarEmpleado(
  EmployeeId: number,
): Promise<EmpleadoDetalle> {
  return solicitar(
    {
      method: "GET",

      url: `/employees/find-users/${EmployeeId}`,
    },

    empleadoDetalleSchema,
  );
}
