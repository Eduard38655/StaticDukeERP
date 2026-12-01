import Pagination from "@/Views/clientes/Pagination";
import { useNCFStore } from "@/store/useNCFStore";
import { useEffect, useState, type ReactNode } from "react";
import { FiTrendingUp } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfPanel } from "./NcfPanel";
import { formatDate, money } from "./ncfFormat";

interface Table607Props {
  period: string;
  toolbar?: ReactNode;
}

function Table607({ period, toolbar }: Table607Props) {
  const [page, setPage] = useState(1);
  const storedRecords = useNCFStore((state) => state.NCF607datos);
  const totalItems = useNCFStore((state) => state.totalItems607);
  const totalPages = useNCFStore((state) => state.totalPages607);
  const loading = useNCFStore((state) => state.loading607);
  const error = useNCFStore((state) => state.error607);
  const loadReport = useNCFStore((state) => state.CargarNCF607);
  const validPeriod = /^\d{4}-\d{2}$/.test(period);
  const records = validPeriod ? storedRecords : [];

  useEffect(() => {
    if (validPeriod) {
      void loadReport(period, page, 10);
    }
  }, [loadReport, page, period, validPeriod]);

  return (
    <NcfPanel
      id="ncf-607-title"
      title="Reporte 607 · Ventas de bienes y servicios"
      description="Comprobantes emitidos a clientes en el período fiscal."
      icon={FiTrendingUp}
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
        <table className="min-w-[1100px] text-[13px]">
          <thead>
            <tr>
              <th scope="col">Registro</th>
              <th scope="col">Fecha factura</th>
              <th scope="col">RNC cliente</th>
              <th scope="col">Cliente</th>
              <th scope="col">NCF</th>
              <th scope="col">NCF modificado</th>
              <th scope="col" className="num">Monto</th>
              <th scope="col" className="num">ITBIS</th>
              <th scope="col" className="num">ITBIS retenido</th>
              <th scope="col" className="num">Retención renta</th>
            </tr>
          </thead>
          <tbody>
            {records.map(({ encabezado, detalle }) => (
              <tr key={`${detalle.numreg}-${detalle.ordreg}`}>
                <td className="font-mono text-xs font-semibold text-primary">{encabezado.numreg}</td>
                <td>{formatDate(detalle.fecfac)}</td>
                <td className="font-mono text-xs">{detalle.rncCli}</td>
                <td>{detalle.nomCli}</td>
                <td className="font-mono text-xs">{detalle.ncfreg}</td>
                <td className="font-mono text-xs">{detalle.ncfmod}</td>
                <td className="num">{money.format(detalle.monfac)}</td>
                <td className="num">{money.format(detalle.monitb)}</td>
                <td className="num">{money.format(detalle.itbisRetenido ?? 0)}</td>
                <td className="num">{money.format(detalle.retencionRenta ?? 0)}</td>
              </tr>
            ))}
            {records.length === 0 ? (
              <NcfEmptyRow
                colSpan={10}
                loading={loading}
                message={validPeriod ? "No hay registros 607 para este período." : "Selecciona un período fiscal."}
              />
            ) : null}
          </tbody>
        </table>
      </div>
    </NcfPanel>
  );
}

export default Table607;
