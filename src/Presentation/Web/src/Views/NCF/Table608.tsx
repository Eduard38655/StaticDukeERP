import Pagination from "@/Views/clientes/Pagination";
import { useNCFStore } from "@/store/useNCFStore";
import { useEffect, useState, type ReactNode } from "react";
import { FiXCircle } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfPanel } from "./NcfPanel";
import { formatDate } from "./ncfFormat";

interface Table608Props {
  period: string;
  toolbar?: ReactNode;
}

function Table608({ period, toolbar }: Table608Props) {
  const [page, setPage] = useState(1);
  const storedRecords = useNCFStore((state) => state.NCF608datos);
  const totalItems = useNCFStore((state) => state.totalItems608);
  const totalPages = useNCFStore((state) => state.totalPages608);
  const loading = useNCFStore((state) => state.loading608);
  const error = useNCFStore((state) => state.error608);
  const loadReport = useNCFStore((state) => state.CargarNCF608);
  const validPeriod = /^\d{4}-\d{2}$/.test(period);
  const records = validPeriod ? storedRecords : [];

  useEffect(() => {
    if (validPeriod) {
      void loadReport(period, page, 10);
    }
  }, [loadReport, page, period, validPeriod]);

  return (
    <NcfPanel
      id="ncf-608-title"
      title="Reporte 608 · Comprobantes anulados"
      description="NCF anulados en el período fiscal y su motivo."
      icon={FiXCircle}
      toolbar={toolbar}
      busy={loading}
      footer={
        <Pagination
          page={page}
          totalPages={Math.max(totalPages, 1)}
          totalItems={validPeriod ? totalItems : 0}
          currentItems={records.length}
          cargando={loading}
          onPageChange={setPage}
        />
      }
    >
      <NcfError message={error} />
      <div className="overflow-x-auto">
        <table className="min-w-[900px] text-[13px]">
          <thead>
            <tr>
              <th scope="col">Registro</th>
              <th scope="col">Fecha factura</th>
              <th scope="col">NCF</th>
              <th scope="col">No. factura</th>
              <th scope="col">Tipo de anulación</th>
              <th scope="col">Nombre NCF</th>
              <th scope="col">Motivo</th>
              <th scope="col">Fecha anulación</th>
            </tr>
          </thead>
          <tbody>
            {records.map(({ encabezado, detalle }) => (
              <tr key={`${detalle.numreg}-${detalle.ordreg}`}>
                <td className="font-mono text-xs font-semibold text-primary">{encabezado.numreg}</td>
                <td>{formatDate(detalle.fecfac)}</td>
                <td className="font-mono text-xs">{detalle.ncfreg}</td>
                <td>{detalle.numfac}</td>
                <td>
                  {detalle.codTip ? <span className="badge badge-neutral">{detalle.codTip}</span> : "—"}
                </td>
                <td>{detalle.nomNcf}</td>
                <td>{detalle.notcan}</td>
                <td>{formatDate(detalle.feccan)}</td>
              </tr>
            ))}
            {records.length === 0 ? (
              <NcfEmptyRow
                colSpan={8}
                loading={loading}
                message={validPeriod ? "No hay registros 608 para este período." : "Selecciona un período fiscal."}
              />
            ) : null}
          </tbody>
        </table>
      </div>
    </NcfPanel>
  );
}

export default Table608;
