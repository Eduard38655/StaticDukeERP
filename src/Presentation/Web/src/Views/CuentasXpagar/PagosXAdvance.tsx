import { AppDialog } from "@/components/ui/AppDialog";
import { FiFileText } from "react-icons/fi";
import { CxpLedgerPanel } from "./CxpLedgerPanel";

import {
  getCxpPagoAdelantadoDetalles,
  getCxpPagosAdelantados,
  type PagoCxpAdelantado,
  type PagoCxpAdelantadoDetalle,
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

function PagosXAdvance() {
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [pagos, setPagos] = useState<PagoCxpAdelantado[]>([]);
  const [totalPages, setTotalPages] = useState(0);
  const [totalItems, setTotalItems] = useState(0);
  const [selected, setSelected] = useState<PagoCxpAdelantado | null>(null);
  const [detalles, setDetalles] = useState<PagoCxpAdelantadoDetalle[]>([]);
  const [loading, setLoading] = useState(false);
  const [loadingDetails, setLoadingDetails] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [detailError, setDetailError] = useState<string | null>(null);
  const detailRequest = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    void getCxpPagosAdelantados(search, page, 10, controller.signal)
      .then((result) => {
        setPagos(result.items);
        setTotalPages(result.totalPages);
        setTotalItems(result.totalItems);
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setError(reason instanceof Error ? reason.message : "No se pudieron cargar los pagos adelantados.");
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [search, page]);

  useEffect(() => () => detailRequest.current?.abort(), []);

  const mostrarDetalle = async (pago: PagoCxpAdelantado) => {
    detailRequest.current?.abort();
    const controller = new AbortController();
    detailRequest.current = controller;
    setSelected(pago);
    setDetalles([]);
    setDetailError(null);
    setLoadingDetails(true);
    try {
      setDetalles(await getCxpPagoAdelantadoDetalles(pago.numpag, controller.signal));
    } catch (reason) {
      if (!controller.signal.aborted) {
        setDetailError(reason instanceof Error ? reason.message : "No se pudo cargar el detalle del pago.");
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
        title="Pagos adelantados"
        description="Consulta los depósitos a suplidores y sus aplicaciones."
        search={search}
        onSearch={(value) => { setSearch(value); setPage(1); }}
        placeholder="Registro, referencia o suplidor"
        page={page}
        onPageChange={setPage}
        totalPages={totalPages}
        totalItems={totalItems}
        currentItems={pagos.length}
        loading={loading}
      >
        <table>
          <thead><tr><th>Registro</th><th>Fecha</th><th>Suplidor</th><th>Referencia</th><th>Moneda</th><th>Pago original</th><th>Aplicado</th><th>Depósito registrado</th><th>Balance suplidor</th><th>Documentos</th><th>Estado (código)</th><th>Detalle</th></tr></thead>
          <tbody>
            {error ? (
              <tr><td colSpan={12} role="alert">{error}</td></tr>
            ) : loading ? (
              <tr><td colSpan={12}>Cargando pagos adelantados…</td></tr>
            ) : pagos.length === 0 ? (
              <tr><td colSpan={12}>No hay pagos adelantados para mostrar.</td></tr>
            ) : pagos.map((pago) => (
              <tr key={pago.numpag}>
                <td className="font-mono text-xs font-semibold text-primary">{pago.numpag}</td>
                <td className="whitespace-nowrap text-muted-foreground">{formatFecha(pago.fecpag)}</td>
                <td>{pago.nomsuplidor?.trim() || `Suplidor ${pago.codsup}`}</td>
                <td>{pago.refpag?.trim() || "—"}</td>
                <td>{pago.moneda}</td>
                <td className="num whitespace-nowrap">{formatMonto(pago.totpag)}</td>
                <td className="num whitespace-nowrap">{formatMonto(pago.totalAplicado)}</td>
                <td className="num whitespace-nowrap">{formatMonto(pago.totdep)}</td>
                <td className="num whitespace-nowrap">{formatMonto(pago.balsup)}</td>
                <td>{pago.cantidadDocs ?? 0}</td>
                <td><span className={`badge ${pago.nulo === 0 ? "badge-success" : "badge-neutral"}`}>{pago.nulo === 0 ? "0 (activo)" : pago.nulo}</span></td>
                <td><button className="btn btn-secondary btn-sm whitespace-nowrap" type="button" onClick={() => void mostrarDetalle(pago)}>Ver detalle</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </CxpLedgerPanel>
      {selected && (
        <AppDialog open size="xl" icon={<FiFileText />} title={`Aplicaciones del pago ${selected.numpag}`} description="Facturas y anticipos relacionados con el pago adelantado." onClose={cerrarDetalle}>
          <div className="overflow-x-auto text-sm [&_table]:min-w-[640px]">
          {detailError && <p role="alert" className="mb-3 text-sm text-destructive">{detailError}</p>}
          <table>
            <thead><tr><th>Factura relacionada</th><th>Anticipo relacionado</th><th>Aplicado</th><th>Descuento</th><th>Cargo</th><th>Balance</th><th>Ret. ITBIS</th><th>Ret. ISR</th></tr></thead>
            <tbody>
              {loadingDetails ? (
                <tr><td colSpan={8}>Cargando aplicaciones…</td></tr>
              ) : detalles.length === 0 ? (
                <tr><td colSpan={8}>Este pago no tiene aplicaciones registradas.</td></tr>
              ) : detalles.map((detalle, index) => (
                <tr key={`${detalle.numpag}-${detalle.numreg}-${detalle.numpagade}-${index}`}>
                  <td>{detalle.numreg}</td>
                  <td>{detalle.numpagade}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monpag)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.mondes)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.moncar)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.balreg)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monretitb)}</td>
                  <td className="num whitespace-nowrap">{formatMonto(detalle.monretisr)}</td>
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

export default PagosXAdvance;
