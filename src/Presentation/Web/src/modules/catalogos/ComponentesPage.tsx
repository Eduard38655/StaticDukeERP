import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiTrash2 } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { actualizarComponente, buscarProductosComponentes, crearComponente, eliminarComponente, listarComponentes } from "./api";
import type { Componente } from "./contracts";
import { mensajeError } from "./logic";
import { Card, Empty, ErrorBox, Field, Loading, iconButton, inputClass, primaryButton, secondaryButton } from "./ui";

const buscar = async (search: string, signal?: AbortSignal): Promise<SearchableSelectOption[]> =>
  (await buscarProductosComponentes(search, signal)).map((item) => ({ value: item.valor, text: item.texto }));

/** 6 COMPONENTES POR PRODUCTO (dbo.invdbfcomponentes). */
export default function ComponentesPage() {
  const puedeCrear = useAccess(6, "create");
  const puedeModificar = useAccess(6, "modify");
  const puedeQuitar = useAccess(6, "cancel");
  const [opciones, setOpciones] = useState<SearchableSelectOption[]>([]);
  const [producto, setProducto] = useState("");
  const [items, setItems] = useState<Componente[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [dialogo, setDialogo] = useState<{ modo: "crear" | "editar" | "quitar"; item?: Componente } | null>(null);
  const [form, setForm] = useState({ componente: "", cantidad: "1" });
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    buscar("", controller.signal).then(setOpciones).catch(() => undefined);
    return () => controller.abort();
  }, []);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    if (!producto) return;
    setLoading(true);
    setError(null);
    try {
      setItems(await listarComponentes(Number(producto), signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudieron cargar los componentes."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [producto]);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const abrir = (modo: "crear" | "editar" | "quitar", item?: Componente) => {
    setDialogo({ modo, item });
    setForm({ componente: item ? String(item.componente) : "", cantidad: item ? String(item.cantidad) : "1" });
    setFormError(null);
  };

  const guardar = async (event?: FormEvent) => {
    event?.preventDefault();
    if (!dialogo || savingRef.current) return;
    const cantidad = Number(form.cantidad);
    if (dialogo.modo !== "quitar" && (!Number.isFinite(cantidad) || cantidad <= 0)) return setFormError("La cantidad debe ser mayor que cero.");
    if (dialogo.modo === "crear" && !form.componente) return setFormError("Elige el producto componente.");
    if (dialogo.modo === "crear" && form.componente === producto) return setFormError("Un producto no puede ser componente de sí mismo.");
    savingRef.current = true;
    setSaving(true);
    setFormError(null);
    try {
      if (dialogo.modo === "crear") await crearComponente(Number(producto), Number(form.componente), cantidad);
      else if (dialogo.modo === "editar") await actualizarComponente(Number(producto), dialogo.item!.componente, cantidad);
      else await eliminarComponente(Number(producto), dialogo.item!.componente);
      setDialogo(null);
      await cargar();
    } catch (cause) {
      setFormError(mensajeError(cause, "No se pudo completar la operación."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Componentes por producto">
      <PageHeader id="componentes" context="Inventario · Programa 6" title="Componentes por producto"
        description="Define qué productos y en qué cantidad componen un producto compuesto."
        action={puedeCrear && producto ? <button type="button" className={primaryButton} onClick={() => abrir("crear")}><FiPlus aria-hidden="true" /> Agregar componente</button> : null} />
      <Card className="p-4">
        <Field label="Producto compuesto">
          <SearchableSelect label="Producto compuesto" value={producto} options={opciones} placeholder="Busca un producto" searchOptions={buscar} onChange={setProducto} />
        </Field>
      </Card>
      <ErrorBox message={error} onRetry={() => void cargar()} />
      {producto ? (
        <Card>
          {loading ? <Loading /> : items.length === 0 ? <Empty text="Este producto no tiene componentes." /> : (
            <ul className="divide-y divide-border">
              {items.map((item) => (
                <li key={item.componente} className="flex items-center justify-between gap-3 px-4 py-3 text-sm">
                  <div className="min-w-0">
                    <p className="font-medium text-foreground">{item.descripcion ?? `Producto ${item.componente}`}</p>
                    <p className="text-xs text-muted-foreground">#{item.componente}{item.referencia ? ` · ${item.referencia}` : ""} · Cantidad <strong className="text-foreground">{item.cantidad}</strong></p>
                  </div>
                  <div className="flex gap-2">
                    {puedeModificar ? <button type="button" className={iconButton} onClick={() => abrir("editar", item)} aria-label={`Editar cantidad de ${item.descripcion ?? item.componente}`}><FiEdit2 aria-hidden="true" /></button> : null}
                    {puedeQuitar ? <button type="button" className={iconButton} onClick={() => abrir("quitar", item)} aria-label={`Quitar ${item.descripcion ?? item.componente}`}><FiTrash2 aria-hidden="true" /></button> : null}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Card>
      ) : null}
      <AppDialog open={dialogo !== null} onClose={() => { if (!saving) setDialogo(null); }} closeDisabled={saving}
        tone={dialogo?.modo === "quitar" ? "danger" : "primary"}
        title={dialogo?.modo === "crear" ? "Agregar componente" : dialogo?.modo === "editar" ? "Editar cantidad" : "Quitar componente"}
        description={dialogo?.modo === "quitar" ? "La tabla legacy no tiene estado nulo: el componente se elimina de la composición." : undefined}
        footer={<>
          <button type="button" className={secondaryButton} disabled={saving} onClick={() => setDialogo(null)}>Cancelar</button>
          <button type="submit" form="form-componente" className={primaryButton} disabled={saving}>{saving ? "Guardando…" : dialogo?.modo === "quitar" ? "Quitar" : "Guardar"}</button>
        </>}>
        <form id="form-componente" className="grid gap-4" onSubmit={(event) => void guardar(event)}>
          <ErrorBox message={formError} />
          {dialogo?.modo === "crear" ? (
            <Field label="Componente">
              <SearchableSelect label="Componente" value={form.componente} options={opciones} placeholder="Busca el componente" searchOptions={buscar} onChange={(value) => setForm({ ...form, componente: value })} />
            </Field>
          ) : null}
          {dialogo?.modo !== "quitar" ? (
            <Field label="Cantidad"><input type="number" inputMode="decimal" min="0.01" step="0.01" className={inputClass} value={form.cantidad} onChange={(event) => setForm({ ...form, cantidad: event.target.value })} required /></Field>
          ) : <p className="text-sm text-muted-foreground">{dialogo.item?.descripcion}</p>}
        </form>
      </AppDialog>
    </section>
  );
}
