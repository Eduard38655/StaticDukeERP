import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { FiSave } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { useAccess } from "@/modules/security/useAccess";
import { actualizarEmpresa, obtenerEmpresa } from "./api";
import CatalogoPage from "./CatalogoPage";
import type { EmpresaDatos } from "./contracts";
import { buscarCatalogo } from "./definiciones";
import { mensajeError } from "./logic";
import { Card, ErrorBox, Field, Loading, SuccessBox, inputClass, primaryButton } from "./ui";

const campos: { clave: keyof EmpresaDatos; etiqueta: string; max: number; tipo?: string }[] = [
  { clave: "nombre", etiqueta: "Nombre", max: 100 },
  { clave: "rnc", etiqueta: "RNC / cédula", max: 30 },
  { clave: "direccion", etiqueta: "Dirección", max: 150 },
  { clave: "telefono", etiqueta: "Teléfono", max: 100, tipo: "tel" },
  { clave: "correo", etiqueta: "Correo", max: 100, tipo: "email" },
  { clave: "razonSocial", etiqueta: "Razón social", max: 200 },
  { clave: "nombreComercial", etiqueta: "Nombre comercial", max: 200 },
  { clave: "actividadEconomica", etiqueta: "Actividad económica", max: 200 },
  { clave: "telefonoEmisor", etiqueta: "Teléfono del emisor", max: 20, tipo: "tel" },
  { clave: "telefonoEmisor2", etiqueta: "Teléfono del emisor 2", max: 20, tipo: "tel" },
  { clave: "sitioWeb", etiqueta: "Sitio web", max: 200, tipo: "url" },
];

export default function EmpresaPage() {
  const puedeModificar = useAccess(700, "modify");
  const [datos, setDatos] = useState<EmpresaDatos | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);
  const sucursales = buscarCatalogo("sucursales");

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      setDatos((await obtenerEmpresa(signal)).datos);
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudo cargar la empresa."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (!datos || savingRef.current) return;
    savingRef.current = true;
    setSaving(true);
    setError(null);
    setAviso(null);
    try {
      setDatos((await actualizarEmpresa(datos)).datos);
      setAviso("Datos de la empresa guardados.");
    } catch (cause) {
      setError(mensajeError(cause, "No se pudo guardar la empresa."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Empresa">
      <PageHeader
        id="empresa"
        context="Utilitarios · Programa 700"
        title="Empresa"
        description="Datos del emisor en Duke_Comun.dbo.invdbfempresas. Son compartidos por todas las bases operativas."
      />
      <SuccessBox message={aviso} />
      <ErrorBox message={error} onRetry={datos ? undefined : () => void cargar()} />
      {loading ? (
        <Loading />
      ) : datos ? (
        <Card className="p-4">
          <form className="grid gap-4 sm:grid-cols-2" onSubmit={(event) => void guardar(event)}>
            {campos.map((campo) => (
              <Field key={campo.clave} label={campo.etiqueta}>
                <input
                  className={inputClass}
                  type={campo.tipo ?? "text"}
                  maxLength={campo.max}
                  required={campo.clave === "nombre"}
                  disabled={!puedeModificar || saving}
                  value={datos[campo.clave] ?? ""}
                  onChange={(event) => setDatos({ ...datos, [campo.clave]: event.target.value })}
                />
              </Field>
            ))}
            {puedeModificar ? (
              <div className="sm:col-span-2">
                <button type="submit" className={primaryButton} disabled={saving}>
                  <FiSave aria-hidden="true" /> {saving ? "Guardando…" : "Guardar empresa"}
                </button>
              </div>
            ) : null}
          </form>
        </Card>
      ) : null}
      {sucursales ? <CatalogoPage definicion={sucursales} embedded /> : null}
    </section>
  );
}
