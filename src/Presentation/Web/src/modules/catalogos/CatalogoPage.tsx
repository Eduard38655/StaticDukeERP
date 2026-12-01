import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiSearch, FiSlash } from "react-icons/fi";
import { useParams } from "react-router-dom";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import Pagination from "@/Views/clientes/Pagination";
import { actualizarCatalogo, anularCatalogo, crearCatalogo, listarCatalogo, listarOpciones } from "./api";
import type { CatalogoItem, Opcion } from "./contracts";
import { buscarCatalogo, type CampoDefinicion, type CatalogoDefinicion } from "./definiciones";
import {
  construirSolicitud,
  formularioDesdeItem,
  formularioVacio,
  mensajeError,
  textoCampo,
  validarFormulario,
  type FormularioCatalogo,
} from "./logic";
import { Card, Empty, ErrorBox, EstadoBadge, Field, Loading, iconButton, inputClass, primaryButton, secondaryButton } from "./ui";

const PAGE_SIZE = 20;

/** Ruta /catalogos/:clave: resuelve la definición y delega en la pantalla genérica. */
export function CatalogoRoutePage({ clave: claveFija }: { clave?: string }) {
  const { clave = "" } = useParams();
  const definicion = buscarCatalogo(claveFija ?? clave);
  if (!definicion) return <ErrorBox message="El catálogo solicitado no existe." />;
  return <CatalogoPage key={definicion.clave} definicion={definicion} />;
}

export default function CatalogoPage({ definicion, embedded = false }: { definicion: CatalogoDefinicion; embedded?: boolean }) {
  const puedeCrear = useAccess(definicion.codigo, "create");
  const puedeModificar = useAccess(definicion.codigo, "modify");
  const puedeAnular = useAccess(definicion.codigo, "cancel");
  const [items, setItems] = useState<CatalogoItem[]>([]);
  const [total, setTotal] = useState({ items: 0, pages: 0 });
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [incluirAnulados, setIncluirAnulados] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<CatalogoItem | null>(null);
  const [formOpen, setFormOpen] = useState(false);
  const [form, setForm] = useState<FormularioCatalogo>(() => formularioVacio(definicion));
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [cancelTarget, setCancelTarget] = useState<CatalogoItem | null>(null);
  const [referencias, setReferencias] = useState<Record<string, Opcion[]>>({});
  const savingRef = useRef(false);

  const cargar = useCallback(
    async (signal?: AbortSignal) => {
      setLoading(true);
      setError(null);
      try {
        const pagina = await listarCatalogo(definicion.clave, activeSearch, incluirAnulados, page, PAGE_SIZE, signal);
        setItems(pagina.items);
        setTotal({ items: pagina.totalItems, pages: pagina.totalPages });
      } catch (cause) {
        if (!signal?.aborted) setError(mensajeError(cause, `No se pudo cargar ${definicion.titulo.toLowerCase()}.`));
      } finally {
        if (!signal?.aborted) setLoading(false);
      }
    },
    [activeSearch, definicion, incluirAnulados, page],
  );

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  // Etiquetas de referencias (vendedores, cuentas, tasas) para mostrar texto en lugar del código.
  useEffect(() => {
    const controller = new AbortController();
    const conReferencia = definicion.campos.filter((campo) => campo.referencia);
    void Promise.all(
      conReferencia.map(async (campo) => [campo.nombre, await listarOpciones(campo.referencia!, undefined, controller.signal)] as const),
    )
      .then((pares) => setReferencias(Object.fromEntries(pares)))
      .catch(() => undefined);
    return () => controller.abort();
  }, [definicion]);

  const etiquetas = useMemo(
    () =>
      Object.fromEntries(
        Object.entries(referencias).map(([nombre, opciones]) => [nombre, new Map(opciones.map((opcion) => [opcion.valor, opcion.texto]))]),
      ),
    [referencias],
  );

  const abrirNuevo = () => {
    setEditing(null);
    setForm(formularioVacio(definicion));
    setFormError(null);
    setFormOpen(true);
  };

  const abrirEdicion = (item: CatalogoItem) => {
    setEditing(item);
    setForm(formularioDesdeItem(definicion, item));
    setFormError(null);
    setFormOpen(true);
  };

  const cerrarFormulario = () => {
    if (!saving) setFormOpen(false);
  };

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (savingRef.current) return;
    const validacion = validarFormulario(definicion, form);
    if (validacion) {
      setFormError(validacion);
      return;
    }
    savingRef.current = true;
    setSaving(true);
    setFormError(null);
    try {
      const solicitud = construirSolicitud(definicion, form);
      if (editing) await actualizarCatalogo(definicion.clave, editing.codigo, solicitud);
      else await crearCatalogo(definicion.clave, solicitud);
      setFormOpen(false);
      await cargar();
    } catch (cause) {
      setFormError(mensajeError(cause, "No se pudo guardar el registro."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  const anular = async () => {
    if (!cancelTarget || savingRef.current) return;
    savingRef.current = true;
    setSaving(true);
    setFormError(null);
    try {
      await anularCatalogo(definicion.clave, cancelTarget.codigo);
      setCancelTarget(null);
      await cargar();
    } catch (cause) {
      setFormError(mensajeError(cause, "No se pudo anular el registro."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  const enviarBusqueda = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
  };

  const protegido = (item: CatalogoItem) => definicion.protegidos?.includes(item.codigo) ?? false;
  const nuevo = puedeCrear ? (
    <button type="button" className={primaryButton} onClick={abrirNuevo}>
      <FiPlus aria-hidden="true" /> Nuevo
    </button>
  ) : null;

  return (
    <section className="space-y-4 pb-4" aria-label={definicion.titulo}>
      {embedded ? (
        <div className="flex items-center justify-between gap-3">
          <h2 className="text-lg font-semibold text-foreground">{definicion.titulo}</h2>
          {nuevo}
        </div>
      ) : (
        <PageHeader id={`catalogo-${definicion.clave}`} context={definicion.contexto} title={definicion.titulo} description={definicion.descripcion} action={nuevo} />
      )}

      <Card>
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <form className="flex w-full max-w-md gap-2" onSubmit={enviarBusqueda} role="search">
            <label className="relative flex-1">
              <span className="sr-only">Buscar en {definicion.titulo}</span>
              <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
              <input className={`${inputClass} pl-9`} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por descripción o código" />
            </label>
            <button type="submit" className={secondaryButton}>Buscar</button>
          </form>
          <label className="flex min-h-11 items-center gap-2 text-sm text-muted-foreground">
            <input type="checkbox" className="size-4" checked={incluirAnulados} onChange={(event) => { setIncluirAnulados(event.target.checked); setPage(1); }} />
            Mostrar anulados
          </label>
        </div>

        <div className="p-4">
          <ErrorBox message={error} onRetry={() => void cargar()} />
        </div>
        {loading ? (
          <Loading />
        ) : items.length === 0 ? (
          <Empty text={activeSearch ? "No hay resultados para la búsqueda." : "Todavía no hay registros."} />
        ) : (
          <ul className="divide-y divide-border">
            {items.map((item) => (
              <li key={item.codigo} className="flex flex-col gap-3 px-4 py-3 sm:flex-row sm:items-center sm:justify-between">
                <div className="min-w-0">
                  <p className="flex flex-wrap items-center gap-2">
                    <span className="font-mono text-xs text-muted-foreground">#{item.codigo}</span>
                    <span className="font-medium text-foreground">{item.descripcion}</span>
                    <EstadoBadge nulo={item.nulo} />
                  </p>
                  {definicion.campos.length ? (
                    <dl className="mt-1 flex flex-wrap gap-x-4 gap-y-1 text-xs text-muted-foreground">
                      {definicion.campos.map((campo) => (
                        <div key={campo.nombre} className="flex gap-1">
                          <dt>{campo.etiqueta}:</dt>
                          <dd className="text-foreground">{textoCampo(campo, item.campos[campo.nombre], etiquetas[campo.nombre])}</dd>
                        </div>
                      ))}
                    </dl>
                  ) : null}
                </div>
                {protegido(item) ? (
                  <span className="text-xs text-muted-foreground">Registro del sistema</span>
                ) : (
                  <div className="flex gap-2 self-end sm:self-auto">
                    {puedeModificar ? (
                      <button type="button" className={iconButton} onClick={() => abrirEdicion(item)} aria-label={`Editar ${item.descripcion}`}>
                        <FiEdit2 aria-hidden="true" />
                      </button>
                    ) : null}
                    {puedeAnular && item.nulo === 0 ? (
                      <button type="button" className={iconButton} onClick={() => { setFormError(null); setCancelTarget(item); }} aria-label={`Anular ${item.descripcion}`}>
                        <FiSlash aria-hidden="true" />
                      </button>
                    ) : null}
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
        <Pagination page={page} totalPages={total.pages || 1} totalItems={total.items} currentItems={items.length} cargando={loading} onPageChange={setPage} />
      </Card>

      <AppDialog
        open={formOpen}
        onClose={cerrarFormulario}
        closeDisabled={saving}
        title={editing ? `Editar ${definicion.titulo.toLowerCase()}` : `Nuevo registro · ${definicion.titulo}`}
        description={editing ? `Código ${editing.codigo}` : "El código se asigna automáticamente."}
        footer={
          <>
            <button type="button" className={secondaryButton} onClick={cerrarFormulario} disabled={saving}>Cancelar</button>
            <button type="submit" form={`form-${definicion.clave}`} className={primaryButton} disabled={saving}>
              {saving ? "Guardando…" : "Guardar"}
            </button>
          </>
        }
      >
        <form id={`form-${definicion.clave}`} className="grid gap-4" onSubmit={(event) => void guardar(event)}>
          <ErrorBox message={formError} />
          <Field label="Descripción">
            <input
              autoFocus
              className={inputClass}
              maxLength={definicion.longitudDescripcion}
              value={form.descripcion}
              onChange={(event) => setForm({ ...form, descripcion: event.target.value })}
              required
            />
          </Field>
          {definicion.campos.map((campo) => (
            <CampoInput
              key={campo.nombre}
              campo={campo}
              valor={form.campos[campo.nombre] ?? ""}
              opcionesReferencia={referencias[campo.nombre] ?? []}
              onChange={(valor) => setForm({ ...form, campos: { ...form.campos, [campo.nombre]: valor } })}
            />
          ))}
          {editing ? (
            <fieldset className="grid gap-2">
              <legend className="text-sm font-medium text-foreground">Estado</legend>
              <div className="flex gap-2">
                {[{ valor: 0, texto: "Activo" }, { valor: 1, texto: "Anulado" }].map((opcion) => (
                  <label key={opcion.valor} className={`flex min-h-11 flex-1 cursor-pointer items-center justify-center rounded-xl border px-3 text-sm ${form.nulo === opcion.valor ? "border-primary bg-primary/5 font-semibold text-primary" : "border-border"}`}>
                    <input type="radio" className="sr-only" name="estado" checked={form.nulo === opcion.valor} onChange={() => setForm({ ...form, nulo: opcion.valor })} />
                    {opcion.texto}
                  </label>
                ))}
              </div>
            </fieldset>
          ) : null}
        </form>
      </AppDialog>

      <AppDialog
        open={cancelTarget !== null}
        onClose={() => { if (!saving) setCancelTarget(null); }}
        closeDisabled={saving}
        tone="danger"
        title="Anular registro"
        description={cancelTarget ? `${cancelTarget.descripcion} quedará marcado como anulado (nulo = 1).` : undefined}
        footer={
          <>
            <button type="button" className={secondaryButton} onClick={() => setCancelTarget(null)} disabled={saving}>Volver</button>
            <button type="button" className={primaryButton} onClick={() => void anular()} disabled={saving}>
              {saving ? "Anulando…" : "Anular"}
            </button>
          </>
        }
      >
        <ErrorBox message={formError} />
        <p className="text-sm text-muted-foreground">Podrás reactivarlo luego desde la edición del registro.</p>
      </AppDialog>
    </section>
  );
}

function CampoInput({ campo, valor, opcionesReferencia, onChange }: {
  campo: CampoDefinicion;
  valor: string;
  opcionesReferencia: Opcion[];
  onChange: (valor: string) => void;
}) {
  if (campo.referencia) {
    const opciones = opcionesReferencia.map((opcion) => ({ value: opcion.valor, text: opcion.texto }));
    if (valor && !opciones.some((opcion) => opcion.value === valor)) opciones.unshift({ value: valor, text: valor });
    return (
      <Field label={campo.etiqueta} hint={campo.ayuda}>
        <SearchableSelect
          label={campo.etiqueta}
          value={valor}
          options={campo.requerido ? opciones : [{ value: "", text: "(Ninguno)" }, ...opciones]}
          placeholder={`Selecciona ${campo.etiqueta.toLowerCase()}`}
          searchOptions={async (search, signal) =>
            (await listarOpciones(campo.referencia!, search, signal)).map((opcion) => ({ value: opcion.valor, text: opcion.texto }))
          }
          onChange={onChange}
        />
      </Field>
    );
  }
  if (campo.opciones) {
    return (
      <fieldset className="grid gap-2">
        <legend className="text-sm font-medium text-foreground">{campo.etiqueta}</legend>
        <div className="flex flex-wrap gap-2">
          {campo.opciones.map((opcion) => (
            <label key={opcion.valor} className={`flex min-h-11 min-w-11 cursor-pointer items-center justify-center rounded-xl border px-3 text-sm ${valor === String(opcion.valor) ? "border-primary bg-primary/5 font-semibold text-primary" : "border-border"}`}>
              <input type="radio" className="sr-only" name={campo.nombre} checked={valor === String(opcion.valor)} onChange={() => onChange(String(opcion.valor))} />
              {opcion.texto}
            </label>
          ))}
        </div>
        {campo.ayuda ? <span className="text-xs text-muted-foreground">{campo.ayuda}</span> : null}
      </fieldset>
    );
  }
  return (
    <Field label={campo.etiqueta} hint={campo.ayuda}>
      <input
        className={inputClass}
        inputMode={campo.tipo === "texto" ? undefined : "numeric"}
        type={campo.tipo === "texto" ? "text" : "number"}
        min={campo.minimo}
        max={campo.maximo}
        maxLength={campo.longitud}
        required={campo.requerido}
        value={valor}
        onChange={(event) => onChange(event.target.value)}
      />
    </Field>
  );
}
