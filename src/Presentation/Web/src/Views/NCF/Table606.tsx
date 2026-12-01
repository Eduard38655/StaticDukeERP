import Pagination from "@/Views/clientes/Pagination";
import { useNCFStore } from "@/store/useNCFStore";
import { useEffect, useState, type ReactNode } from "react";
import { FiShoppingCart } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfPanel } from "./NcfPanel";
import { formatDate, money } from "./ncfFormat";

interface Table606Props {
  period: string;
  toolbar?: ReactNode;
}

function Table606({ period, toolbar }: Table606Props) {
  const [page, setPage] = useState(1);
  const storedRecords = useNCFStore((state) => state.NCF606datos);
  const totalItems = useNCFStore((state) => state.totalItems606);
  const totalPages = useNCFStore((state) => state.totalPages606);
  const loading = useNCFStore((state) => state.loading606);
  const error = useNCFStore((state) => state.error606);
  const loadReport = useNCFStore((state) => state.CargarNCF606);
  const reportPeriod = period.replace("-", "");
  const validPeriod = /^\d{6}$/.test(reportPeriod);
  const records = validPeriod ? storedRecords : [];

  useEffect(() => {
    if (validPeriod) {
      void loadReport(reportPeriod, page, 10);
    }
  }, [loadReport, page, reportPeriod, validPeriod]);

  return (
    <NcfPanel
      id="ncf-606-title"
      title="Reporte 606 · Compras de bienes y servicios"
      description="Facturas de suplidores registradas en el período fiscal."
      icon={FiShoppingCart}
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
        <table className="min-w-[1050px] text-[13px]">
          <thead>
            <tr>
              <th scope="col">Registro</th>
              <th scope="col">Fecha factura</th>
              <th scope="col">RNC suplidor</th>
              <th scope="col">Suplidor</th>
              <th scope="col">NCF</th>
              <th scope="col">Documento</th>
              <th scope="col" className="num">Monto factura</th>
              <th scope="col" className="num">ITBIS</th>
              <th scope="col" className="num">ITBIS retenido</th>
              <th scope="col" className="num">ISR retenido</th>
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
                <td className="num">{money.format(detalle.monfac)}</td>
                <td className="num">{money.format(detalle.monitb)}</td>
                <td className="num">{money.format(detalle.itbret)}</td>
                <td className="num">{money.format(detalle.isrret ?? detalle.monisrper ?? 0)}</td>
              </tr>
            ))}
            {records.length === 0 ? (
              <NcfEmptyRow
                colSpan={10}
                loading={loading}
                message={validPeriod ? "No hay registros 606 para este período." : "Selecciona un período fiscal."}
              />
            ) : null}
          </tbody>
        </table>
      </div>
    </NcfPanel>
  );
}

export default Table606;
