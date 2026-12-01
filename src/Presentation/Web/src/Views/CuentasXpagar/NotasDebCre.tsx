import { AppDialog } from "@/components/ui/AppDialog";
import { FiFileText } from "react-icons/fi";
import { CxpLedgerPanel } from "./CxpLedgerPanel";
import {
    getCxpNotaDetalles,
    getCxpNotas,
    type NotaCxp,
    type NotaCxpDetalle,
} from "@/api/cxpFinanceApi";
import { useEffect, useRef, useState } from "react";

const formatMonto = (monto: number | null | undefined) =>
  new Intl.NumberFormat("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(monto ?? 0);

const formatFecha = (fecha: string) => {
  const fechaIso = /^(\d{4})-(\d{2})-(\d{2})/.exec(fecha);
  const valor = fechaIso
    ? new Date(Number(fechaIso[1]), Number(fechaIso[2]) - 1, Number(fechaIso[3]))
    : new Date(fecha);
  return Number.isNaN(valor.getTime()) ? "—" : valor.toLocaleDateString("es-DO");
};

function NotasDebCre() {
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [notas, setNotas] = useState<NotaCxp[]>([]);
  const [totalPages, setTotalPages] = useState(0);
  const [totalItems, setTotalItems] = useState(0);
  const [selected, setSelected] = useState<NotaCxp | null>(null);
  const [detalles, setDetalles] = useState<NotaCxpDetalle[]>([]);
  const [loading, setLoading] = useState(false);
  const [loadingDetails, setLoadingDetails] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [detailError, setDetailError] = useState<string | null>(null);
  const detailRequest = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    void getCxpNotas(search, page, 10, controller.signal)
      .then((result) => {
        setNotas(result.items);
        setTotalPages(result.totalPages);
        setTotalItems(result.totalItems);
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setError(reason instanceof Error ? reason.message : "No se pudieron cargar las notas.");
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [search, page]);

  useEffect(() => () => detailRequest.current?.abort(), []);

  const mostrarDetalle = async (nota: NotaCxp) => {
    detailRequest.current?.abort();
    const controller = new AbortController();
    detailRequest.current = controller;
    setSelected(nota);
    setDetalles([]);
    setDetailError(null);
    setLoadingDetails(true);
    try {
      setDetalles(await getCxpNotaDetalles(nota.numreg, controller.signal));
    } catch (reason) {
      if (!controller.signal.aborted) {
        setDetailError(reason instanceof Error ? reason.message : "No se pudo cargar el detalle de la nota.");
      }
    } finally {
      if (!controller.signal.aborted) setLoadingDetails(false);
    }
  };

  const cerrarDetalle = () => {
    detailRequest.current?.abort();
    detailRequest.current = null;
    setSelected(null);
    setDetalles([]);
    setLoadingDetails(false);
    setDetailError(null);
  };

  return (
    <>
      <CxpLedgerPanel
        title="Notas de crédito y débito"
        description="Consulta las notas registradas y sus documentos asociados."
        search={search}
        onSearch={(value) => { setSearch(value); setPage(1); }}
        placeholder="Registro, referencia, NCF o suplidor"
        page={page}
        onPageChange={setPage}
        totalPages={totalPages}
        totalItems={totalItems}
        currentItems={notas.length}
        loading={loading}
      >
        <table>
          <thead><tr><th>Registro</th><th>Fecha</th><th>Suplidor</th><th>Referencia</th><th>NCF</th><th>Concepto</th><th>Tipo (código)</th><th>Moneda</th><th>Importe</th><th>ITBIS</th><th>Estado (código)</th><th>Detalle</th></tr></thead>
          <tbody>
            {error ? (
              <tr><td colSpan={12} role="alert">{error}</td></tr>
            ) : loading ? (
              <tr><td colSpan={12}>Cargando notas…</td></tr>
            ) : notas.length === 0 ? (
              <tr><td colSpan={12}>No hay notas para mostrar.</td></tr>
            ) : notas.map((nota) => (
              <tr key={nota.numreg}>
                <td className="font-mono text-xs font-semibold text-primary">{nota.numreg}</td>
                <td className="whitespace-nowrap text-muted-foreground">{formatFecha(nota.fecreg)}</td>
                <td>{nota.nomsup?.trim() || `Suplidor ${nota.codsup}`}</td>
                <td>{nota.refreg?.trim() || "—"}</td>
                <td>{nota.ncf?.trim() || "—"}</td>
                <td>{nota.conreg?.trim() || "—"}</td>
                <td>{nota.tipreg}</td>
                <td>{nota.moneda ?? "—"}</td>
                <td className="num whitespace-nowrap">{formatMonto(nota.totreg)}</td>
                <td className="num whitespace-nowrap">{formatMonto(nota.totitb)}</td>
                <td><span className={`badge ${nota.nulo === 0 ? "badge-success" : "badge-neutral"}`}>{nota.nulo === 0 ? "0 (activa)" : nota.nulo}</span></td>
                <td><button className="btn btn-secondary btn-sm whitespace-nowrap" type="button" onClick={() => void mostrarDetalle(nota)}>Ver detalle</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </CxpLedgerPanel>
      {selected && (
        <AppDialog open size="xl" icon={<FiFileText />} title={`Detalle de nota ${selected.numreg}`} description="Documentos e importes relacionados con la nota." onClose={cerrarDetalle}>
          <div className="overflow-x-auto text-sm [&_table]:min-w-[640px]">
          {detailError && <p role="alert" className="mb-3 text-sm text-destructive">{detailError}</p>}
          <table>
            <thead><tr><th>Factura</th><th>Importe</th><th>ITBIS</th><th>Impuesto</th><th>Balance relacionado</th></tr></thead>
            <tbody>
              {loadingDetails ? (
                <tr><td colSpan={5}>Cargando detalle…</td></tr>
              ) : detalles.length === 0 ? (
                <tr><td colSpan={5}>Esta nota no tiene líneas de detalle.</td></tr>
              ) : detalles.map((detalle, index) => (
                <tr key={`${detalle.numreg}-${detalle.numfac}-${index}`}>
                  <td>{detalle.numfac}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monreg)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monitb)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monimp)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monbalreg)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          </div>
        </AppDialog>
      )}
    </>
  );
}

export default NotasDebCre;
