import { solicitar } from "@/lib/http";
import { z } from "zod";

export const customerSchema = z
  .object({
    codcli: z.coerce.number(),
    nomcli: z.string(),
    dircli: z.string(),
    telcli: z.string(),

    codven: z.coerce.number(),
    codciu: z.coerce.number(),
    codtip: z.coerce.number(),
    codrut: z.coerce.number(),

    dianac: z.coerce.number(),
    mesnac: z.coerce.number(),

    noitbi: z.coerce.number(),
    nocheq: z.coerce.number(),
    cueinc: z.coerce.number(),
    codcon: z.coerce.number(),

    rnccli: z.string(),
    celcli: z.string(),
    faxcli: z.string(),

    tipncf: z.coerce.number(),
    nulo: z.coerce.number(),

    balcli: z.coerce.number(),
    fecing: z.string(),

    emacli: z.string(),

    limcre: z.coerce.number(),

    refcli: z.string(),
    repcli: z.string(),
    alecli: z.string(),

    monpag: z.coerce.number(),
    fecpag: z.string(),

    numpag: z.string(),

    codesec: z.coerce.number().nullable(),
  })
  .passthrough();

export const customerPaginaSchema = z.object({
  items: customerSchema.array(),

  page: z.coerce.number(),

  pageSize: z.coerce.number(),

  totalItems: z.coerce.number(),

  totalPages: z.coerce.number(),
});

export type PaginaCustomer = z.infer<typeof customerPaginaSchema>;
export type Customer = z.infer<typeof customerSchema>;

export function obtenerCustomer(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
) {
  return solicitar(
    {
      method: "GET",
      url: "/api/customers/obtener-customers",
      params: {
        search,
        page,
        pageSize,
      },
      signal,
    },
    customerPaginaSchema,
  );
}

const deleteCustomerSchema = z.object({
  success: z.boolean(),
});
export function deleteCustomer(CustomerId: number) {
  return solicitar(
    {
      method: "DELETE",
      url: `/api/customers/delete-customer/${CustomerId}`,
    },
    deleteCustomerSchema,
  );
}

export function findCustomerById(CustomerId: number) {
  return solicitar(
    {
      method: "GET",
      url: `/api/customers/get-customer/${CustomerId}`,
    },
    customerSchema,
  );
}

// ==========================================
// DATOS PARA ACTUALIZAR
// ==========================================

export const updateCustomerSchema = z.object({
  nomcli: z.string(),
  dircli: z.string(),
  telcli: z.string(),
  celcli: z.string(),
  faxcli: z.string(),
  emacli: z.string(),
  rnccli: z.string(),
  fecing: z.string(),
  codciu: z.number(),
  limcre: z.number().min(0),
});
export type UpdateCustomer = z.infer<typeof updateCustomerSchema>;

const customerCatalogOptionSchema = z.object({
  code: z.coerce.number(),
  description: z.string(),
});

const customerCatalogsSchema = z.object({
  conditions: customerCatalogOptionSchema.array(),
  customerTypes: customerCatalogOptionSchema.array(),
  cities: customerCatalogOptionSchema.array(),
  departments: customerCatalogOptionSchema.array(),
});

export const createCustomerSchema = updateCustomerSchema.omit({ fecing: true, faxcli: true }).extend({
  codtip: z.number().int().positive(),
  codcon: z.number().int().positive(),
  limcre: z.number().min(0),
  discounts: z.array(z.object({
    departmentId: z.number().int().positive(),
    discountPercent: z.number().min(0).max(100),
  })),
});

export type CustomerCatalogs = z.infer<typeof customerCatalogsSchema>;
export type CreateCustomer = z.infer<typeof createCustomerSchema>;

export function getCustomerCatalogs(signal?: AbortSignal) {
  return solicitar(
    {
      method: "GET",
      url: "/api/customers/catalogs",
      signal,
    },
    customerCatalogsSchema,
  );
}

// ==========================================
// ACTUALIZAR CLIENTE
// ==========================================

export function updatebyId(customerId: number, customer: UpdateCustomer) {
  return solicitar(
    {
      method: "PATCH",
      url: `/api/customers/update-customer/${customerId}`,
      data: customer,
    },
    z.object({ success: z.boolean() }),
  );
}

export function InsertarCliente(customer: CreateCustomer) {
  return solicitar(
    {
      method: "POST",
      url: `/api/customers/insert-customer`,
      data: customer,
    },
    customerSchema,
  );
}

// ==========================================
// VALIDACIÓN DE RNC (cliente existente + padrón DGII)
// ==========================================

export const rncLookupSchema = z.object({
  rncNormalizado: z.string(),
  clienteExistente: z
    .object({
      codcli: z.coerce.number(),
      nomcli: z.string(),
      rnccli: z.string(),
      limcre: z.coerce.number(),
    })
    .nullable(),
  clientesEncontrados: z.array(z.object({
    codcli: z.coerce.number(),
    nomcli: z.string(),
    rnccli: z.string(),
    limcre: z.coerce.number(),
    fuente: z.string(),
  })),
  dgii: z
    .object({
      nombreEmpresa: z.string(),
      estatus: z.string().nullable(),
    })
    .nullable(),
});

export type RncLookup = z.infer<typeof rncLookupSchema>;

export function consultarRnc(rnc: string, signal?: AbortSignal) {
  return solicitar(
    {
      method: "GET",
      url: "/api/customers/lookup-rnc",
      params: { rnc },
      signal,
    },
    rncLookupSchema,
  );
}
