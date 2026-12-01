import { z } from "zod";

// ==========================================
// PROBLEMA API
// ==========================================

export const problemaApiSchema = z.object({
  type: z.string().optional(),
  title: z.string().optional(),
  status: z.number().optional(),
  detail: z.string().optional(),
  message: z.string().optional(),
  traceId: z.string().optional(),
  code: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
});

export type ProblemaApi = z.infer<typeof problemaApiSchema>;

export class ErrorApi extends Error {
  constructor(message: string, readonly status: number, readonly problem: ProblemaApi | null) {
    super(message);
    this.name = "ErrorApi";
  }
}

export class ErrorContratoApi extends Error {
  constructor(message: string, readonly cause?: unknown) {
    super(message);
    this.name = "ErrorContratoApi";
  }
}

export class SolicitudCancelada extends Error {
  constructor() {
    super("Solicitud cancelada");
    this.name = "SolicitudCancelada";
  }
}

// ==========================================
// ESTADO DEL CLIENTE
// ==========================================

const TIEMPO_ESPERA_MS = 20000;

let servidor = "";
let csrfToken: string | null = null;
let csrfSolicitud: Promise<void> | null = null;
let alExpirarSesion: (() => void) | undefined;
let alRequerirCambioClave: (() => void) | undefined;

export function configurarServidor(url: string) {
  if (url !== servidor) csrfToken = null;
  servidor = url;
}

export const servidorActual = () => servidor;

export function configurarManejadoresSesion(onUnauthorized: () => void, onPasswordRequired: () => void) {
  alExpirarSesion = onUnauthorized;
  alRequerirCambioClave = onPasswordRequired;
}

export function reiniciarCsrf() {
  csrfToken = null;
  csrfSolicitud = null;
}

// ==========================================
// SOLICITUDES
// ==========================================

type Metodo = "GET" | "POST" | "PUT" | "DELETE";

export interface OpcionesSolicitud {
  method?: Metodo;
  url: string;
  params?: Record<string, string | number | undefined>;
  data?: unknown;
  signal?: AbortSignal;
}

function construirUrl(url: string, params?: OpcionesSolicitud["params"]): string {
  const query = Object.entries(params ?? {})
    .filter(([, valor]) => valor !== undefined && valor !== "")
    .map(([clave, valor]) => `${encodeURIComponent(clave)}=${encodeURIComponent(String(valor))}`)
    .join("&");
  return `${servidor}${url}${query ? `?${query}` : ""}`;
}

async function leerCuerpo(response: Response): Promise<unknown> {
  const texto = await response.text();
  if (!texto) return null;
  try { return JSON.parse(texto); } catch { return texto; }
}

async function ejecutar(opciones: OpcionesSolicitud): Promise<unknown> {
  const method = opciones.method ?? "GET";
  if (method !== "GET" && !csrfToken) await refrescarCsrf();

  const controlador = new AbortController();
  let porTiempo = false;
  const temporizador = setTimeout(() => { porTiempo = true; controlador.abort(); }, TIEMPO_ESPERA_MS);
  const cancelarExterno = () => controlador.abort();
  if (opciones.signal?.aborted) controlador.abort();
  opciones.signal?.addEventListener("abort", cancelarExterno);

  const headers: Record<string, string> = {
    Accept: "application/json",
    "X-Duke-Sucursal": "1",
    "X-Duke-Terminal": "1",
  };
  if (opciones.data !== undefined) headers["Content-Type"] = "application/json";
  if (method !== "GET" && csrfToken) headers["X-Duke-CSRF"] = csrfToken;

  let response: Response;
  try {
    response = await fetch(construirUrl(opciones.url, opciones.params), {
      method,
      headers,
      credentials: "include",
      body: opciones.data === undefined ? undefined : JSON.stringify(opciones.data),
      signal: controlador.signal,
    });
  } catch (error) {
    if (porTiempo) {
      throw new ErrorApi(`El servidor ${servidor} no respondió a tiempo. Revisa la conexión Wi-Fi y la dirección del servidor.`, 0, null);
    }
    if (controlador.signal.aborted) throw new SolicitudCancelada();
    throw new ErrorApi(
      `No se pudo conectar con ${servidor}. Verifica que la API esté encendida y que el teléfono esté en la misma red.`,
      0,
      null,
    );
  } finally {
    clearTimeout(temporizador);
    opciones.signal?.removeEventListener("abort", cancelarExterno);
  }

  const cuerpo = await leerCuerpo(response);
  if (response.ok) return cuerpo;

  const parsed = problemaApiSchema.safeParse(cuerpo);
  const problem = parsed.success ? parsed.data : null;
  const codigo = problem?.code ?? problem?.title;
  if (response.status === 401 && opciones.url !== "/api/users/login") alExpirarSesion?.();
  if (response.status === 403 && codigo === "PasswordChangeRequired") alRequerirCambioClave?.();
  // El token CSRF queda ligado a la identidad: si el servidor lo rechaza, se pide uno nuevo.
  if (response.status === 400 && codigo === "AntiforgeryInvalid") csrfToken = null;

  const mensaje = problem?.detail ?? problem?.message ?? problem?.title ?? `Error HTTP: ${response.status}`;
  throw new ErrorApi(mensaje, response.status, problem);
}

export async function refrescarCsrf(): Promise<void> {
  if (csrfSolicitud) return csrfSolicitud;
  csrfSolicitud = (async () => {
    const cuerpo = await ejecutar({ url: "/api/users/csrf" });
    csrfToken = z.object({ token: z.string().min(1) }).parse(cuerpo).token;
  })().finally(() => { csrfSolicitud = null; });
  return csrfSolicitud;
}

export async function solicitar<T>(opciones: OpcionesSolicitud, schema: z.ZodType<T>): Promise<T> {
  const cuerpo = await ejecutar(opciones);
  const resultado = schema.safeParse(cuerpo);
  if (!resultado.success) throw new ErrorContratoApi("La respuesta de la API no cumple el contrato.", resultado.error);
  return resultado.data;
}

export async function enviar(opciones: OpcionesSolicitud): Promise<void> {
  await ejecutar(opciones);
}

// ==========================================
// MENSAJES
// ==========================================

export const esCancelacion = (error: unknown) => error instanceof SolicitudCancelada;

export function mensajeError(error: unknown, alternativo: string): string {
  if (error instanceof ErrorApi || error instanceof ErrorContratoApi) return error.message;
  if (error instanceof Error && error.message) return error.message;
  return alternativo;
}
