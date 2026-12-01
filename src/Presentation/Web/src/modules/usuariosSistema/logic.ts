import type { EstadoFiltro, UsuarioSistema } from "./contracts";

// Lógica pura de la pantalla "Usuarios del sistema". Las reglas viven en la API; aquí solo se anticipan
// para avisar antes de enviar (la API vuelve a validarlas).

export const etiquetasEstado: Record<EstadoFiltro, string> = {
  todos: "Todos",
  "con-cuenta": "Con usuario",
  "sin-cuenta": "Sin usuario",
  bloqueados: "Bloqueados",
  "cambio-pendiente": "Cambio de clave pendiente",
};

const eventos: Record<string, string> = {
  LoginSuccess: "Inicio de sesión",
  LoginFailure: "Intento de inicio fallido",
  Logout: "Cierre de sesión",
  PasswordChanged: "Cambio de clave",
  PasswordChangeFailure: "Cambio de clave rechazado",
  AccountCreatedByAdmin: "Usuario creado",
  PasswordResetByAdmin: "Clave restablecida",
  AccountLockedByAdmin: "Cuenta bloqueada",
  AccountUnlockedByAdmin: "Cuenta desbloqueada",
  SessionsRevokedByAdmin: "Sesiones revocadas",
  // Eventos históricos de la carga inicial de cuentas (antes de la API actual).
  LEGACY_PASSWORD_ACCEPTED: "Clave heredada aceptada (histórico)",
  LOGIN_FAILED: "Intento fallido (histórico)",
  LOGIN_INVALID_USER: "Usuario inexistente (histórico)",
  PASSWORD_CHANGED: "Cambio de clave (histórico)",
};

export const eventosConocidos = Object.keys(eventos);

export function etiquetaEvento(evento: string): string {
  return eventos[evento] ?? evento;
}

export type Tono = "success" | "warning" | "danger" | "neutral";

/** Estado visible de la cuenta, en orden de prioridad. */
export function estadoCuenta(usuario: UsuarioSistema): { texto: string; tono: Tono } {
  if (!usuario.empleadoActivo) return { texto: "Empleado inactivo", tono: "neutral" };
  if (!usuario.tieneCuenta) return { texto: "Sin usuario", tono: "neutral" };
  if (usuario.bloqueado) return { texto: "Bloqueado", tono: "danger" };
  if (usuario.debeCambiarClave) return { texto: "Debe cambiar la clave", tono: "warning" };
  return { texto: "Activo", tono: "success" };
}

/** Acciones disponibles según el estado y si la cuenta es la del propio administrador. */
export function accionesDisponibles(usuario: UsuarioSistema, propio: boolean) {
  return {
    crear: !usuario.tieneCuenta && usuario.empleadoActivo,
    restablecer: usuario.tieneCuenta && !propio,
    bloquear: usuario.tieneCuenta && !usuario.bloqueado && !propio,
    desbloquear: usuario.tieneCuenta && usuario.bloqueado,
    revocar: usuario.tieneCuenta,
  };
}

const patronUsuario = /^[A-Z0-9._-]{2,15}$/;

/** Igual que UsuariosSistemaService.NormalizarUsuario: heredado obligatorio; si no, el pedido o CW + código. */
export function normalizarUsuario(codigo: number, pedido: string, legacy: string | null): { usuario?: string; error?: string } {
  const heredado = legacy?.trim() ? legacy.trim().toUpperCase() : null;
  const solicitado = pedido.trim() ? pedido.trim().toUpperCase() : null;
  if (heredado && solicitado && solicitado !== heredado) {
    return { error: `El empleado tiene el usuario heredado ${heredado}; la cuenta debe usar ese mismo nombre.` };
  }
  const usuario = heredado ?? solicitado ?? `CW${codigo}`;
  return patronUsuario.test(usuario)
    ? { usuario }
    : { error: "El usuario debe tener de 2 a 15 caracteres: letras sin acento, números, punto, guion o guion bajo." };
}

/** Misma política que el cambio de clave: 4 a 128 caracteres, no solo espacios, igual a la confirmación. */
export function validarClaveTemporal(clave: string, confirmacion: string): string | null {
  if (clave.length < 4 || clave.length > 128 || !clave.trim()) return "La clave temporal debe tener entre 4 y 128 caracteres.";
  if (clave !== confirmacion) return "La confirmación no coincide con la clave temporal.";
  return null;
}

// Sin caracteres ambiguos (0/O, 1/l/I) para dictarla al usuario.
const alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

export function generarClaveTemporal(
  longitud = 10,
  aleatorio: (cantidad: number) => Uint32Array = (cantidad) => crypto.getRandomValues(new Uint32Array(cantidad)),
): string {
  return Array.from(aleatorio(longitud), (valor) => alfabeto[valor % alfabeto.length]).join("");
}

/** Días locales (YYYY-MM-DD) → instantes UTC [desde, hasta+1día) para la API. */
export function rangoUtc(desde: string, hasta: string): { desde?: string; hasta?: string } {
  const local = (texto: string, sumarDia: boolean) => {
    const [anio, mes, dia] = texto.split("-").map(Number);
    if (!anio || !mes || !dia) return undefined;
    return new Date(anio, mes - 1, dia + (sumarDia ? 1 : 0)).toISOString();
  };
  return { desde: desde ? local(desde, false) : undefined, hasta: hasta ? local(hasta, true) : undefined };
}

export function rangoValido(desde: string, hasta: string): boolean {
  return !desde || !hasta || desde <= hasta;
}

export function formatearFecha(iso: string | null): string {
  if (!iso) return "—";
  const fecha = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}Z`);
  return Number.isNaN(fecha.getTime())
    ? "—"
    : fecha.toLocaleString("es-DO", { dateStyle: "medium", timeStyle: "short" });
}
