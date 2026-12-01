import type { IconType } from "react-icons";
import { FiUserCheck } from "react-icons/fi";

interface MenuItem {
  name: string;
  route: string;
  icon: IconType;
  title: string;
  subcategory?: string;
}

// Bloque contiguo de entradas del menú para este grupo (MenuBar las agrupa por title).
export const usuariosSistemaMenuItems: MenuItem[] = [
  { name: "Usuarios del sistema", route: "/sistema/usuarios", icon: FiUserCheck, title: "Sistema" },
];
