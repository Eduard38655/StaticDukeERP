import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { z } from "zod";
import { bankAccountsGroupPaginaSchema, bankPaginaSchema } from "@/api/Banks";
import { solicitarEstatico } from "./staticApi";

const rowSchema = z.object({
  id: z.number(),
  codban: z.coerce.number(),
  name: z.string(),
  status: z.enum(["open", "closed"]),
});

const listSchema = z.object({
  items: z.array(rowSchema),
  page: z.number(),
  totalPages: z.number(),
});

const createSchema = rowSchema;

describe("API estática", () => {
  const saved = new Map<string, string>();

  beforeEach(() => {
    saved.clear();
    vi.stubGlobal("window", {
      location: { origin: "http://localhost:5173" },
      localStorage: {
        getItem: (key: string) => saved.get(key) ?? null,
        setItem: (key: string, value: string) => saved.set(key, value),
      },
    });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.unstubAllEnvs();
    vi.resetModules();
  });

  it("genera respuestas válidas con varios registros ficticios", () => {
    const result = solicitarEstatico(
      { method: "GET", url: "/api/widgets" },
      listSchema,
    );

    expect(result.items).toHaveLength(3);
    expect(result.items.map((item) => item.id)).toEqual([1, 2, 3]);
    expect(result.items.map((item) => item.codban)).toEqual([1, 2, 3]);
    expect(result.items.every((item) => item.status === "open")).toBe(true);
    expect(result.page).toBe(1);
    expect(result.totalPages).toBe(1);
  });

  it("genera valores distintos que cumplen el contrato real de bancos", () => {
    const result = solicitarEstatico(
      { method: "GET", url: "/api/banks" },
      bankPaginaSchema,
    );

    expect(result.items.map((item) => item.codban)).toEqual([1, 2, 3]);
    expect(result.items.every((item) => item.desban !== null)).toBe(true);
  });

  it("distingue identificadores de listas anidadas para evitar claves repetidas", () => {
    const result = solicitarEstatico(
      { method: "GET", url: "/api/banks/accounts-groups" },
      bankAccountsGroupPaginaSchema,
    );

    expect(result.items.map((group) => group.banco[0]?.codban)).toEqual([1, 2, 3]);
  });

  it("mantiene los registros creados en el almacenamiento local y los incluye en listados", () => {
    const created = solicitarEstatico(
      {
        method: "POST",
        url: "/api/widgets",
        data: { id: 8, name: "Artículo de prueba", status: "open" },
      },
      createSchema,
    );
    const listed = solicitarEstatico(
      { method: "GET", url: "/api/widgets" },
      listSchema,
    );

    expect(created.name).toBe("Artículo de prueba");
    expect(listed.items).toHaveLength(4);
    expect(listed.items.some((item) => item.name === "Artículo de prueba")).toBe(true);
    expect(saved.has("dukeerp-demo-mutations-v1")).toBe(true);
  });

  it("usa el transporte estático en ejecución fuera de las pruebas", async () => {
    vi.stubEnv("MODE", "production");
    const { ES_MODO_ESTATICO, solicitar } = await import("./http");
    const result = await solicitar(
      { method: "GET", url: "/api/widgets" },
      listSchema,
    );

    expect(ES_MODO_ESTATICO).toBe(true);
    expect(result.items).toHaveLength(3);
  });
});
