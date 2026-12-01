import { z } from 'zod'
import { credencialesSchema, sesionSchema } from '@/Views/usuarios/esquemas'
import type { Credenciales, Sesion } from '@/Views/usuarios/tipos'
import { api, ES_MODO_ESTATICO, ErrorApi, refreshCsrf, solicitar } from '@/lib/http'

const STATIC_SESSION_KEY = 'dukeerp-demo-session-v1'
const STATIC_DEMO_EMAIL = 'example@gmail.com'

function obtenerSesionEstatica(): Sesion {
  const saved = window.localStorage.getItem(STATIC_SESSION_KEY)
  if (!saved) throw new ErrorApi('Inicia sesión con la cuenta de demostración.', 401, null)
  const session = sesionSchema.parse(JSON.parse(saved))
  if (Date.parse(session.expiresAt) <= Date.now()) {
    window.localStorage.removeItem(STATIC_SESSION_KEY)
    throw new ErrorApi('La sesión de demostración expiró. Inicia sesión de nuevo.', 401, null)
  }
  return session
}

export async function iniciarSesion(datos: Credenciales): Promise<Sesion> {
  if (ES_MODO_ESTATICO) {
    if (
      datos.username.trim().toLowerCase() !== STATIC_DEMO_EMAIL ||
      datos.password !== STATIC_DEMO_EMAIL
    ) {
      throw new ErrorApi('Usa example@gmail.com como correo y contraseña de demostración.', 401, null)
    }

    const session = sesionSchema.parse({
      employeeCode: 1,
      username: STATIC_DEMO_EMAIL,
      displayName: 'Usuario de demostración',
      mustChangePassword: false,
      expiresAt: new Date(Date.now() + 8 * 60 * 60 * 1000).toISOString(),
      permissions: [],
    })
    window.localStorage.setItem(STATIC_SESSION_KEY, JSON.stringify(session))
    return session
  }

  await refreshCsrf()
  const session = await solicitar({ method: 'post', url: '/api/users/login', data: credencialesSchema.parse(datos) }, sesionSchema)
  await refreshCsrf()
  return session
}

export const obtenerSesion = () => ES_MODO_ESTATICO
  ? Promise.resolve().then(obtenerSesionEstatica)
  : solicitar({ method: 'get', url: '/api/users/session' }, sesionSchema)

export async function salir() {
  if (ES_MODO_ESTATICO) {
    window.localStorage.removeItem(STATIC_SESSION_KEY)
    return
  }
  await refreshCsrf()
  await api.post('/api/users/logout')
}

export async function cambiarClave(data: { currentPassword: string; newPassword: string; confirmation: string }) {
  const validated = z.object({ currentPassword: z.string().min(1).max(128), newPassword: z.string().min(4).max(128).refine((value) => value.trim().length > 0, { message: 'La clave no puede contener únicamente espacios.' }), confirmation: z.string() })
    .refine((value) => value.newPassword === value.confirmation, { message: 'La confirmación no coincide.' }).parse(data)
  await refreshCsrf()
  const session = await solicitar({ method: 'post', url: '/api/users/change-password', data: validated }, sesionSchema)
  await refreshCsrf()
  return session
}
