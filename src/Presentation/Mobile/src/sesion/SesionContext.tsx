import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { cambiarClave, cerrarSesion, iniciarSesion, obtenerSesion, type Sesion } from "@/api/sesion";
import { cargarServidor, guardarServidor, guardarUltimoUsuario, normalizarServidor } from "@/lib/config";
import { ErrorApi, configurarManejadoresSesion, configurarServidor, mensajeError, reiniciarCsrf } from "@/lib/http";

interface ValorSesion {
  cargando: boolean;
  sesion: Sesion | null;
  servidor: string;
  avisoInicial: string | null;
  entrar: (usuario: string, clave: string) => Promise<void>;
  salir: () => Promise<void>;
  cambiarClave: (actual: string, nueva: string, confirmacion: string) => Promise<void>;
  cambiarServidor: (servidor: string) => Promise<void>;
}

const SesionContext = createContext<ValorSesion | null>(null);

export function SesionProvider({ children }: { children: ReactNode }) {
  const [cargando, setCargando] = useState(true);
  const [sesion, setSesion] = useState<Sesion | null>(null);
  const [servidor, setServidor] = useState("");
  const [avisoInicial, setAvisoInicial] = useState<string | null>(null);

  useEffect(() => {
    configurarManejadoresSesion(
      () => { reiniciarCsrf(); setSesion(null); },
      () => setSesion((actual) => actual ? { ...actual, mustChangePassword: true } : actual),
    );
    let activo = true;
    void (async () => {
      const url = await cargarServidor();
      configurarServidor(url);
      if (activo) setServidor(url);
      try {
        const actual = await obtenerSesion();
        if (activo) setSesion(actual);
      } catch (error) {
        // 401 solo significa que no hay sesión; cualquier otro error se muestra en el login.
        if (activo && !(error instanceof ErrorApi && error.status === 401)) {
          setAvisoInicial(mensajeError(error, "No se pudo verificar la sesión."));
        }
      } finally {
        if (activo) setCargando(false);
      }
    })();
    return () => { activo = false; };
  }, []);

  const entrar = useCallback(async (usuario: string, clave: string) => {
    const nueva = await iniciarSesion(usuario, clave);
    await guardarUltimoUsuario(usuario);
    setAvisoInicial(null);
    setSesion(nueva);
  }, []);

  const salir = useCallback(async () => {
    try { await cerrarSesion(); } catch { /* Si la API no responde, igual se sale localmente. */ }
    setSesion(null);
  }, []);

  const actualizarClave = useCallback(async (actual: string, nueva: string, confirmacion: string) => {
    setSesion(await cambiarClave(actual, nueva, confirmacion));
  }, []);

  const cambiarServidor = useCallback(async (valor: string) => {
    const url = normalizarServidor(valor);
    if (!url) return;
    configurarServidor(url);
    await guardarServidor(url);
    setServidor(url);
  }, []);

  const valor = useMemo<ValorSesion>(() => ({
    cargando, sesion, servidor, avisoInicial, entrar, salir, cambiarClave: actualizarClave, cambiarServidor,
  }), [cargando, sesion, servidor, avisoInicial, entrar, salir, actualizarClave, cambiarServidor]);

  return <SesionContext.Provider value={valor}>{children}</SesionContext.Provider>;
}

export function useSesion(): ValorSesion {
  const valor = useContext(SesionContext);
  if (!valor) throw new Error("useSesion debe usarse dentro de SesionProvider.");
  return valor;
}
