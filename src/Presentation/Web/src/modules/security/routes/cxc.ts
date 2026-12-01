import type { RouteAccess } from "../access";

/** Procesos CxC: código de proceso (crear/anular) y de consulta (ver/imprimir) de nomdbfpermisos. */
export const cxcProcessCodes = {
  "registros-facturas": { process: 45, consult: 59 },
  "recibos-ingresos": { process: 46, consult: 60 },
  "notas-debito-credito": { process: 47, consult: 61 },
  "otros-ingresos": { process: 48, consult: 62 },
  "cheques-devueltos": { process: 49, consult: 63 },
  "cheques-futuros": { process: 104, consult: 109 },
  "cobros-adelantado": { process: 106, consult: 110 },
} as const;

export type CxcSlug = keyof typeof cxcProcessCodes;

export const cxcSlugs = Object.keys(cxcProcessCodes) as CxcSlug[];

export const isCxcSlug = (value: string): value is CxcSlug => value in cxcProcessCodes;

const base = "/cuentas-x-cobrar";

/** Rutas estáticas del área: el inicio acepta cualquier código; cada lista, su consulta o su proceso. */
export const cxcRoutes: Record<string, number[]> = {
  [base]: cxcSlugs.flatMap((slug) => [cxcProcessCodes[slug].consult, cxcProcessCodes[slug].process]),
  ...Object.fromEntries(cxcSlugs.map((slug) => [`${base}/${slug}`, [cxcProcessCodes[slug].consult, cxcProcessCodes[slug].process]])),
};

/** Pares [proceso, consulta] para `actionCodes` (crear usa el proceso; consultar/imprimir, la consulta). */
export const cxcActionPairs: Record<string, [number, number]> = Object.fromEntries(
  cxcSlugs.map((slug) => [`${base}/${slug}`, [cxcProcessCodes[slug].process, cxcProcessCodes[slug].consult]]),
);

/** Rutas dinámicas: nuevo/aplicar exigen crear con el proceso; detalle e impresión aceptan consulta o proceso. */
export function cxcRouteAccess(path: string): RouteAccess | null {
  const match = path.match(/^\/cuentas-x-cobrar\/([a-z-]+)\/([^/]+)(\/imprimir)?$/);
  if (!match || !isCxcSlug(match[1])) return null;
  const codes = cxcProcessCodes[match[1]];
  if (!match[3] && (match[2] === "nuevo" || (match[2] === "aplicar" && match[1] === "cobros-adelantado")))
    return { codes: [codes.process], capability: "create" };
  return { codes: [codes.consult, codes.process], capability: match[3] ? "print" : "consult" };
}
