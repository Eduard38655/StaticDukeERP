import { useCallback, useEffect, useState } from "react";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { nominaApi, type EmpleadoResumen } from "./nominaApi";
import { esCancelacion } from "./nominaLogic";

const opcion = (empleado: EmpleadoResumen): SearchableSelectOption => ({
  value: String(empleado.codigo),
  text: `${empleado.codigo} · ${empleado.nombre}${empleado.nulo ? " (inactivo)" : ""}`,
  sheetTitle: empleado.nombre,
  sheetLines: [`Código ${empleado.codigo}`, empleado.cedula ? `Cédula ${empleado.cedula}` : "", empleado.cargo].filter(Boolean),
});

/** Selector buscable de empleados (GET /api/payroll/employees, sin datos salariales). */
export function SelectorEmpleado({
  valor,
  onChange,
  etiqueta = "Empleado",
  incluirInactivos = false,
  disabled,
  placeholder = "Buscar empleado por nombre, cédula o código",
}: {
  valor: number | null;
  onChange: (codigo: number | null, empleado: EmpleadoResumen | null) => void;
  etiqueta?: string;
  incluirInactivos?: boolean;
  disabled?: boolean;
  placeholder?: string;
}) {
  const [empleados, setEmpleados] = useState<EmpleadoResumen[]>([]);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi
      .empleados("", incluirInactivos, controller.signal)
      .then(setEmpleados)
      .catch((error: unknown) => {
        if (!esCancelacion(error)) setEmpleados([]);
      });
    return () => controller.abort();
  }, [incluirInactivos]);

  const buscar = useCallback(
    async (texto: string, signal?: AbortSignal) => {
      const encontrados = await nominaApi.empleados(texto, incluirInactivos, signal);
      setEmpleados((previos) => {
        const mapa = new Map(previos.map((empleado) => [empleado.codigo, empleado]));
        encontrados.forEach((empleado) => mapa.set(empleado.codigo, empleado));
        return [...mapa.values()];
      });
      return encontrados.map(opcion);
    },
    [incluirInactivos],
  );

  return (
    <div className="min-w-0 space-y-1.5">
      <span className="text-sm font-medium">{etiqueta}</span>
      <SearchableSelect
      label={etiqueta}
      placeholder={placeholder}
      disabled={disabled}
      value={valor ? String(valor) : ""}
      options={empleados.map(opcion)}
      searchOptions={buscar}
      sheet={{ title: etiqueta, searchPlaceholder: placeholder, touch: true }}
      onChange={(texto) => {
        const codigo = Number(texto) || null;
        onChange(codigo, empleados.find((empleado) => empleado.codigo === codigo) ?? null);
      }}
      />
    </div>
  );
}
