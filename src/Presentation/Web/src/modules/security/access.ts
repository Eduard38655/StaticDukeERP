import type { Sesion } from "@/Views/usuarios/tipos";
import { ES_MODO_ESTATICO } from "@/lib/http";
import { cxcActionPairs, cxcRouteAccess, cxcRoutes } from "./routes/cxc";
import { inventoryReportRoutes } from "./routes/inventoryReports";
import { contabilidadExtraCodes, contabilidadFiscalPrintRoutes, contabilidadFiscalRoutes } from "./routes/contabilidadFiscal";
import { nominaRouteAccess, nominaRoutes } from "./routes/nomina";
import { catalogosRouteCodes } from "./routes/catalogos";
import { usuariosRouteCodes } from "./routes/usuarios";
import { inventoryProcessRouteCodes } from "./routes/inventoryProcesses";
import { inventoryTransferRouteCodes } from "./routes/inventoryTransfers";
import { cxpBancosRouteAccess } from "./routes/cxpBancos";
import { facturacionRouteCodes } from "./routes/facturacion";
import { contabilidadVehiculosPrintRoutes } from "./routes/contabilidadVehiculos";

export type Capability = "consult" | "create" | "modify" | "cancel" | "print";
export interface RouteAccess {
  codes: number[];
  capability: Capability;
}

export function hasAccess(
  session: Sesion | null,
  code: number,
  capability: Capability = "consult",
): boolean {
  if (ES_MODO_ESTATICO) return session !== null;
  if (
    !session ||
    session.mustChangePassword ||
    Date.parse(session.expiresAt) <= Date.now()
  )
    return false;
  if (code === 0) return true;
  const grant = session.permissions.find(
    (permission) => permission.code === code,
  );
  return Boolean(grant?.consult && grant[capability]);
}

const routes: Record<string, number[]> = {
  "/dashboard": [0],
  "/dasboard": [0],
  "/clientes": [39],
  "/cliente": [39],
  "/inventario": [1],
  "/marcas": [3],
  "/unidades": [4],
  "/departamentos": [2],
  "/modelos": [127],
  "/colores": [128],
  "/tipos-anulacion": [129],
  "/suplidores": [64],
  "/marcas-vehiculos": [126],
  "/vehiculos": [120],
  "/empleados": [500],
  "/bancos": [402],
  "/bancos/movimientos": [475],
  "/bancos/monedas": [705],
  "/bancos/tarjetas": [403],
  "/bancos/tipos-movimientos": [401],
  "/bancos/conciliacion": [478],
  "/bancos/balance-inicial": [400],
  "/bancos/notas-credito-ncf": [402],
  "/NCF": [800, 825, 826, 827],
  "/bancos/solicitudes-cheques": [476],
  "/bancos/cheques": [477],
  "/cuentas-x-pagar": [79],
  "/cuentas-x-cobrar/reportes": [50, 56, 52, 55, 118, 51, 53, 54, 57, 63, 49, 108, 110, 106, 60, 107, 109, 104],
  "/cuentas-x-pagar/egresos": [82],
  "/caja-chica": [72],
  "/transacciones": [0],
  "/reportes/overview": [21],
  "/plataforma": [17],
  "/estado": [17],
  "/contabilidad": [18, 600, 601, 602, 626, 631, 676],
  "/inventario/facturas": [100],
  "/inventario/factura": [7],
  "/inventario/factura-general": [7],
  "/inventario/prefactura": [0],
  "/inventario/cotizacion": [10, 35],
  "/inventario/pedido": [11, 116],
  "/inventario/devoluciones": [8, 115],
  "/inventario/ajustes": [9, 34],
  "/inventario/ordenes-compra": [12],
  "/inventario/compras": [13],
  "/inventario/devoluciones-compra": [14],
  "/inventario/inventario-inicial": [15],
  "/inventario/cuadre-caja": [101],
  ...cxcRoutes,
  ...inventoryReportRoutes,
  ...contabilidadFiscalRoutes,
  ...nominaRoutes,
  ...catalogosRouteCodes,
  ...usuariosRouteCodes,
  ...inventoryProcessRouteCodes,
  ...inventoryTransferRouteCodes,
  ...cxpBancosRouteAccess,
  ...facturacionRouteCodes,
};

export function routeAccess(path: string): RouteAccess {
  const clean = path.replace(/\/+$/, "") || "/";
  const cxc = cxcRouteAccess(clean);
  if (cxc) return cxc;
  if (contabilidadFiscalPrintRoutes[clean]) return { codes: [contabilidadFiscalPrintRoutes[clean]], capability: "print" };
  if (contabilidadVehiculosPrintRoutes[clean]) return { codes: contabilidadVehiculosPrintRoutes[clean], capability: "print" };
  const nomina = nominaRouteAccess(clean);
  if (nomina) return nomina;
  const accountingPrint = clean.match(/^\/contabilidad\/reportes\/(catalogo|diario)\/imprimir$/);
  if (accountingPrint) {
    return { codes: [accountingPrint[1] === "catalogo" ? 651 : 654], capability: "print" };
  }
  const print = clean.match(
    /^\/inventario\/(factura|cotizacion|pedido|devoluciones|ajustes)\/[^/]+\/imprimir$/,
  );
  if (print) {
    return {
      codes: [
        {
          factura: 100,
          cotizacion: 35,
          pedido: 116,
          devoluciones: 115,
          ajustes: 34,
        }[print[1]]!,
      ],
      capability: "print",
    };
  }
  if (/^\/empleados\/[^/]+$/.test(clean))
    return { codes: [500], capability: "consult" };
  if (/^\/inventario\/factura\/[^/]+$/.test(clean))
    return { codes: [100], capability: "consult" };
  const inventory = clean.match(
    /^\/inventario\/(crear|editar|modificar|actualizar|nuevo|ver|consultar)\/[^/]+$/,
  );
  if (inventory) {
    return {
      codes: [1],
      capability: ["crear", "nuevo"].includes(inventory[1])
        ? "create"
        : ["ver", "consultar"].includes(inventory[1])
          ? "consult"
          : "modify",
    };
  }
  return { codes: routes[clean] ?? [-1], capability: "consult" };
}

export function canVisit(session: Sesion | null, path: string): boolean {
  const requirement = routeAccess(path);
  if (path.replace(/\/+$/, "") === "/contabilidad") {
    return requirement.codes.some((code) => hasAccess(session, code, "consult"))
      || [626, 631].some((code) => hasAccess(session, code, "create"))
      || [651, 654].some((code) => hasAccess(session, code, "print"))
      || contabilidadExtraCodes.consult.some((code) => hasAccess(session, code, "consult"))
      || contabilidadExtraCodes.create.some((code) => hasAccess(session, code, "create"))
      || contabilidadExtraCodes.print.some((code) => hasAccess(session, code, "print"));
  }
  return requirement.codes.some((code) =>
    hasAccess(session, code, requirement.capability),
  );
}

export function actionCodes(path: string, capability: Capability): number[] {
  const business: Record<string, [number, number]> = {
    "/inventario/cotizacion": [10, 35],
    "/inventario/pedido": [11, 116],
    "/inventario/devoluciones": [8, 115],
    "/inventario/ajustes": [9, 34],
    "/inventario/factura": [7, 100],
    "/inventario/factura-general": [7, 100],
    "/inventario/facturas": [7, 100],
    "/cuentas-x-pagar": [68, 79],
    "/cuentas-x-pagar/egresos": [71, 82],
    "/bancos/movimientos": [425, 475],
    ...cxcActionPairs,
  };
  const pair = business[path];
  return pair
    ? [capability === "create" || capability === "modify" ? pair[0] : pair[1]]
    : routeAccess(path).codes;
}
