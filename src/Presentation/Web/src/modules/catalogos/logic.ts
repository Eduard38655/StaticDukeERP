import type { CampoDefinicion, CatalogoDefinicion } from "./definiciones";
import type {
  BanderaPermiso,
  CambioConfiguracion,
  CatalogoItem,
  ConfiguracionItem,
  OtroPermiso,
  PermisoPrograma,
  TasaItbis,
} from "./contracts";

// ================= Catálogos simples =================

export interface FormularioCatalogo {
  descripcion: string;
  nulo: number;
  campos: Record<string, string>;
}

export interface SolicitudCatalogo {
  descripcion: string;
  nulo: number;
  campos: Record<string, number | string | null>;
}

export function formularioVacio(definicion: CatalogoDefinicion): FormularioCatalogo {
  return {
    descripcion: "",
    nulo: 0,
    campos: Object.fromEntries(
      definicion.campos.map((campo) => [campo.nombre, campo.opciones?.length && campo.requerido ? String(campo.opciones[0].valor) : ""]),
    ),
  };
}

export function formularioDesdeItem(definicion: CatalogoDefinicion, item: CatalogoItem): FormularioCatalogo {
  return {
    descripcion: item.descripcion,
    nulo: item.nulo === 0 ? 0 : 1,
    campos: Object.fromEntries(
      definicion.campos.map((campo) => {
        const valor = item.campos[campo.nombre];
        return [campo.nombre, valor === null || valor === undefined ? "" : String(valor).trim()];
      }),
    ),
  };
}

function validarCampo(campo: CampoDefinicion, texto: string): string | null {
  const valor = texto.trim();
  if (!valor) return campo.requerido ? `${campo.etiqueta} es obligatorio.` : null;
  if (campo.tipo === "texto") {
    return campo.longitud && valor.length > campo.longitud
      ? `${campo.etiqueta} admite hasta ${campo.longitud} caracteres.`
      : null;
  }
  const numero = Number(valor);
  if (!Number.isFinite(numero)) return `${campo.etiqueta} debe ser numérico.`;
  if (campo.tipo === "entero" && !Number.isInteger(numero)) return `${campo.etiqueta} debe ser un número entero.`;
  if (campo.minimo !== undefined && numero < campo.minimo) return `${campo.etiqueta} debe ser mayor o igual a ${campo.minimo}.`;
  if (campo.maximo !== undefined && numero > campo.maximo) return `${campo.etiqueta} debe ser menor o igual a ${campo.maximo}.`;
  return null;
}

export function validarFormulario(definicion: CatalogoDefinicion, formulario: FormularioCatalogo): string | null {
  const descripcion = formulario.descripcion.trim();
  if (!descripcion) return "La descripción es obligatoria.";
  if (descripcion.length > definicion.longitudDescripcion)
    return `La descripción admite hasta ${definicion.longitudDescripcion} caracteres.`;
  for (const campo of definicion.campos) {
    const error = validarCampo(campo, formulario.campos[campo.nombre] ?? "");
    if (error) return error;
  }
  return null;
}

export function construirSolicitud(definicion: CatalogoDefinicion, formulario: FormularioCatalogo): SolicitudCatalogo {
  return {
    descripcion: formulario.descripcion.trim(),
    nulo: formulario.nulo,
    campos: Object.fromEntries(
      definicion.campos.map((campo) => {
        const valor = (formulario.campos[campo.nombre] ?? "").trim();
        if (!valor) return [campo.nombre, null];
        return [campo.nombre, campo.tipo === "texto" ? valor : Number(valor)];
      }),
    ),
  };
}

export function textoCampo(campo: CampoDefinicion, valor: number | string | null | undefined, etiquetas?: Map<string, string>): string {
  if (valor === null || valor === undefined || String(valor).trim() === "") return "—";
  const fija = campo.opciones?.find((opcion) => opcion.valor === Number(valor));
  if (fija) return fija.texto;
  return etiquetas?.get(String(valor).trim()) ?? String(valor).trim();
}

// ================= Permisos (16) =================

export const nombresModulo: Record<number, string> = {
  1: "Inventario, ventas y compras",
  2: "Clientes / CxC",
  3: "Proveedores / CxP",
  4: "Bancos",
  5: "Nómina",
  6: "Contabilidad",
  7: "Utilitarios",
  8: "NCF / DGII",
};

export const nombresTipo: Record<number, string> = { 1: "Archivos", 2: "Procesos", 3: "Reportes", 4: "Consultas" };

export const banderas: BanderaPermiso[] = ["consultar", "crear", "modificar", "cancelar", "imprimir"];

/**
 * El API exige "consultar" para cualquier otra capacidad: al activar una capacidad se activa consultar
 * y al quitar consultar se quitan todas.
 */
export function aplicarBandera(programa: PermisoPrograma, bandera: BanderaPermiso, valor: boolean): PermisoPrograma {
  if (bandera === "consultar" && !valor)
    return { ...programa, consultar: false, crear: false, modificar: false, cancelar: false, imprimir: false };
  return { ...programa, [bandera]: valor, consultar: valor ? true : programa.consultar };
}

export function marcarGrupo(programas: PermisoPrograma[], codigos: Set<number>, valor: boolean): PermisoPrograma[] {
  return programas.map((programa) =>
    codigos.has(programa.codigo)
      ? { ...programa, consultar: valor, crear: valor, modificar: valor, cancelar: valor, imprimir: valor }
      : programa,
  );
}

export function agruparProgramas(programas: PermisoPrograma[]): { modulo: number; nombre: string; programas: PermisoPrograma[] }[] {
  const grupos = new Map<number, PermisoPrograma[]>();
  for (const programa of programas) {
    grupos.set(programa.modulo, [...(grupos.get(programa.modulo) ?? []), programa]);
  }
  return [...grupos.entries()]
    .sort(([a], [b]) => a - b)
    .map(([modulo, lista]) => ({ modulo, nombre: nombresModulo[modulo] ?? `Módulo ${modulo}`, programas: lista }));
}

export function cambiosPermisos(original: PermisoPrograma[], actual: PermisoPrograma[]) {
  const previos = new Map(original.map((programa) => [programa.codigo, programa]));
  return actual
    .filter((programa) => {
      const previo = previos.get(programa.codigo);
      return !previo || banderas.some((bandera) => previo[bandera] !== programa[bandera]);
    })
    .map(({ codigo, consultar, crear, modificar, cancelar, imprimir }) => ({ codigo, consultar, crear, modificar, cancelar, imprimir }));
}

export function cambiosOtros(original: OtroPermiso[], actual: OtroPermiso[]) {
  const previos = new Map(original.map((item) => [item.numero, item.valor]));
  return actual
    .filter((item) => previos.get(item.numero) !== item.valor)
    .map((item) => ({ numero: item.numero, valor: item.valor === 1 }));
}

// ================= Configuración general (17) =================

export function etiquetaConfiguracion(item: ConfiguracionItem): string {
  if (item.secreto) return "•••••• (oculto)";
  switch (item.tipo) {
    case "BOLEAN":
      return item.valor1 === 1 ? "Sí" : "No";
    case "INTEGER":
    case "INT":
      if (item.opciones.length) return item.valor1 > 0 ? item.opciones[item.valor1 - 1] ?? String(item.valor1) : "Sin selección";
      return String(item.valor1);
    case "NUMERIC":
      return item.valor1.toLocaleString("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    case "DATE":
      return item.valor3 ? item.valor3.slice(0, 10) : "Sin fecha";
    default:
      return item.valor2?.trim() || "—";
  }
}

export function cambioConfiguracion(item: ConfiguracionItem, valor: string): CambioConfiguracion | string {
  const texto = valor.trim();
  switch (item.tipo) {
    case "BOLEAN":
      return { numero: item.numero, valor1: texto === "1" ? 1 : 0 };
    case "INTEGER":
    case "INT": {
      const numero = Number(texto);
      if (!Number.isInteger(numero)) return "Escribe un número entero.";
      if (item.opciones.length && (numero < 0 || numero > item.opciones.length)) return "Elige una opción válida.";
      return { numero: item.numero, valor1: numero };
    }
    case "NUMERIC": {
      const numero = Number(texto);
      return texto && Number.isFinite(numero) ? { numero: item.numero, valor1: numero } : "Escribe un número válido.";
    }
    case "DATE":
      return /^\d{4}-\d{2}-\d{2}$/.test(texto) ? { numero: item.numero, valor3: texto } : "Elige una fecha válida.";
    default:
      if (item.secreto && !texto) return { numero: item.numero, valor2: null };
      return texto.length > 200 ? "El texto admite hasta 200 caracteres." : { numero: item.numero, valor2: texto };
  }
}

export function valorInicialConfiguracion(item: ConfiguracionItem): string {
  if (item.secreto) return "";
  if (item.tipo === "DATE") return item.valor3?.slice(0, 10) ?? "";
  if (["BOLEAN", "INTEGER", "INT", "NUMERIC"].includes(item.tipo)) return String(item.valor1);
  return item.valor2 ?? "";
}

// ================= Precios (704) y tasas (707) =================

export function calcularPrecio(precio: number, tipo: "porcentaje" | "monto", valor: number): number {
  const bruto = tipo === "porcentaje" ? precio * (1 + valor / 100) : precio + valor;
  return Math.round((bruto + Number.EPSILON) * 100) / 100;
}

export function periodoSolapado(periodos: TasaItbis[], numero: number | null, desde: string, hasta: string): TasaItbis | null {
  return (
    periodos.find(
      (periodo) => periodo.numero !== numero && periodo.desde.slice(0, 10) <= hasta && desde <= periodo.hasta.slice(0, 10),
    ) ?? null
  );
}

export function mensajeError(error: unknown, alternativa: string): string {
  return error instanceof Error && error.message ? error.message : alternativa;
}
