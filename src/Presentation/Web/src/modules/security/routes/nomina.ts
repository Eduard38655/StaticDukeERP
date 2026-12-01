// Rutas y permisos del área de nómina (códigos legacy dbo.invdbfprogramas 500–576; 500 abre las pestañas de RR. HH.).
export const codigosNomina = [500, 501, 502, 503, 504, 505, 525, 526, 527, 528, 529, 550, 551, 575, 576];

export const nominaRoutes: Record<string, number[]> = {
  "/nomina": codigosNomina,
};

export function nominaRouteAccess(clean: string): { codes: number[]; capability: "consult" | "create" | "print" } | null {
  if (clean === "/empleados/nuevo") return { codes: [500], capability: "create" };
  if (/^\/nomina\/[a-z-]+$/.test(clean)) return { codes: codigosNomina, capability: "consult" };
  const imprimir = clean.match(/^\/nomina\/imprimir\/([a-z-]+)$/);
  // RR. HH.: cartas y salidas (nomrepdespidos*) con 550; regalía (nomrepnomina009) con 551.
  if (imprimir) return { codes: [/^(empleados-|rrhh-carta-|rrhh-salidas)/.test(imprimir[1]) ? 550 : 551], capability: "print" };
  return null;
}
