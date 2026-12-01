import { z } from "zod";
import { enviar, refrescarCsrf, reiniciarCsrf, solicitar } from "@/lib/http";

const permisoSchema = z.object({
  code: z.number(),
  description: z.string(),
  consult: z.boolean(),
  create: z.boolean(),
  modify: z.boolean(),
  cancel: z.boolean(),
  print: z.boolean(),
});

export const sesionSchema = z.object({
  employeeCode: z.number().int().positive(),
  username: z.string(),
  displayName: z.string(),
  mustChangePassword: z.boolean(),
  expiresAt: z.string(),
  permissions: z.array(permisoSchema),
});

export type Sesion = z.infer<typeof sesionSchema>;

// El token CSRF depende de la identidad: se pide antes y después de cada cambio de sesión.
export async function iniciarSesion(username: string, password: string): Promise<Sesion> {
  reiniciarCsrf();
  await refrescarCsrf();
  const sesion = await solicitar({ method: "POST", url: "/api/users/login", data: { username: username.trim(), password } }, sesionSchema);
  reiniciarCsrf();
  await refrescarCsrf();
  return sesion;
}

export const obtenerSesion = (signal?: AbortSignal) =>
  solicitar({ url: "/api/users/session", signal }, sesionSchema);

export async function cerrarSesion(): Promise<void> {
  try {
    await enviar({ method: "POST", url: "/api/users/logout" });
  } finally {
    reiniciarCsrf();
  }
}

export async function cambiarClave(currentPassword: string, newPassword: string, confirmation: string): Promise<Sesion> {
  const sesion = await solicitar(
    { method: "POST", url: "/api/users/change-password", data: { currentPassword, newPassword, confirmation } },
    sesionSchema,
  );
  reiniciarCsrf();
  await refrescarCsrf();
  return sesion;
}
