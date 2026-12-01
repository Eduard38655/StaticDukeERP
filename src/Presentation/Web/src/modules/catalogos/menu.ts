import type { IconType } from "react-icons";
import {
  FiBookmark,
  FiCalendar,
  FiDollarSign,
  FiGitMerge,
  FiHome,
  FiInfo,
  FiKey,
  FiLayers,
  FiMap,
  FiMapPin,
  FiPercent,
  FiSettings,
  FiSliders,
  FiTag,
  FiUsers,
} from "react-icons/fi";

interface MenuItem {
  name: string;
  route: string;
  icon: IconType;
  title: string;
  subcategory?: string;
}

// Bloque contiguo de entradas del menú para este grupo (MenuBar las agrupa por title).
export const catalogosMenuItems: MenuItem[] = [
  { name: "Tipos de ajustes", route: "/catalogos/tipos-ajuste", icon: FiSliders, title: "Catálogos" },
  { name: "Componentes por producto", route: "/catalogos/componentes", icon: FiGitMerge, title: "Catálogos" },
  { name: "Condiciones de pago", route: "/catalogos/condiciones", icon: FiCalendar, title: "Catálogos" },
  { name: "Conceptos de CxC", route: "/catalogos/conceptos-cxc", icon: FiBookmark, title: "Catálogos" },
  { name: "Tipos de clientes", route: "/catalogos/tipos-cliente", icon: FiUsers, title: "Catálogos" },
  { name: "Ciudades", route: "/catalogos/ciudades", icon: FiMapPin, title: "Catálogos" },
  { name: "Rutas", route: "/catalogos/rutas", icon: FiMap, title: "Catálogos" },
  { name: "Tipos de suplidores", route: "/catalogos/tipos-suplidor", icon: FiTag, title: "Catálogos" },
  { name: "Permisos a usuarios", route: "/sistema/permisos", icon: FiKey, title: "Sistema" },
  { name: "Configuración general", route: "/sistema/configuracion", icon: FiSettings, title: "Sistema" },
  { name: "Cuentas contables de inventario", route: "/sistema/cuentas-contables", icon: FiLayers, title: "Sistema" },
  { name: "Empresa", route: "/utilitarios/empresa", icon: FiHome, title: "Utilitarios" },
  { name: "Cambio de precio", route: "/utilitarios/cambio-precio", icon: FiDollarSign, title: "Utilitarios" },
  { name: "Fecha y tasa", route: "/utilitarios/fecha-tasa", icon: FiCalendar, title: "Utilitarios" },
  { name: "Tasas de ITBIS", route: "/utilitarios/tasas-itbis", icon: FiPercent, title: "Utilitarios" },
  { name: "Acerca de", route: "/utilitarios/acerca-de", icon: FiInfo, title: "Utilitarios" },
];
