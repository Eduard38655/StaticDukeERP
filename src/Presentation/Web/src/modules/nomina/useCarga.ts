import { useCallback, useEffect, useState } from "react";
import { esCancelacion, mensajeError } from "./nominaLogic";

/** Carga con cancelación al desmontar o cambiar dependencias; `recargar` repite la consulta. */
export function useCarga<T>(cargar: ((signal: AbortSignal) => Promise<T>) | null) {
  const [estado, setEstado] = useState<{ datos: T | null; cargando: boolean; error: string | null }>({ datos: null, cargando: Boolean(cargar), error: null });
  const [version, setVersion] = useState(0);
  useEffect(() => {
    if (!cargar) {
      setEstado({ datos: null, cargando: false, error: null });
      return;
    }
    const controller = new AbortController();
    setEstado((previo) => ({ ...previo, cargando: true, error: null }));
    cargar(controller.signal)
      .then((datos) => {
        if (!controller.signal.aborted) setEstado({ datos, cargando: false, error: null });
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted || esCancelacion(error)) return;
        setEstado({ datos: null, cargando: false, error: mensajeError(error, "No se pudo cargar la información.") });
      });
    return () => controller.abort();
  }, [cargar, version]);

  const recargar = useCallback(() => setVersion((valor) => valor + 1), []);
  return { ...estado, recargar };
}
