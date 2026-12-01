import type { AxiosAdapter, AxiosRequestConfig } from "axios";
import { z } from "zod";

const STORAGE_KEY = "dukeerp-demo-mutations-v1";

const storedMutationSchema = z.object({
  path: z.string(),
  resource: z.string(),
  method: z.string(),
  data: z.unknown(),
  response: z.unknown(),
  deleted: z.boolean(),
});

type StoredMutation = z.infer<typeof storedMutationSchema>;

function classicSchema(schema: z.core.$ZodType): z.ZodType {
  return schema as z.ZodType;
}

const actionSegments = new Set([
  "anular",
  "cancel",
  "close",
  "create",
  "delete",
  "edit",
  "eliminar",
  "logout",
  "procesar",
  "process",
  "web",
]);

const resourceAliases: Record<string, string> = {
  clientes: "cliente",
  colors: "color",
  customers: "customer",
  departamentos: "departamento",
  employees: "employee",
  facturas: "factura",
  invoices: "invoice",
  items: "item",
  marcas: "marca",
  modelos: "modelo",
  products: "product",
  suplidores: "suplidor",
  suppliers: "supplier",
  unidades: "unidad",
  vehiculos: "vehiculo",
  vehicles: "vehicle",
};

function requestPath(url: string | undefined): string {
  const path = (url ?? "/").split("?")[0] || "/";
  return path.startsWith("/") ? path : `/${path}`;
}

function resourcePath(path: string): string {
  const segments = path.split("/").filter(Boolean);
  if (actionSegments.has(segments.at(-1)?.toLowerCase() ?? "")) segments.pop();
  if (/^\d+$/.test(segments.at(-1) ?? "")) segments.pop();
  const last = segments.at(-1);
  if (last) {
    const operation = /^(obtener|listar|buscar|create|crear|guardar|save|update|actualizar|modificar|editar|delete|eliminar|borrar|remove|get|list)-/i;
    const normalized = last.replace(operation, "");
    segments[segments.length - 1] = resourceAliases[normalized.toLowerCase()] ?? normalized;
  }
  return `/${segments.join("/")}`;
}

function mutationId(path: string): string | null {
  const segments = path.split("/").filter(Boolean);
  if (actionSegments.has(segments.at(-1)?.toLowerCase() ?? "")) segments.pop();
  const id = segments.at(-1);
  return id && /^\d+$/.test(id) ? id : null;
}

function readMutations(): StoredMutation[] {
  if (typeof window === "undefined") return [];
  const saved = window.localStorage.getItem(STORAGE_KEY);
  return saved ? z.array(storedMutationSchema).parse(JSON.parse(saved)) : [];
}

function writeMutation(mutation: StoredMutation): void {
  if (typeof window === "undefined") {
    throw new Error("Los datos de demostración solo se pueden guardar desde el navegador.");
  }
  const mutations = readMutations();
  const previous = mutation.method === "PUT" || mutation.method === "PATCH"
    ? mutations.filter((item) => item.path !== mutation.path)
    : mutations;
  window.localStorage.setItem(
    STORAGE_KEY,
    JSON.stringify([...previous, mutation].slice(-500)),
  );
}

function recordStaticRequest(config: AxiosRequestConfig): void {
  const path = requestPath(config.url);
  const method = (config.method ?? "GET").toUpperCase();
  if (method === "GET" || method === "HEAD" || method === "OPTIONS") return;
  writeMutation({
    path,
    resource: resourcePath(path),
    method,
    data: config.data ?? null,
    response: null,
    deleted: method === "DELETE",
  });
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === "object" && !Array.isArray(value);
}

function sampleString(schema: z.ZodType, field: string, index: number): unknown {
  const name = field.toLowerCase();
  const candidates = /email|correo/.test(name)
    ? ["example@gmail.com", "demo@example.com", "usuario"]
    : /rnc|taxid/.test(name)
      ? ["101-12345-6", "101123456", "Dato de demostración"]
    : /date|fecha|time|hora/.test(name)
      ? ["2026-01-15T12:00:00.000Z", "2026-01-15", "15/01/2026", "Dato de demostración"]
      : /plate|placa/.test(name)
        ? ["A123456", "DEMO-001", "Dato de demostración"]
        : /name|nombre|description|descripcion|title|titulo|client|cliente|supplier|suplidor|employee|empleado|^des|^nom/.test(name)
          ? [`Registro de demostración ${index + 1}`, "Demo ERP", "Dato de demostración"]
          : /code|codigo|number|numero|ncf|^cod|^ref|^bar/.test(name)
            ? [`DEMO-${String(index + 1).padStart(3, "0")}`, "000001", "1", "Dato de demostración"]
            : ["Dato de demostración", "DEMO-001", "1", ""];
  for (const candidate of candidates) {
    const result = schema.safeParse(candidate);
    if (result.success) return result.data;
  }
  return undefined;
}

function sampleNumber(schema: z.ZodType, field: string, index: number): unknown {
  const name = field.toLowerCase();
  const candidates = /pagesize|limit/.test(name)
    ? [25, 10, 1, 0]
    : /^(page|pagenumber|totalpages)$/.test(name)
      ? [1, 0, 2]
      : /^(id|number|numero|code|codigo)$/.test(name) || /^id|id$|^cod|^num|number|numero/.test(name)
        ? [index + 1, 1, 2, 0]
        : /^(nulo|disabled|deleted|anulado)$/.test(name)
          ? [0, 1]
          : /percent|porcentaje|discount|descuento/.test(name)
            ? [0, 10, 1, 100]
            : /tax|itbis/.test(name)
              ? [18, 0, 1]
              : /totalitems|count|cantidad|quantity|stock|existencia|^exi/.test(name)
                ? [3, 1, 0]
                : /year|ano/.test(name)
                  ? [2026, 1, 0]
                  : /price|precio|^pre|amount|importe|total|balance|saldo|salary|sueldo|subtotal|^cos|^mon/.test(name)
                    ? [1250, 250, 1, 0]
                    : [1, 2, 0, 100];
  for (const candidate of candidates) {
    const result = schema.safeParse(candidate);
    if (result.success) return result.data;
  }
  return undefined;
}

function createStaticSample(schema: z.ZodType, field = "", index = 0): unknown {
  if (schema instanceof z.ZodString) {
    const value = sampleString(schema, field, index);
    const parsed = schema.safeParse(value);
    if (parsed.success) return schema.parse(value);
  }

  if (schema instanceof z.ZodNumber) {
    const value = sampleNumber(schema, field, index);
    const parsed = schema.safeParse(value);
    if (parsed.success) return schema.parse(value);
  }

  if (schema instanceof z.ZodBoolean) {
    const parsed = schema.safeParse(true);
    if (parsed.success) return schema.parse(true);
  }

  if (schema instanceof z.ZodDate) {
    const value = new Date("2026-01-15T12:00:00.000Z");
    const parsed = schema.safeParse(value);
    if (parsed.success) return schema.parse(value);
  }

  if (schema instanceof z.ZodEnum) {
    for (const option of schema.options) {
      const parsed = schema.safeParse(option);
      if (parsed.success) return schema.parse(option);
    }
  }

  if (schema instanceof z.ZodObject) {
    const value = Object.fromEntries(
      Object.entries(schema.shape).map(([key, child]) => [
        key,
        createStaticSample(child, key, index),
      ]),
    );
    if (schema.safeParse(value).success) return schema.parse(value);
  }

  if (schema instanceof z.ZodArray) {
    for (const count of [3, 1, 0]) {
      const value = Array.from({ length: count }, (_, itemIndex) =>
        createStaticSample(classicSchema(schema.element), field, index + itemIndex),
      );
      if (schema.safeParse(value).success) return schema.parse(value);
    }
  }

  const undefinedValue = schema.safeParse(undefined);
  if (
    undefinedValue.success &&
    undefinedValue.data !== undefined &&
    undefinedValue.data !== null &&
    undefinedValue.data !== ""
  ) {
    return undefinedValue.data;
  }

  const numericSample = sampleNumber(schema, field, index);
  if (schema.safeParse(numericSample).success) return schema.parse(numericSample);

  const stringSample = sampleString(schema, field, index);
  if (schema.safeParse(stringSample).success) return schema.parse(stringSample);

  for (const candidate of [
    /^(des|name|nombre|description|descripcion|title|titulo|client|cliente|supplier|suplidor|employee|empleado)/i.test(field)
      ? `Registro de demostración ${index + 1}`
      : "Registro de demostración",
    "2026-01-15T12:00:00.000Z",
    new Date("2026-01-15T12:00:00.000Z"),
    "1",
    1,
    false,
    true,
    {},
    [],
  ]) {
    const parsed = schema.safeParse(candidate);
    if (parsed.success) return schema.parse(candidate);
  }

  const nullValue = schema.safeParse(null);
  if (nullValue.success) return nullValue.data;

  throw new Error(
    `No se pudo crear un dato de demostración para el contrato ${field || "de la respuesta"}.`,
  );
}

function mergeRequestData(sample: unknown, data: unknown): unknown {
  if (!isRecord(sample) || !isRecord(data)) return sample;
  return { ...sample, ...data };
}

function recordForArrayItem(schema: z.ZodType, mutation: StoredMutation): unknown | null {
  const response = schema.safeParse(mutation.response);
  if (response.success) return schema.parse(mutation.response);
  const candidate = mergeRequestData(createStaticSample(schema), mutation.data);
  const parsed = schema.safeParse(candidate);
  return parsed.success ? parsed.data : null;
}

function applyMutationsToArray(
  schema: z.ZodArray,
  items: unknown[],
  mutations: StoredMutation[],
): unknown[] {
  let result = items;
  for (const mutation of mutations) {
    const id = mutationId(mutation.path);
    if (mutation.deleted && id) {
      result = result.filter((item) => {
        if (!isRecord(item)) return true;
        const values = ["id", "number", "code", "clientId", "productId", "employeeCode"]
          .map((key) => item[key])
          .filter((value) => value !== undefined)
          .map(String);
        return !values.includes(id);
      });
      continue;
    }

    if (mutation.deleted) continue;
    const record = recordForArrayItem(classicSchema(schema.element), mutation);
    if (record === null) continue;

    if (id) {
      result = result.filter((item) => {
        if (!isRecord(item)) return true;
        return !["id", "number", "code", "clientId", "productId", "employeeCode"]
          .some((key) => item[key] !== undefined && String(item[key]) === id);
      });
    }
    result = [...result, record];
  }
  return result;
}

function withMutations(
  schema: z.ZodType,
  value: unknown,
  mutations: StoredMutation[],
): unknown {
  if (!mutations.length) return schema.parse(value);

  if (schema instanceof z.ZodArray && Array.isArray(value)) {
    return schema.parse(applyMutationsToArray(schema, value, mutations));
  }

  if (schema instanceof z.ZodObject && isRecord(value)) {
    for (const [key, child] of Object.entries(schema.shape)) {
      const items = value[key];
      if (child instanceof z.ZodArray && Array.isArray(items)) {
        const parsed = schema.safeParse({
          ...value,
          [key]: applyMutationsToArray(child, items, mutations),
        });
        if (parsed.success) return schema.parse({
          ...value,
          [key]: applyMutationsToArray(child, items, mutations),
        });
      }
    }
  }

  return schema.parse(value);
}

export function solicitarEstatico<T>(
  config: AxiosRequestConfig,
  schema: z.ZodType<T>,
): T {
  const path = requestPath(config.url);
  const method = (config.method ?? "GET").toUpperCase();
  const resource = resourcePath(path);

  if (method === "GET" || method === "HEAD") {
    const value = createStaticSample(schema);
    const mutations = readMutations().filter((item) => item.resource === resource);
    return schema.parse(withMutations(schema, value, mutations));
  }

  const response = createStaticSample(schema);
  const merged = mergeRequestData(response, config.data);
  const parsed = schema.safeParse(merged);
  const result = parsed.success ? parsed.data : schema.parse(response);

  writeMutation({
    path,
    resource,
    method,
    data: config.data ?? null,
    response: result,
    deleted: method === "DELETE",
  });
  return schema.parse(result);
}

export const staticAxiosAdapter: AxiosAdapter = async (config) => {
  recordStaticRequest(config);
  return {
    data: undefined,
    status: 204,
    statusText: "No Content",
    headers: {},
    config,
  };
};
