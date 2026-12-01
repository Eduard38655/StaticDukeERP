import Pagination from "@/Views/clientes/Pagination";
import { useNCFStore } from "@/store/useNCFStore";
import { useEffect, useState, type FormEvent } from "react";
import { FiSearch, FiSend } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfNote, NcfPanel } from "./NcfPanel";
import { currentPeriod, formatDate, money } from "./ncfFormat";

function EnvioDeCompras() {
  const [period, setPeriod] = useState(currentPeriod);
  const [queryPeriod, setQueryPeriod] = useState(currentPeriod);
  const [page, setPage] = useState(1);
  const records = useNCFStore((state) => state.NCF606datos);
  const totalItems = useNCFStore((state) => state.totalItems606);
  const totalPages = useNCFStore((state) => state.totalPages606);
  const loading = useNCFStore((state) => state.loading606);
  const error = useNCFStore((state) => state.error606);
  const loadReport = useNCFStore((state) => state.CargarNCF606);

  useEffect(() => {
    void loadReport(queryPeriod.replace("-", ""), page, 25);
  }, [loadReport, page, queryPeriod]);

  const submitQuery = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (/^\d{4}-\d{2}$/.test(period)) {
      setQueryPeriod(period);
      setPage(1);
    }
  };

  return (
    <NcfPanel
      id="ncf-envio-compras-title"
      title="Envío de compras · 606"
      description="Facturas y notas de crédito de suplidores disponibles para el período indicado."
      icon={FiSend}
      busy={loading}
      toolbar={
        <form className="flex flex-wrap items-end gap-3" onSubmit={submitQuery}>
          <label className="field w-44">
            <span className="field-label">Período fiscal</span>
            <input
              type="month"
              value={period}
              onChange={(event) => setPeriod(event.target.value)}
              required
            />
          </label>
          <button type="submit" className="btn btn-primary" disabled={loading || !period}>
            <FiSearch aria-hidden="true" />
            {loading ? "Consultando…" : "Consultar compras"}
          </button>
        </form>
      }
      footer={
        <Pagination
          page={page}
          totalPages={Math.max(totalPages, 1)}
          totalItems={totalItems}
          currentItems={records.length}
          cargando={loading}
          onPageChange={setPage}
        />
      }
    >
      <NcfNote>
        El envío a DGII todavía no está habilitado: no existe una ruta verificada para
        transmitir o generar la declaración, así que esta pantalla solo consulta los registros.
      </NcfNote>
      <NcfError message={error} />
      <div className="overflow-x-auto">
        <table className="min-w-[1050px] text-[13px]">
          <thead>
            <tr>
              <th scope="col">Registro</th>
              <th scope="col">Fecha</th>
              <th scope="col">RNC suplidor</th>
              <th scope="col">Suplidor</th>
              <th scope="col">NCF</th>
              <th scope="col">Documento</th>
              <th scope="col" className="num">ITBIS</th>
              <th scope="col" className="num">ITBIS retenido</th>
              <th scope="col" className="num">ISR retenido</th>
              <th scope="col" className="num">Monto</th>
            </tr>
          </thead>
          <tbody>
            {records.map(({ encabezado, detalle }) => (
              <tr key={`${detalle.numreg}-${detalle.ordreg}`}>
                <td className="font-mono text-xs font-semibold text-primary">{encabezado.numreg}</td>
                <td>{formatDate(detalle.fecfac)}</td>
                <td className="font-mono text-xs">{detalle.rncSup}</td>
                <td>{detalle.nomSup}</td>
                <td className="font-mono text-xs">{detalle.ncfreg ?? detalle.commod}</td>
                <td>{detalle.numdoc}</td>
                <td className="num">{money.format(detalle.monitb)}</td>
                <td className="num">{money.format(detalle.itbret)}</td>
                <td className="num">{money.format(detalle.isrret ?? detalle.monisrper ?? 0)}</td>
                <td className="num font-semibold">{money.format(detalle.monfac)}</td>
              </tr>
            ))}
            {records.length === 0 ? (
              <NcfEmptyRow colSpan={10} loading={loading} message={`No hay datos 606 para ${queryPeriod}.`} />
            ) : null}
          </tbody>
        </table>
      </div>
    </NcfPanel>
  );
}

export default EnvioDeCompras;
