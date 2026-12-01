// Rutas del grupo Cuentas por pagar y Bancos con sus códigos legacy (invdbfprogramas).
// Se aplican después del mapa base, así que sustituyen las entradas previas de las mismas rutas.
export const cxpBancosRouteAccess: Record<string, number[]> = {
  "/cuentas-x-pagar": [79, 68, 69, 70, 80, 81],
  "/cuentas-x-pagar/egresos": [82, 71],
  "/cuentas-x-pagar/reportes": [119, 73, 74, 75, 76, 82],
  "/caja-chica": [72],
  "/caja-chica/reportes": [72],
  "/bancos/procesos/solicitudes": [426],
  "/bancos/procesos/cheques": [427],
  "/bancos/procesos/conciliacion": [428],
  "/bancos/reportes": [429, 451, 452],
};
