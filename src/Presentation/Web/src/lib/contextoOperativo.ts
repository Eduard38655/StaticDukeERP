export function encabezadosContextoOperativo(): Record<string, string> {
  return {
    'X-Duke-Usuario': import.meta.env.VITE_DUKE_USUARIO ?? '1',
    'X-Duke-Sucursal': import.meta.env.VITE_DUKE_SUCURSAL ?? '1',
    'X-Duke-Terminal': import.meta.env.VITE_DUKE_TERMINAL ?? '1',
  }
}
