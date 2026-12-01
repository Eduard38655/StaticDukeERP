import { useMemo, useRef, useState } from "react";
import { FiDownload, FiPrinter, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { hasAccess } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import { obtenerReporte, type FiltroReporte, type ReporteTabular } from "./cxpBancosApi";
import { celdaReporte, dinero, hoyIso, reporteCsv, valorPie } from "./cxpBancosRules";
import { errorFiltroReporte, filtroParaEnviar, modoActual, reportes, type GrupoReportes } from "./reportesDefiniciones";
import { Aviso, Campo, SuplidorSelect, mensajeError, useCxpContexto } from "./components/Comunes";

const inicioMes = () => `${hoyIso().slice(0, 8)}01`;

const encabezados: Record<GrupoReportes, { contexto: string; titulo: string }> = {
  cxp: { contexto: "Cuentas por pagar · Reportes", titulo: "Reportes de cuentas por pagar" },
  bancos: { contexto: "Bancos · Reportes", titulo: "Reportes de bancos" },
  caja: { contexto: "Caja chica · Reportes", titulo: "Reportes de caja chica" },
};

type Pie = ReporteTabular["pie"];

function LineasPie({ pie }: { pie: Pie }) {
  if (pie.length === 0) return null;
  return (
    <dl className="ml-auto grid max-w-md grid-cols-[1fr_auto] gap-x-4 gap-y-0.5 text-sm">
      {pie.map((linea) => (
        <div key={linea.etiqueta} className="contents">
          <dt className="text-muted-foreground">{linea.etiqueta}</dt>
          <dd className="text-right font-medium tabular-nums">{valorPie(linea)}</dd>
        </div>
      ))}
    </dl>
  );
}

function TablaGrupo({ reporte, grupo }: { reporte: ReporteTabular; grupo: ReporteTabular["grupos"][number] }) {
  return (
    <div className="break-inside-avoid space-y-1">
      {(grupo.titulo || grupo.subtitulo) && (
        <div className="flex flex-wrap items-baseline justify-between gap-2 border-b border-border pb-1">
          <h3 className="font-semibold">{grupo.titulo}</h3>
          <span className="text-xs text-muted-foreground">{grupo.subtitulo}</span>
        </div>
      )}
      <div className="overflow-x-auto">
        <table className="w-full min-w-[40rem] text-xs sm:text-sm">
          <thead>
            <tr className="text-left text-muted-foreground">
              {reporte.columnas.map((c) => (
                <th key={c.clave} className={`p-1.5 ${c.tipo === "moneda" || c.tipo === "entero" ? "text-right" : ""}`}>{c.titulo}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {grupo.filas.map((fila, indice) => (
              <tr key={indice} className={`border-t border-border/60 ${fila._nulo === true ? "text-muted-foreground line-through" : ""}`}>
                {reporte.columnas.map((c) => (
                  <td key={c.clave} className={`p-1.5 ${c.tipo === "moneda" || c.tipo === "entero" ? "text-right tabular-nums" : ""}`}>{celdaReporte(fila[c.clave], c.tipo)}</td>
                ))}
              </tr>
            ))}
          </tbody>
          {Object.keys(grupo.totales).length > 0 && grupo.filas.length > 0 && (
            <tfoot>
              <tr className="border-t border-border font-semibold">
                {reporte.columnas.map((c, i) => (
                  <td key={c.clave} className={`p-1.5 ${c.total ? "text-right tabular-nums" : ""}`}>
                    {c.total ? dinero.format(grupo.totales[c.clave] ?? 0) : i === 0 ? `Totales (${grupo.conteo})` : ""}
                  </td>
                ))}
              </tr>
            </tfoot>
          )}
        </table>
      </div>
      <LineasPie pie={grupo.pie} />
    </div>
  );
}

/** Reportes de Cuentas por pagar, Bancos y Caja chica con vista imprimible y exportación CSV (diseños de los FRX legacy). */
export default function ReportesCxpBancosPage({ grupo }: { grupo: GrupoReportes }) {
  const sesion = useAppStore((state) => state.sesion);
  const { contexto } = useCxpContexto();
  const disponibles = reportes.filter((r) => r.grupo === grupo && [r.codigo, ...(r.alternativos ?? [])].some((codigo) => hasAccess(sesion, codigo)));
  const [id, setId] = useState(disponibles[0]?.id ?? "");
  const definicion = disponibles.find((r) => r.id === id) ?? disponibles[0];
  const [filtro, setFiltro] = useState<FiltroReporte>({ desde: inicioMes(), hasta: hoyIso(), incluirNulos: true });
  const [desdeOpcional, setDesdeOpcional] = useState("");
  const [nombreSuplidor, setNombreSuplidor] = useState("");
  const [reporte, setReporte] = useState<ReporteTabular | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const solicitud = useRef<AbortController | null>(null);
  const cuentas = useMemo(() => contexto?.cuentasBanco.map((c) => ({ value: String(c.codigo), text: `${c.numero} · ${c.banco}` })) ?? [], [contexto]);
  const modo = definicion ? modoActual(definicion, filtro.modo) : undefined;

  const generar = async () => {
    if (!definicion || cargando) return;
    const invalido = errorFiltroReporte(definicion, filtro);
    if (invalido) return setError(invalido);
    solicitud.current?.abort();
    const controlador = new AbortController();
    solicitud.current = controlador;
    setCargando(true);
    setError(null);
    try {
      setReporte(await obtenerReporte(definicion.ruta, filtroParaEnviar(definicion, filtro, desdeOpcional), controlador.signal));
    } catch (causa) {
      if (!controlador.signal.aborted) setError(mensajeError(causa, "No se pudo generar el reporte."));
    } finally {
      if (solicitud.current === controlador) setCargando(false);
    }
  };

  const exportar = () => {
    if (!reporte) return;
    const blob = new Blob([`﻿${reporteCsv(reporte)}`], { type: "text/csv;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const enlace = document.createElement("a");
    enlace.href = url;
    enlace.download = `${reporte.formato || reporte.codigo}-${definicion?.id ?? "reporte"}.csv`;
    enlace.click();
    URL.revokeObjectURL(url);
  };

  const encabezado = encabezados[grupo];
  return (
    <div className="space-y-4">
      <div className="print:hidden">
        <PageHeader id={`reportes-${grupo}`} context={encabezado.contexto} title={encabezado.titulo}
          description="Columnas, agrupaciones y totales de los reportes legacy. Los documentos nulos se muestran tachados y no suman." />
      </div>
      {disponibles.length === 0 ? <Aviso>No tiene permiso para ningún reporte de esta sección.</Aviso> : (
        <section className="space-y-3 rounded-2xl border border-border bg-card p-4 shadow-sm print:hidden">
          <div className="form-grid">
            <div className="span-2">
              <SearchableSelect label="Reporte" value={definicion?.id ?? ""} placeholder="Seleccione el reporte"
                options={disponibles.map((r) => ({ value: r.id, text: `${r.codigo} · ${r.titulo}` }))}
                onChange={(v) => { setId(String(v)); setReporte(null); setError(null); setFiltro((f) => ({ ...f, modo: undefined })); }} />
            </div>
            {definicion && definicion.modos.length > 1 && (
              <div className="span-2">
                <SearchableSelect label="Formato" value={modo?.valor ?? ""} placeholder="Formato"
                  options={definicion.modos.map((m) => ({ value: m.valor, text: `${m.texto} (${m.frx.join(", ")})` }))}
                  onChange={(v) => { setFiltro((f) => ({ ...f, modo: String(v) })); setReporte(null); }} />
              </div>
            )}
            {definicion?.rango === true && modo?.requiereNumero !== true && (
              <Campo label="Desde"><input type="date" value={filtro.desde ?? ""} onChange={(e) => setFiltro((f) => ({ ...f, desde: e.target.value }))} /></Campo>
            )}
            {definicion?.rango === "opcional" && (
              <Campo label="Desde (opcional)"><input type="date" value={desdeOpcional} onChange={(e) => setDesdeOpcional(e.target.value)} /></Campo>
            )}
            {definicion && !definicion.sinFecha && modo?.requiereNumero !== true && (
              <Campo label={definicion.rango === true ? "Hasta" : "Fecha de corte"}><input type="date" value={filtro.hasta ?? ""} onChange={(e) => setFiltro((f) => ({ ...f, hasta: e.target.value }))} /></Campo>
            )}
            {definicion?.numero && (
              <Campo label={definicion.numero.etiqueta}>
                <input type="text" inputMode="text" maxLength={10} value={filtro.numero ?? ""} onChange={(e) => setFiltro((f) => ({ ...f, numero: e.target.value }))}
                  onKeyDown={(e) => { if (e.key === "Enter") void generar(); }} />
              </Campo>
            )}
            {definicion?.suplidor && modo?.requiereNumero !== true && (
              <div className="span-2"><SuplidorSelect value={filtro.suplidor ?? 0} nombre={nombreSuplidor} onChange={(c, n) => { setFiltro((f) => ({ ...f, suplidor: c || undefined })); setNombreSuplidor(n); }} /></div>
            )}
            {definicion?.cuenta && (
              <div className="span-2">
                <SearchableSelect label="Cuenta bancaria" value={filtro.cuenta ? String(filtro.cuenta) : ""} placeholder="Todas las cuentas"
                  options={cuentas} onChange={(v) => setFiltro((f) => ({ ...f, cuenta: Number(v) || undefined }))} />
              </div>
            )}
            {definicion?.tipoNota && (
              <div>
                <SearchableSelect label="Tipo de nota" value={filtro.tipo ? String(filtro.tipo) : ""} placeholder="Débito y crédito"
                  options={[{ value: "1", text: "Notas de débito" }, { value: "2", text: "Notas de crédito" }]} onChange={(v) => setFiltro((f) => ({ ...f, tipo: Number(v) || undefined }))} />
              </div>
            )}
            {definicion?.orden && (
              <div>
                <SearchableSelect label="Orden" value={filtro.orden ?? "codigo"} placeholder="Orden"
                  options={[{ value: "codigo", text: "Por código" }, { value: "nombre", text: "Por nombre" }]} onChange={(v) => setFiltro((f) => ({ ...f, orden: String(v) }))} />
              </div>
            )}
            <label className="flex min-h-11 items-center gap-2 text-sm">
              <input type="checkbox" checked={filtro.incluirNulos ?? true} onChange={(e) => setFiltro((f) => ({ ...f, incluirNulos: e.target.checked }))} />Incluir nulos
            </label>
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="button" className="btn btn-primary" onClick={() => void generar()} disabled={cargando}><FiSearch aria-hidden="true" />{cargando ? "Generando…" : "Generar"}</button>
            <button type="button" className="btn btn-secondary" onClick={() => window.print()} disabled={!reporte}><FiPrinter aria-hidden="true" />Imprimir</button>
            <button type="button" className="btn btn-secondary" onClick={exportar} disabled={!reporte}><FiDownload aria-hidden="true" />Exportar CSV</button>
          </div>
          {error && <Aviso>{error}</Aviso>}
        </section>
      )}
      {reporte && (
        <article className="space-y-4 rounded-2xl border border-border bg-card p-4 shadow-sm print:border-0 print:shadow-none">
          <header className="text-center">
            <h2 className="text-lg font-semibold uppercase">{reporte.titulo}</h2>
            <p className="text-sm text-muted-foreground">{reporte.subtitulo}</p>
            {reporte.formato && <p className="text-xs text-muted-foreground">Formato legacy: {reporte.formato}</p>}
          </header>
          {reporte.grupos.length === 0 || reporte.grupos.every((g) => g.filas.length === 0) ? (
            <p className="text-center text-sm text-muted-foreground">Sin datos para los filtros indicados.</p>
          ) : (
            reporte.grupos.map((g, i) => <TablaGrupo key={i} reporte={reporte} grupo={g} />)
          )}
          {reporte.grupos.length > 1 && Object.keys(reporte.totales).length > 0 && (
            <p className="text-right text-sm font-semibold">
              Total general ({reporte.conteo}): {reporte.columnas.filter((c) => c.total).map((c) => `${c.titulo} ${dinero.format(reporte.totales[c.clave] ?? 0)}`).join(" · ")}
            </p>
          )}
          <LineasPie pie={reporte.pie} />
          {reporte.resumen.length > 0 && (
            <div className="space-y-1">
              <h3 className="font-semibold">{reporte.resumen[0].subtitulo}</h3>
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <tbody>
                    {reporte.resumen.map((r, i) => (
                      <tr key={i} className="border-t border-border/60">
                        <td className="p-1.5">{r.titulo}</td>
                        {reporte.columnas.filter((c) => c.total).map((c) => (
                          <td key={c.clave} className="p-1.5 text-right tabular-nums">{c.titulo}: {dinero.format(r.totales[c.clave] ?? 0)}</td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </article>
      )}
    </div>
  );
}
