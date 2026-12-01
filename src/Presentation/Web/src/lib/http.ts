import axios, { AxiosError, type AxiosRequestConfig } from "axios";

import { z } from "zod";
import { solicitarEstatico, staticAxiosAdapter } from "./staticApi";

// ==========================================
// PROBLEMA API
// ==========================================

export const problemaApiSchema = z.object({
  type: z.string().optional(),
  title: z.string().optional(),
  status: z.number().optional(),
  detail: z.string().optional(),
  message: z.string().optional(),
  instance: z.string().optional(),
  traceId: z.string().optional(),
  code: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
});

export type ProblemaApi = z.infer<typeof problemaApiSchema>;

// ==========================================
// ERROR API
// ==========================================

export class ErrorApi extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly problem: ProblemaApi | null,
  ) {
    super(message);

    this.name = "ErrorApi";
  }

  /** Identificador de la petición en el servidor (ProblemDetails.traceId), para soporte. */
  get traceId(): string | undefined {
    return this.problem?.traceId;
  }

  /** 0 (sin respuesta), 408, 429 y 5xx: vale la pena ofrecer «Reintentar». */
  get reintentable(): boolean {
    return this.status === 0 || this.status === 408 || this.status === 429 || this.status >= 500;
  }
}

// ==========================================
// MENSAJES EN ESPAÑOL PARA FALLOS DEL SERVIDOR (QA-UI-003)
// El title de ProblemDetails es el texto estándar del estado HTTP en inglés («Service Unavailable»);
// nunca se muestra. Para 5xx sin detail se usa un mensaje que dice qué hacer.
// ==========================================

const mensajesPorEstado: Record<number, string> = {
  408: "El servidor tardó demasiado en responder. Intenta de nuevo.",
  429: "Hay demasiadas solicitudes en curso. Espera unos segundos e intenta de nuevo.",
  500: "Ocurrió un error interno en el servidor. Intenta de nuevo; si se repite, avisa a soporte con el código de seguimiento.",
  502: "El servidor no está disponible en este momento. Intenta de nuevo en unos segundos.",
  503: "El servidor o la base de datos tardaron demasiado en responder. Intenta de nuevo en unos segundos.",
  504: "El servidor tardó demasiado en responder. Intenta de nuevo en unos segundos.",
};

export function mensajeErrorHttp(status: number, problem: ProblemaApi | null): string {
  const propio = problem?.detail ?? problem?.message;
  if (propio && propio.trim()) return propio;
  if (status >= 500) return mensajesPorEstado[status] ?? mensajesPorEstado[500];
  return mensajesPorEstado[status] ?? problem?.title ?? `Error HTTP ${status}`;
}

// ==========================================
// ERROR CONTRATO
// ==========================================

export class ErrorContratoApi extends Error {
  constructor(
    message: string,
    readonly cause?: unknown,
  ) {
    super(message);

    this.name = "ErrorContratoApi";
  }
}

// ==========================================
// AXIOS
// ==========================================

// `window` no existe fuera del navegador (p. ej. en los tests).
const defaultApiBaseUrl = typeof window === "undefined"
  ? ""
  : window.location.origin;

const api = axios.create({
  withCredentials: true,
  baseURL: defaultApiBaseUrl,

  headers: {
    Accept: "application/json",
    "Content-Type": "application/json",
  },
});

export const ES_MODO_ESTATICO = import.meta.env.MODE !== "test";
if (ES_MODO_ESTATICO) api.defaults.adapter = staticAxiosAdapter;

// ==========================================
// REQUEST INTERCEPTOR
// ==========================================

/**
 * Sucursal y terminal que se envían en toda petición. Son fijas por decisión del propietario
 * (pendiente de confirmar si es temporal, QA-UI-004); el menú de cuenta las muestra en solo lectura.
 */
export const CONTEXTO_OPERATIVO_FIJO = { sucursal: '1', terminal: '1' } as const;

let csrfToken: string | null = null;
let csrfRequest: Promise<void> | null = null;
let sessionAbort = new AbortController();
let epoch = 0;
const requestEpoch = new WeakMap<object, number>();
let unauthorized: (() => void) | undefined;
let passwordRequired: (() => void) | undefined;

export function configureSecurityHandlers(onUnauthorized: () => void, onPasswordRequired: () => void) {
  unauthorized = onUnauthorized;
  passwordRequired = onPasswordRequired;
}

export function clientSessionEpoch() { return epoch; }

export function endClientSession() {
  epoch++;
  sessionAbort.abort();
  sessionAbort = new AbortController();
  csrfToken = null;
  csrfRequest = null;
}

export async function refreshCsrf() {
  if (csrfRequest) return csrfRequest;
  csrfRequest = (async () => {
    const response = await api.get('/api/users/csrf');
    csrfToken = z.object({ token: z.string().min(1) }).parse(response.data).token;
  })().finally(() => { csrfRequest = null; });
  return csrfRequest;
}

api.interceptors.request.use(async (config) => {
  const currentEpoch = epoch;
  const method = (config.method ?? 'get').toLowerCase();
  if (!['get', 'head', 'options'].includes(method)) {
    if (!csrfToken) await refreshCsrf();
    if (currentEpoch !== epoch) throw new axios.CanceledError('Session changed');
    config.headers.set('X-Duke-CSRF', csrfToken);
  }
  requestEpoch.set(config, currentEpoch);
  config.signal = config.signal ? AbortSignal.any([sessionAbort.signal, config.signal as AbortSignal]) : sessionAbort.signal;
  config.headers.delete('X-Duke-Usuario');
  config.headers.set('X-Duke-Sucursal', CONTEXTO_OPERATIVO_FIJO.sucursal);
  config.headers.set('X-Duke-Terminal', CONTEXTO_OPERATIVO_FIJO.terminal);
  return config;
});

// ==========================================
// RESPONSE INTERCEPTOR
// ==========================================

api.interceptors.response.use(
  (response) => {
    if (requestEpoch.get(response.config) !== epoch) throw new axios.CanceledError('Session changed');
    return response;
  },

  (error: AxiosError<unknown>) => {
    if (error instanceof ErrorApi || error instanceof ErrorContratoApi) throw error;
    // IMPORTANTE:
    // Si Axios canceló la petición,
    // NO convertirla en ErrorApi.

    if (axios.isCancel(error) || error.config && requestEpoch.get(error.config) !== epoch) {
      throw new axios.CanceledError("Request canceled");
    }

    // No hubo respuesta del servidor

    if (!error.response) {
      throw new ErrorApi(
        error.code === "ECONNABORTED" || error.code === "ETIMEDOUT"
          ? "El servidor tardó demasiado en responder. Intenta de nuevo."
          : "No se pudo conectar con el servidor. Revisa la conexión e intenta de nuevo.",

        0,

        null,
      );
    }

    // Error HTTP

    const parsed = problemaApiSchema.safeParse(error.response.data);

    const problem = parsed.success ? parsed.data : null;
    if (error.response.status === 401 && error.config?.url !== '/api/users/login') unauthorized?.();
    if (error.response.status === 403 && (problem?.code ?? problem?.title) === 'PasswordChangeRequired') passwordRequired?.();

    throw new ErrorApi(mensajeErrorHttp(error.response.status, problem), error.response.status, problem);
  },
);

// ==========================================
// REQUEST GENERIC
// ==========================================

export async function solicitar<T>(
  config: AxiosRequestConfig,

  schema: z.ZodType<T>,
): Promise<T> {
  if (ES_MODO_ESTATICO) {
    if (config.signal?.aborted) throw new axios.CanceledError("Request canceled");
    return solicitarEstatico(config, schema);
  }

  try {
    const response = await api.request(config);

    return schema.parse(response.data);
  } catch (error) {
    if (error instanceof z.ZodError) {
      throw new ErrorContratoApi(
        "La respuesta de la API no cumple el contrato.",
        error,
      );
    }

    throw error;
  }
}

export { api };
