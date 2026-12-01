import type { IconType } from "react-icons";
import { FiFileText, FiPercent, FiTag } from "react-icons/fi";

interface MenuItem {
  name: string;
  route: string;
  icon: IconType;
  title: string;
  subcategory?: string;
}

// Bloque contiguo de entradas del menú para facturación pendiente, precios, ProFormas y comisiones.
export const facturacionMenuItems: MenuItem[] = [
  { name: "Listas de precios", route: "/ventas/listas-precios", icon: FiTag, title: "Ventas" },
  { name: "ProFormas", route: "/ventas/proformas", icon: FiFileText, title: "Ventas" },
  { name: "Comisiones", route: "/ventas/comisiones", icon: FiPercent, title: "Ventas" },
];
