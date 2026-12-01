import type { IconType } from "react-icons";
import { FiShuffle } from "react-icons/fi";

interface MenuItem {
  name: string;
  route: string;
  icon: IconType;
  title: string;
  subcategory?: string;
}

// Bloque contiguo de entradas del menú de la ola 3 (inventario).
export const inventoryTransferMenuItems: MenuItem[] = [
  { name: "Transferencias entre almacenes", route: "/inventario/transferencias", icon: FiShuffle, title: "Inventario" },
];
