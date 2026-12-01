import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiEye, FiSearch } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import Pagination from "@/Views/clientes/Pagination";
import {
  actualizarPrecioProducto,
  aplicarCambioPrecio,
  listarDepartamentosPrecio,
  listarMarcasPrecio,
  listarPrecios,
  previsualizarCambioPrecio,
} from "./api";
import type { CambioPrecioSolicitud, Opcion, ProductoPrecio, ResumenCambioPrecio } from "./contracts";
import { mensajeError } from "./logic";
import { Card, Empty, ErrorBox, Field, Loading, SuccessBox, iconButton, inputClass, primaryButton, secondaryButton } from "./ui";

const PAGE_SIZE = 20;
const dinero = (valor: number) => valor.toLocaleString("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export default function CambioPrecioPage() {
  const puedeModificar = useAccess(704, "modify");
  const [departamentos, setDepartamentos] = useState<Opcion[]>([]);
  const [marcas, setMarcas] = useState<Opcion[]>([]);
  const [filtro, setFiltro] = useState({ departamento: "", marca: "", search: "" });
  const [activo, setActivo] = useState(filtro);
  const [page, setPage] = useState(1);
  const [productos, setProductos] = useState<ProductoPrecio[]>([]);
  const [total, setTotal] = useState({ items: 0, pages: 0 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [regla, setRegla] = useState({ contado: true, credito: true, especial: true, tipo: "porcentaje" as "porcentaje" | "monto", valor: "" });
  const [vistaPrevia, setVistaPrevia] = useState<{ clave: string; datos: ResumenCambioPrecio } | null>(null);
  const [confirmar, setConfirmar] = useState(false);
  const [editing, setEditing] = useState<ProductoPrecio | null>(null);
  const [precios, setPrecios] = useState({ precioContado: "", precioCredito: "", precioEspecial: "" });
  const [busy, setBusy] = useState(false);
  const [dialogError, setDialogError] = useState<string | null>(null);
  const busyRef = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([listarDepartamentosPrecio(controller.signal), listarMarcasPrecio(controller.signal)])
      .then(([deps, brands]) => { setDepartamentos(deps); setMarcas(brands); })
      .catch(() => undefined);
    return () => controller.abort();
  }, []);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      const pagina = await listarPrecios({
        departamento: activo.departamento ? Number(activo.departamento) : undefined,
        marca: activo.marca ? Number(activo.marca) : undefined,
        search: activo.search || undefined,
      }, page, PAGE_SIZE, signal);
      setProductos(pagina.items);
      setTotal({ items: pagina.totalItems, pages: pagina.totalPages });
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudieron cargar los precios."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [activo, page]);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const solicitud = useMemo<CambioPrecioSolicitud>(() => ({
    departamento: activo.departamento ? Number(activo.departamento) : null,
    marca: activo.marca ? Number(activo.marca) : null,
    search: activo.search || null,
    productos: null,
    contado: regla.contado,
    credito: regla.credito,
    especial: regla.especial,
    tipo: regla.tipo,
    valor: Number(regla.valor),
  }), [activo, regla]);

  // La vista previa solo vale para el filtro y la regla con que se calculó.
  const claveSolicitud = JSON.stringify(solicitud);
  const resumen = vistaPrevia?.clave === claveSolicitud ? vistaPrevia.datos : null;

  const ejecutar = async (accion: () => Promise<void>) => {
    if (busyRef.current) return;
    busyRef.current = true;
    setBusy(true);
    setDialogError(null);
    setError(null);
    try {
      await accion();
    } catch (cause) {
      setDialogError(mensajeError(cause, "La operación no se completó."));
    } finally {
      busyRef.current = false;
      setBusy(false);
    }
  };

  const filtrar = (event: FormEvent) => {
    event.preventDefault();
    setActivo({ ...filtro, search: filtro.search.trim() });
    setPage(1);
  };

  const previsualizar = () => ejecutar(async () => {
    setAviso(null);
    setVistaPrevia({ clave: claveSolicitud, datos: await previsualizarCambioPrecio(solicitud) });
  });

  const aplicar = () => ejecutar(async () => {
    const resultado = await aplicarCambioPrecio(solicitud);
    setConfirmar(false);
    setVistaPrevia(null);
    setAviso(`Se actualizaron ${resultado.total} producto(s).`);
    await cargar();
  });

  const guardarProducto = (event: FormEvent) => {
    event.preventDefault();
    if (!editing) return;
    const valores = { precioContado: Number(precios.precioContado), precioCredito: Number(precios.precioCredito), precioEspecial: Number(precios.precioEspecial) };
    if (Object.values(valores).some((valor) => !Number.isFinite(valor) || valor < 0)) {
      setDialogError("Los precios deben ser números mayores o iguales a cero.");
      return;
    }
    void ejecutar(async () => {
      await actualizarPrecioProducto(editing.codigo, valores);
      setEditing(null);
      setAviso(`Precios de ${editing.descripcion} actualizados.`);
      await cargar();
    });
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Cambio de precio">
      <PageHeader
        id="cambio-precio"
        context="Utilitarios · Programa 704"
        title="Cambio de precio"
        description="Actualiza precios de contado, crédito y especial en el producto y en su unidad base. Los márgenes no se recalculan."
      />
      <SuccessBox message={aviso} />
      <ErrorBox message={error} onRetry={() => void cargar()} />

      <Card className="p-4">
        <form className="grid gap-3 md:grid-cols-[1fr_1fr_1fr_auto] md:items-end" onSubmit={filtrar}>
          <Field label="Departamento">
            <SearchableSelect label="Departamento" value={filtro.departamento} placeholder="Todos"
              options={[{ value: "", text: "Todos" }, ...departamentos.map((item) => ({ value: item.valor, text: item.texto }))]}
              onChange={(value) => setFiltro({ ...filtro, departamento: value })} />
          </Field>
          <Field label="Marca">
            <SearchableSelect label="Marca" value={filtro.marca} placeholder="Todas"
              options={[{ value: "", text: "Todas" }, ...marcas.map((item) => ({ value: item.valor, text: item.texto }))]}
              onChange={(value) => setFiltro({ ...filtro, marca: value })} />
          </Field>
          <Field label="Producto">
            <input className={inputClass} value={filtro.search} onChange={(event) => setFiltro({ ...filtro, search: event.target.value })} placeholder="Descripción, referencia o código" />
          </Field>
          <button type="submit" className={secondaryButton}><FiSearch aria-hidden="true" /> Filtrar</button>
        </form>
      </Card>

      {puedeModificar ? (
        <Card className="space-y-3 p-4">
          <h2 className="text-sm font-semibold text-foreground">Cambio masivo sobre el filtro aplicado</h2>
          <div className="flex flex-wrap gap-2">
            {([["contado", "Contado"], ["credito", "Crédito"], ["especial", "Especial"]] as const).map(([clave, texto]) => (
              <label key={clave} className="flex min-h-11 items-center gap-2 rounded-xl border border-border px-3 text-sm">
                <input type="checkbox" className="size-4" checked={regla[clave]} onChange={(event) => setRegla({ ...regla, [clave]: event.target.checked })} />
                {texto}
              </label>
            ))}
          </div>
          <div className="grid gap-3 sm:grid-cols-[auto_1fr_auto] sm:items-end">
            <fieldset className="flex gap-2">
              <legend className="sr-only">Tipo de ajuste</legend>
              {([["porcentaje", "%"], ["monto", "RD$"]] as const).map(([valor, texto]) => (
                <label key={valor} className={`flex min-h-11 min-w-14 cursor-pointer items-center justify-center rounded-xl border px-3 text-sm ${regla.tipo === valor ? "border-primary bg-primary/5 font-semibold text-primary" : "border-border"}`}>
                  <input type="radio" className="sr-only" checked={regla.tipo === valor} onChange={() => setRegla({ ...regla, tipo: valor })} />
                  {texto}
                </label>
              ))}
            </fieldset>
            <Field label={regla.tipo === "porcentaje" ? "Porcentaje (negativo para rebajar)" : "Monto a sumar (negativo para rebajar)"}>
              <input className={inputClass} type="number" inputMode="decimal" step="0.01" value={regla.valor} onChange={(event) => setRegla({ ...regla, valor: event.target.value })} />
            </Field>
            <button type="button" className={secondaryButton} disabled={busy || !regla.valor} onClick={() => void previsualizar()}>
              <FiEye aria-hidden="true" /> Vista previa
            </button>
          </div>
          {!editing && !confirmar ? <ErrorBox message={dialogError} /> : null}
          {resumen ? (
            <div className="space-y-3 rounded-xl border border-border p-3">
              <p className="text-sm">
                <strong>{resumen.total}</strong> producto(s) cambiarán.{" "}
                {resumen.bajoCosto ? <span className="font-semibold text-amber-700">{resumen.bajoCosto} quedarían por debajo del costo.</span> : null}
              </p>
              <div className="max-h-72 overflow-auto">
                <table className="w-full text-left text-xs">
                  <thead className="sticky top-0 bg-card text-muted-foreground">
                    <tr><th className="py-2 pr-2">Producto</th><th className="py-2 pr-2 text-right">Contado</th><th className="py-2 pr-2 text-right">Crédito</th><th className="py-2 text-right">Especial</th></tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {resumen.muestra.map((item) => (
                      <tr key={item.codigo} className={item.bajoCosto ? "bg-amber-50" : undefined}>
                        <td className="py-2 pr-2">{item.descripcion}</td>
                        <td className="py-2 pr-2 text-right">{dinero(item.anterior.precioContado)} → <strong>{dinero(item.nuevo.precioContado)}</strong></td>
                        <td className="py-2 pr-2 text-right">{dinero(item.anterior.precioCredito)} → <strong>{dinero(item.nuevo.precioCredito)}</strong></td>
                        <td className="py-2 text-right">{dinero(item.anterior.precioEspecial)} → <strong>{dinero(item.nuevo.precioEspecial)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              {resumen.total > resumen.muestra.length ? <p className="text-xs text-muted-foreground">Se muestran los primeros {resumen.muestra.length}.</p> : null}
              <button type="button" className={primaryButton} disabled={busy} onClick={() => { setDialogError(null); setConfirmar(true); }}>Aplicar cambio</button>
            </div>
          ) : null}
        </Card>
      ) : null}

      <Card>
        {loading ? (
          <Loading />
        ) : productos.length === 0 ? (
          <Empty text="No hay productos activos con ese filtro." />
        ) : (
          <ul className="divide-y divide-border">
            {productos.map((producto) => (
              <li key={producto.codigo} className="flex flex-col gap-2 px-4 py-3 sm:flex-row sm:items-center sm:justify-between">
                <div className="min-w-0 text-sm">
                  <p className="font-medium text-foreground">{producto.descripcion}</p>
                  <p className="text-xs text-muted-foreground">
                    #{producto.codigo}{producto.referencia ? ` · ${producto.referencia}` : ""} · {producto.departamentoDescripcion ?? "—"} · {producto.marcaDescripcion ?? "—"}
                  </p>
                </div>
                <div className="flex items-center gap-3 text-xs">
                  <span>Costo <strong>{dinero(producto.costo)}</strong></span>
                  <span>Contado <strong>{dinero(producto.precioContado)}</strong></span>
                  <span>Crédito <strong>{dinero(producto.precioCredito)}</strong></span>
                  <span>Especial <strong>{dinero(producto.precioEspecial)}</strong></span>
                  {puedeModificar ? (
                    <button type="button" className={iconButton} aria-label={`Editar precios de ${producto.descripcion}`} onClick={() => {
                      setDialogError(null);
                      setEditing(producto);
                      setPrecios({ precioContado: String(producto.precioContado), precioCredito: String(producto.precioCredito), precioEspecial: String(producto.precioEspecial) });
                    }}>
                      <FiEdit2 aria-hidden="true" />
                    </button>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        )}
        <Pagination page={page} totalPages={total.pages || 1} totalItems={total.items} currentItems={productos.length} cargando={loading} onPageChange={setPage} countLabel="productos" />
      </Card>

      <AppDialog
        open={confirmar}
        onClose={() => { if (!busy) setConfirmar(false); }}
        closeDisabled={busy}
        tone="warning"
        title="Confirmar cambio de precio"
        description={resumen ? `Se actualizarán ${resumen.total} producto(s).` : undefined}
        footer={
          <>
            <button type="button" className={secondaryButton} disabled={busy} onClick={() => setConfirmar(false)}>Volver</button>
            <button type="button" className={primaryButton} disabled={busy} onClick={() => void aplicar()}>{busy ? "Aplicando…" : "Aplicar"}</button>
          </>
        }
      >
        <ErrorBox message={dialogError} />
        <p className="text-sm text-muted-foreground">Si otro usuario cambió algún precio de la selección, no se aplicará nada y deberás recalcular.</p>
      </AppDialog>

      <AppDialog
        open={editing !== null}
        onClose={() => { if (!busy) setEditing(null); }}
        closeDisabled={busy}
        title={editing ? `Precios · ${editing.descripcion}` : ""}
        description={editing ? `Costo ${dinero(editing.costo)}` : undefined}
        footer={
          <>
            <button type="button" className={secondaryButton} disabled={busy} onClick={() => setEditing(null)}>Cancelar</button>
            <button type="submit" form="form-precio" className={primaryButton} disabled={busy}>{busy ? "Guardando…" : "Guardar"}</button>
          </>
        }
      >
        <form id="form-precio" className="grid gap-3 sm:grid-cols-3" onSubmit={guardarProducto}>
          <div className="sm:col-span-3"><ErrorBox message={dialogError} /></div>
          {([["precioContado", "Contado"], ["precioCredito", "Crédito"], ["precioEspecial", "Especial"]] as const).map(([clave, texto]) => (
            <Field key={clave} label={texto}>
              <input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" required value={precios[clave]} onChange={(event) => setPrecios({ ...precios, [clave]: event.target.value })} />
            </Field>
          ))}
        </form>
      </AppDialog>
    </section>
  );
}
