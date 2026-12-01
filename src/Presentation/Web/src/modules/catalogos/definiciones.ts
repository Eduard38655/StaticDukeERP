// Espejo de CatalogosDefinidos (Application) para la pantalla genérica de catálogos.

export type TipoCampo = "entero" | "numero" | "texto";

export interface CampoDefinicion {
  nombre: string;
  etiqueta: string;
  tipo: TipoCampo;
  requerido?: boolean;
  minimo?: number;
  maximo?: number;
  longitud?: number;
  /** Endpoint de opciones (SearchableSelect) cuando el campo referencia otra entidad. */
  referencia?: string;
  /** Opciones fijas (por ejemplo, función del tipo de ajuste). */
  opciones?: { valor: number; texto: string }[];
  ayuda?: string;
}

export interface CatalogoDefinicion {
  clave: string;
  titulo: string;
  contexto: string;
  descripcion: string;
  codigo: number;
  ruta: string;
  longitudDescripcion: number;
  campos: CampoDefinicion[];
  protegidos?: number[];
}

export const catalogos: CatalogoDefinicion[] = [
  {
    clave: "tipos-ajuste",
    titulo: "Tipos de ajustes",
    contexto: "Inventario · Catálogos",
    descripcion: "Tipos usados por los ajustes de inventario. La función define si el ajuste entra o sale.",
    codigo: 5,
    ruta: "/catalogos/tipos-ajuste",
    longitudDescripcion: 50,
    protegidos: [1],
    campos: [
      {
        nombre: "funcion",
        etiqueta: "Función",
        tipo: "entero",
        requerido: true,
        opciones: [
          { valor: 1, texto: "Entrada" },
          { valor: 2, texto: "Salida" },
        ],
        ayuda: "No puede cambiar si el tipo ya tiene ajustes registrados.",
      },
    ],
  },
  {
    clave: "condiciones",
    titulo: "Condiciones de pago",
    contexto: "Ventas · Catálogos CxC",
    descripcion: "Plazos de crédito disponibles para clientes y documentos (Duke_Comun).",
    codigo: 40,
    ruta: "/catalogos/condiciones",
    longitudDescripcion: 50,
    campos: [{ nombre: "dias", etiqueta: "Días de crédito", tipo: "entero", requerido: true, minimo: 0, maximo: 9999 }],
  },
  {
    clave: "conceptos-cxc",
    titulo: "Conceptos de CxC",
    contexto: "Ventas · Catálogos CxC",
    descripcion: "Conceptos de facturas y documentos de cuentas por cobrar.",
    codigo: 41,
    ruta: "/catalogos/conceptos-cxc",
    longitudDescripcion: 50,
    campos: [
      {
        nombre: "tasaItbis",
        etiqueta: "Tasa de ITBIS",
        tipo: "entero",
        referencia: "/api/catalogos/referencias/tasas-itbis-cxc",
        ayuda: "Vacío o 0 significa sin ITBIS.",
      },
    ],
  },
  {
    clave: "tipos-cliente",
    titulo: "Tipos de clientes",
    contexto: "Ventas · Catálogos CxC",
    descripcion: "Clasificación de clientes compartida por todas las empresas (Duke_Comun).",
    codigo: 42,
    ruta: "/catalogos/tipos-cliente",
    longitudDescripcion: 50,
    campos: [],
  },
  {
    clave: "ciudades",
    titulo: "Ciudades",
    contexto: "Ventas · Catálogos CxC",
    descripcion: "Ciudades para clientes y suplidores (Duke_Comun).",
    codigo: 43,
    ruta: "/catalogos/ciudades",
    longitudDescripcion: 50,
    campos: [],
  },
  {
    clave: "rutas",
    titulo: "Rutas",
    contexto: "Ventas · Catálogos CxC",
    descripcion: "Rutas de visita y cobro asignadas a un vendedor (Duke_Comun).",
    codigo: 44,
    ruta: "/catalogos/rutas",
    longitudDescripcion: 50,
    campos: [
      {
        nombre: "vendedor",
        etiqueta: "Vendedor",
        tipo: "entero",
        requerido: true,
        referencia: "/api/catalogos/referencias/vendedores",
      },
      {
        nombre: "dia",
        minimo: 0,
        maximo: 7,
        etiqueta: "Día de visita",
        tipo: "entero",
        opciones: [
          { valor: 0, texto: "Sin día" },
          { valor: 1, texto: "1" },
          { valor: 2, texto: "2" },
          { valor: 3, texto: "3" },
          { valor: 4, texto: "4" },
          { valor: 5, texto: "5" },
          { valor: 6, texto: "6" },
          { valor: 7, texto: "7" },
        ],
      },
    ],
  },
  {
    clave: "tipos-suplidor",
    titulo: "Tipos de suplidores",
    contexto: "Compras · Catálogos CxP",
    descripcion: "Clasificación de suplidores.",
    codigo: 65,
    ruta: "/catalogos/tipos-suplidor",
    longitudDescripcion: 50,
    campos: [],
  },
  {
    clave: "cuentas-inventario",
    titulo: "Configuración de cuentas contables",
    contexto: "Sistema · Contabilidad",
    descripcion: "Cuentas de inventario y de costo usadas al contabilizar el inventario.",
    codigo: 18,
    ruta: "/sistema/cuentas-contables",
    longitudDescripcion: 150,
    campos: [
      {
        nombre: "cuentaInventario",
        etiqueta: "Cuenta de inventario",
        tipo: "texto",
        longitud: 25,
        referencia: "/api/catalogos/referencias/cuentas-contables",
      },
      {
        nombre: "cuentaCosto",
        etiqueta: "Cuenta de costo",
        tipo: "texto",
        longitud: 25,
        referencia: "/api/catalogos/referencias/cuentas-contables",
      },
    ],
  },
  {
    clave: "sucursales",
    titulo: "Sucursales",
    contexto: "Utilitarios · Empresa",
    descripcion: "Sucursales de la empresa (Duke_Comun).",
    codigo: 700,
    ruta: "/utilitarios/empresa",
    longitudDescripcion: 150,
    campos: [
      { nombre: "nombre", etiqueta: "Nombre comercial", tipo: "texto", longitud: 100 },
      { nombre: "direccion", etiqueta: "Dirección", tipo: "texto", longitud: 150 },
      { nombre: "telefono", etiqueta: "Teléfono", tipo: "texto", longitud: 100 },
    ],
  },
];

export function buscarCatalogo(clave: string): CatalogoDefinicion | undefined {
  return catalogos.find((item) => item.clave === clave);
}
