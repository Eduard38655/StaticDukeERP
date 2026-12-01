import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiSearch } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { guardarConfiguracion, listarConfiguracion } from "./api";
import type { ConfiguracionItem } from "./contracts";
import { cambioConfiguracion, etiquetaConfiguracion, mensajeError, nombresModulo, valorInicialConfiguracion } from "./logic";
import { Card, Empty, ErrorBox, Field, Loading, SuccessBox, iconButton, inputClass, primaryButton, secondaryButton } from "./ui";

const nombreModulo = (modulo: number) => (modulo === 0 ? "General" : nombresModulo[modulo] ?? `Módulo ${modulo}`);

export default function ConfiguracionGeneralPage() {
  const puedeModificar = useAccess(17, "modify");
  const [items, setItems] = useState<ConfiguracionItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [modulo, setModulo] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const [editing, setEditing] = useState<ConfiguracionItem | null>(null);
  const [valor, setValor] = useState("");
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      setItems(await listarConfiguracion(signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudo cargar la configuración."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const modulos = useMemo(() => [...new Set(items.map((item) => item.modulo))].sort((a, b) => a - b), [items]);
  const visibles = useMemo(() => {
    const texto = search.trim().toLowerCase();
    return items.filter(
      (item) =>
        (modulo === null || item.modulo === modulo) &&
        (!texto || item.descripcion.toLowerCase().includes(texto) || String(item.numero) === texto),
    );
  }, [items, modulo, search]);

  const abrir = (item: ConfiguracionItem) => {
    setEditing(item);
    setValor(valorInicialConfiguracion(item));
    setFormError(null);
    setAviso(null);
  };

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (!editing || savingRef.current) return;
    const cambio = cambioConfiguracion(editing, valor);
    if (typeof cambio === "string") {
      setFormError(cambio);
      return;
    }
    savingRef.current = true;
    setSaving(true);
    setFormError(null);
    try {
      await guardarConfiguracion([cambio]);
      setAviso(`Opción ${editing.numero} actualizada.`);
      setEditing(null);
      await cargar();
    } catch (cause) {
      setFormError(mensajeError(cause, "No se pudo guardar la opción."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Configuración general">
      <PageHeader
        id="configuracion-general"
        context="Sistema · Programa 17"
        title="Configuración general"
        description="Opciones de dbo.invdbfconfiguracion. Los cambios se guardan con pa_gen_configuracion y afectan a toda la empresa."
      />
      <SuccessBox message={aviso} />
      <ErrorBox message={error} onRetry={() => void cargar()} />
      <Card>
        <div className="grid gap-3 border-b border-border p-4">
          <label className="relative max-w-md">
            <span className="sr-only">Buscar opción</span>
            <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <input className={`${inputClass} pl-9`} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por descripción o número" />
          </label>
          <div className="flex gap-2 overflow-x-auto pb-1" role="tablist" aria-label="Módulos">
            {[null, ...modulos].map((item) => (
              <button
                key={item ?? "todos"}
                type="button"
                role="tab"
                aria-selected={modulo === item}
                onClick={() => setModulo(item)}
                className={`min-h-10 whitespace-nowrap rounded-xl px-3 text-sm pointer-coarse:min-h-11 ${modulo === item ? "bg-primary text-primary-foreground" : "border border-border text-muted-foreground hover:bg-muted"}`}
              >
                {item === null ? "Todos" : nombreModulo(item)}
              </button>
            ))}
          </div>
        </div>
        {loading ? (
          <Loading />
        ) : visibles.length === 0 ? (
          <Empty text="No hay opciones con esos filtros." />
        ) : (
          <ul className="divide-y divide-border">
            {visibles.map((item) => (
              <li key={item.numero} className="flex items-center justify-between gap-3 px-4 py-3">
                <div className="min-w-0">
                  <p className="text-sm font-medium text-foreground">{item.descripcion}</p>
                  <p className="text-xs text-muted-foreground">
                    #{item.numero} · {nombreModulo(item.modulo)} · <span className="font-semibold text-foreground">{etiquetaConfiguracion(item)}</span>
                  </p>
                </div>
                {puedeModificar && item.editable ? (
                  <button type="button" className={iconButton} onClick={() => abrir(item)} aria-label={`Editar ${item.descripcion}`}>
                    <FiEdit2 aria-hidden="true" />
                  </button>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Card>

      <AppDialog
        open={editing !== null}
        onClose={() => { if (!saving) setEditing(null); }}
        closeDisabled={saving}
        title={editing?.descripcion ?? ""}
        description={editing ? `Opción ${editing.numero} · ${editing.tipo}` : undefined}
        footer={
          <>
            <button type="button" className={secondaryButton} onClick={() => setEditing(null)} disabled={saving}>Cancelar</button>
            <button type="submit" form="form-configuracion" className={primaryButton} disabled={saving}>{saving ? "Guardando…" : "Guardar"}</button>
          </>
        }
      >
        {editing ? (
          <form id="form-configuracion" className="grid gap-4" onSubmit={(event) => void guardar(event)}>
            <ErrorBox message={formError} />
            <ControlConfiguracion item={editing} valor={valor} onChange={setValor} />
          </form>
        ) : null}
      </AppDialog>
    </section>
  );
}

function ControlConfiguracion({ item, valor, onChange }: { item: ConfiguracionItem; valor: string; onChange: (valor: string) => void }) {
  if (item.tipo === "BOLEAN") {
    return (
      <div className="flex gap-2">
        {[{ v: "1", t: "Sí" }, { v: "0", t: "No" }].map((opcion) => (
          <label key={opcion.v} className={`flex min-h-11 flex-1 cursor-pointer items-center justify-center rounded-xl border text-sm ${valor === opcion.v ? "border-primary bg-primary/5 font-semibold text-primary" : "border-border"}`}>
            <input type="radio" className="sr-only" name="valor-bool" checked={valor === opcion.v} onChange={() => onChange(opcion.v)} />
            {opcion.t}
          </label>
        ))}
      </div>
    );
  }
  if ((item.tipo === "INTEGER" || item.tipo === "INT") && item.opciones.length) {
    return (
      <Field label="Opción" hint="Se guarda la posición elegida, como en el sistema anterior.">
        <SearchableSelect
          label="Opción"
          value={valor}
          placeholder="Selecciona una opción"
          options={[{ value: "0", text: "Sin selección" }, ...item.opciones.map((texto, index) => ({ value: String(index + 1), text: texto }))]}
          onChange={onChange}
        />
      </Field>
    );
  }
  if (item.tipo === "DATE") {
    return <Field label="Fecha"><input type="date" className={inputClass} value={valor} onChange={(event) => onChange(event.target.value)} required /></Field>;
  }
  if (item.tipo === "INTEGER" || item.tipo === "INT" || item.tipo === "NUMERIC") {
    return (
      <Field label="Valor">
        <input type="number" inputMode="decimal" step={item.tipo === "NUMERIC" ? "0.01" : "1"} className={inputClass} value={valor} onChange={(event) => onChange(event.target.value)} required />
      </Field>
    );
  }
  return (
    <Field label="Texto" hint={item.secreto ? "Valor protegido: déjalo vacío para conservar el actual." : undefined}>
      <input type={item.secreto ? "password" : "text"} autoComplete="off" maxLength={200} className={inputClass} value={valor} onChange={(event) => onChange(event.target.value)} />
    </Field>
  );
}
