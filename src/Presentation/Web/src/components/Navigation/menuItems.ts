// Entradas del menú principal: las usan MenuBar (cajón y barra lateral), la cabecera móvil
// (título y botón atrás) y el panel de inicio (accesos rápidos y recientes).
import { catalogosMenuItems } from "@/modules/catalogos/menu";
import { usuariosSistemaMenuItems } from "@/modules/usuariosSistema/menu";
import { facturacionMenuItems } from "@/modules/facturacion/menu";
import { inventoryTransferMenuItems } from "@/modules/inventoryTransfers/menu";

import {
  FiActivity,
  FiArchive,
  FiAward,
  FiBarChart2,
  FiBookOpen,
  FiBox,
  FiBriefcase,
  FiClipboard,
  FiCornerUpLeft,
  FiCreditCard,
  FiDollarSign,
  FiDroplet,
  FiEdit3,
  FiFile,
  FiFilePlus,
  FiFileText,
  FiFlag,
  FiFolder,
  FiGrid,
  FiHash,
  FiInbox,
  FiLayers,
  FiList,
  FiPercent,
  FiPieChart,
  FiRepeat,
  FiSettings,
  FiShoppingBag,
  FiShoppingCart,
  FiSliders,
  FiTag,
  FiTool,
  FiTrendingDown,
  FiTrendingUp,
  FiTruck,
  FiUserCheck,
  FiUsers,
  FiXCircle,
} from "react-icons/fi";

import type { IconType } from "react-icons";


// =========================================================
// INTERFACE
// =========================================================

export interface Item {
  name: string;
  route: string;
  icon: IconType;
  title: string;
  subcategory?: string;
  soon?: boolean;
}

// =========================================================
// MENÚ
// =========================================================

export const items: Item[] = [
  // =======================================================
  // PRINCIPAL
  // =======================================================

  {
    name: "Dashboard",
    route: "/dashboard",
    icon: FiGrid,
    title: "Principal",
  },

  // =======================================================
  // VENTAS
  // =======================================================

  {
    name: "Clientes",
    route: "/clientes",
    icon: FiUsers,
    title: "Ventas",
  },
  {
    name: "Cotización",
    route: "/inventario/cotizacion",
    icon: FiEdit3,
    title: "Ventas",
  },
  {
    name: "Pedido",
    route: "/inventario/pedido",
    icon: FiShoppingCart,
    title: "Ventas",
  },
  {
    name: "Prefactura",
    route: "/inventario/prefactura",
    icon: FiFilePlus,
    title: "Ventas",
  },
  {
    name: "Facturación general",
    route: "/inventario/factura-general",
    icon: FiFileText,
    title: "Ventas",
  },
  {
    name: "Facturación de taller",
    route: "/inventario/factura",
    icon: FiTool,
    title: "Ventas",
  },
  {
    name: "Facturas emitidas",
    route: "/inventario/facturas",
    icon: FiClipboard,
    title: "Ventas",
  },
  {
    name: "Devoluciones de ventas",
    route: "/inventario/devoluciones",
    icon: FiCornerUpLeft,
    title: "Ventas",
  },
  {
    name: "Cuadre de caja",
    route: "/inventario/cuadre-caja",
    icon: FiDollarSign,
    title: "Ventas",
  },
  // Procesos de inventario/ventas (36 conduces, 105 cierre de facturación, 111 estadísticas).
  { name: "Conduces", route: "/inventario/conduces", icon: FiTruck, title: "Ventas" },
  { name: "Cierre de facturación", route: "/inventario/cierre-facturacion", icon: FiInbox, title: "Ventas" },
  { name: "Estadísticas de ventas", route: "/inventario/estadisticas", icon: FiActivity, title: "Ventas" },

  // =======================================================
  // COMPRAS
  // =======================================================

  {
    name: "Suplidores",
    route: "/suplidores",
    icon: FiUserCheck,
    title: "Compras",
  },
  {
    name: "Órdenes de compra",
    route: "/inventario/ordenes-compra",
    icon: FiClipboard,
    title: "Compras",
  },
  {
    name: "Compras",
    route: "/inventario/compras",
    icon: FiShoppingBag,
    title: "Compras",
  },
  {
    name: "Devoluciones de compras",
    route: "/inventario/devoluciones-compra",
    icon: FiCornerUpLeft,
    title: "Compras",
  },

  // =======================================================
  // INVENTARIO
  // =======================================================

  {
    name: "Productos",
    route: "/inventario",
    icon: FiBox,
    title: "Inventario",
  },
  {
    name: "Ajustes de inventario",
    route: "/inventario/ajustes",
    icon: FiSliders,
    title: "Inventario",
  },
  {
    name: "Reportes de inventario",
    route: "/inventario/reportes",
    icon: FiList,
    title: "Inventario",
  },
  {
    name: "Etiquetas de productos",
    route: "/inventario/reportes/etiquetas",
    icon: FiTag,
    title: "Inventario",
  },
  {
    name: "Inventario inicial",
    route: "/inventario/inventario-inicial",
    icon: FiFlag,
    title: "Inventario",
  },
  {
    name: "Almacén",
    route: "/almacen",
    icon: FiArchive,
    title: "Inventario",
  },
  {
    name: "Departamentos",
    route: "/departamentos",
    icon: FiFolder,
    title: "Inventario",
  },
  {
    name: "Marcas",
    route: "/marcas",
    icon: FiTag,
    title: "Inventario",
  },
  {
    name: "Unidades",
    route: "/unidades",
    icon: FiHash,
    title: "Inventario",
  },

  // =======================================================
  // TALLER / VEHÍCULOS
  // =======================================================

  {
    name: "Vehículos y mantenimiento",
    route: "/vehiculos",
    icon: FiTruck,
    title: "Taller / Vehículos",
  },
  {
    name: "Modelos",
    route: "/modelos",
    icon: FiLayers,
    title: "Taller / Vehículos",
  },
  {
    name: "Marcas de vehículos",
    route: "/marcas-vehiculos",
    icon: FiAward,
    title: "Taller / Vehículos",
  },
  {
    name: "Colores",
    route: "/colores",
    icon: FiDroplet,
    title: "Taller / Vehículos",
  },

  {
    name: "Facturación",
    route: "/inventario/factura",
    icon: FiFileText,
    title: "Inventario",
    subcategory: "Vehículos",
  },

  {
    name: "Facturas emitidas",
    route: "/inventario/facturas",
    icon: FiClipboard,
    title: "Inventario",
    subcategory: "Vehículos",
  },

  // =======================================================
  // FINANCIERO
  // =======================================================

  {
    name: "Contabilidad",
    route: "/contabilidad",
    icon: FiBookOpen,
    title: "Financiero",
  },
  {
    name: "Bancos",
    route: "/bancos",
    icon: FiCreditCard,
    title: "Financiero",
  },
  {
    name: "Cuentas por pagar",
    route: "/cuentas-x-pagar",
    icon: FiCreditCard,
    title: "Financiero",
  },
  {
    name: "Cuentas por cobrar",
    route: "/cuentas-x-cobrar",
    icon: FiRepeat,
    title: "Financiero",
  },
  {
    name: "Reportes CxC",
    route: "/cuentas-x-cobrar/reportes",
    icon: FiPieChart,
    title: "Financiero",
  },
  {
    name: "Reportes de CxP",
    route: "/cuentas-x-pagar/reportes",
    icon: FiTrendingUp,
    title: "Financiero",
  },
  {
    name: "Reportes de bancos",
    route: "/bancos/reportes",
    icon: FiPieChart,
    title: "Financiero",
  },
  {
    name: "NCF",
    route: "/NCF",
    icon: FiFile,
    title: "Financiero",
  },
  {
    name: "Egresos",
    route: "/cuentas-x-pagar/egresos",
    icon: FiTrendingDown,
    title: "Financiero",
  },
  {
    name: "Caja chica",
    route: "/caja-chica",
    icon: FiInbox,
    title: "Financiero",
  },
  {
    name: "Reportes de caja chica",
    route: "/caja-chica/reportes",
    icon: FiPercent,
    title: "Financiero",
  },

  // =======================================================
  // OPERACIONES
  // =======================================================

  {
    name: "Empleados",
    route: "/empleados",
    icon: FiBriefcase,
    title: "Operaciones",
  },
  // Nómina (500–576): área con pestañas por proceso.
  {
    name: "Nómina",
    route: "/nomina",
    icon: FiDollarSign,
    title: "Operaciones",
  },
  {
    name: "Transacciones",
    route: "/transacciones",
    icon: FiRepeat,
    title: "Operaciones",
  },

  // =======================================================
  // REPORTES
  // =======================================================

  {
    name: "Reportes",
    route: "/reportes/overview",
    icon: FiBarChart2,
    title: "Reportes",
  },

  // =======================================================
  // SISTEMA
  // =======================================================

  {
    name: "Tipos de anulación",
    route: "/tipos-anulacion",
    icon: FiXCircle,
    title: "Sistema",
  },
  {
    name: "Plataforma",
    route: "/plataforma",
    icon: FiSettings,
    title: "Sistema",
  },
  {
    name: "Estado de la plataforma",
    route: "/estado",
    icon: FiActivity,
    title: "Sistema",
  },
  ...catalogosMenuItems,
  ...usuariosSistemaMenuItems,
  ...facturacionMenuItems,
  ...inventoryTransferMenuItems,
];

// Rutas que tienen hijas en el menú (p. ej. /inventario) solo se marcan activas en coincidencia exacta.
export const isEndRoute = (route: string) =>
  items.some((other) => other.route.startsWith(`${route}/`));

/** Entrada del menú para una ruta: la exacta o, si no hay, la más larga que sea prefijo (pantallas hijas). */
export function findMenuItem(pathname: string): { item: Item; exact: boolean } | null {
  const exact = items.find((item) => pathname === item.route);
  if (exact) return { item: exact, exact: true };
  const parent = items
    .filter((item) => item.route !== "/" && pathname.startsWith(`${item.route}/`))
    .sort((left, right) => right.route.length - left.route.length)[0];
  return parent ? { item: parent, exact: false } : null;
}

// =========================================================
// RECIENTES (solo en este navegador; si el almacenamiento falla, no hay recientes)
// =========================================================

const RECENT_KEY = "dukeerp-recientes-v1";
const RECENT_LIMIT = 6;

export function readRecentRoutes(): string[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(RECENT_KEY) ?? "[]");
    return Array.isArray(parsed) ? parsed.filter((value): value is string => typeof value === "string") : [];
  } catch {
    return [];
  }
}

export function rememberRoute(pathname: string): void {
  const match = findMenuItem(pathname);
  if (!match?.exact || match.item.route === "/dashboard") return;
  try {
    const next = [match.item.route, ...readRecentRoutes().filter((route) => route !== match.item.route)].slice(0, RECENT_LIMIT);
    localStorage.setItem(RECENT_KEY, JSON.stringify(next));
  } catch {
    // Sin almacenamiento (modo privado, bloqueado): simplemente no se recuerdan.
  }
}

/** Sin tildes ni mayúsculas, para buscar «facturacion» y encontrar «Facturación». */
export function normalizeSearch(value: string): string {
  return value.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().trim();
}
