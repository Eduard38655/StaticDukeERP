// Formateo manual: Hermes no siempre trae los datos de locale "es-DO" completos.
function agruparMiles(entero: string): string {
  return entero.replace(/\B(?=(\d{3})+(?!\d))/g, ",");
}

export function dinero(valor: number): string {
  const signo = valor < 0 ? "-" : "";
  const [entero, decimales] = Math.abs(valor).toFixed(2).split(".");
  return `${signo}RD$ ${agruparMiles(entero ?? "0")}.${decimales ?? "00"}`;
}

export function numero(valor: number): string {
  const redondeado = Math.round(valor * 100) / 100;
  const [entero, decimales] = Math.abs(redondeado).toString().split(".");
  return `${redondeado < 0 ? "-" : ""}${agruparMiles(entero ?? "0")}${decimales ? `.${decimales}` : ""}`;
}

const MESES = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

// Las fechas de la API llegan como "yyyy-MM-ddTHH:mm:ss" sin zona; se toma solo la parte de fecha.
export function fechaIso(valor: string | null | undefined): string {
  return valor ? valor.slice(0, 10) : "";
}

export function fechaCorta(valor: string | null | undefined): string {
  const iso = fechaIso(valor);
  const [anio, mes, dia] = iso.split("-").map(Number);
  if (!anio || !mes || !dia) return "";
  return `${String(dia).padStart(2, "0")} ${MESES[mes - 1]} ${anio}`;
}

export function aIsoLocal(fecha: Date): string {
  const mes = String(fecha.getMonth() + 1).padStart(2, "0");
  const dia = String(fecha.getDate()).padStart(2, "0");
  return `${fecha.getFullYear()}-${mes}-${dia}`;
}

export function desdeIsoLocal(iso: string): Date {
  const [anio, mes, dia] = iso.split("-").map(Number);
  return anio && mes && dia ? new Date(anio, mes - 1, dia) : new Date();
}

// Convierte texto de un campo numérico ("1,250.5") a número; vacío o inválido → NaN.
export function leerNumero(texto: string): number {
  const limpio = texto.replace(/,/g, "").trim();
  return limpio === "" ? Number.NaN : Number(limpio);
}
