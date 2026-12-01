import { useNCFStore } from "@/store/useNCFStore";
import { useEffect } from "react";
import { FiAlertTriangle, FiHash, FiKey, FiList, FiRefreshCw } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfNote, NcfPanel } from "./NcfPanel";
import { formatDate } from "./ncfFormat";

const yesNo = (value: boolean) => (
  <span className={`badge ${value ? "badge-info" : "badge-neutral"}`}>{value ? "Sí" : "No"}</span>
);

function ConfEncf() {
  const sequences = useNCFStore((state) => state.secuencias);
  const types = useNCFStore((state) => state.tipos);
  const skips = useNCFStore((state) => state.saltos);
  const loading = useNCFStore((state) => state.loadingConfiguracion);
  const error = useNCFStore((state) => state.errorConfiguracion);
  const loadConfiguration = useNCFStore((state) => state.CargarConfiguracionENCF);

  useEffect(() => {
    void loadConfiguration();
  }, [loadConfiguration]);

  return (
    <div className="space-y-4">
      <NcfPanel
        id="encf-sequences-title"
        title="Secuencias autorizadas"
        description="Rangos de comprobantes autorizados por la DGII y su próxima secuencia."
        icon={FiHash}
        busy={loading}
        toolbar={
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => void loadConfiguration()}
            disabled={loading}
          >
            <FiRefreshCw aria-hidden="true" className={loading ? "animate-spin" : undefined} />
            {loading ? "Actualizando…" : "Actualizar"}
          </button>
        }
      >
        <NcfError message={error} />
        <div className="overflow-x-auto">
          <table className="min-w-[850px] text-[13px]">
            <thead>
              <tr>
                <th scope="col">Registro</th>
                <th scope="col">Tipo</th>
                <th scope="col">Serie</th>
                <th scope="col">Solicitud</th>
                <th scope="col">Autorización</th>
                <th scope="col">Rango</th>
                <th scope="col" className="num">Próxima secuencia</th>
                <th scope="col">Vencimiento</th>
                <th scope="col">Estado</th>
              </tr>
            </thead>
            <tbody>
              {sequences.map((sequence) => (
                <tr key={sequence.idRegistro}>
                  <td className="font-mono text-xs font-semibold text-primary">{sequence.idRegistro}</td>
                  <td>{sequence.tipoNcf}</td>
                  <td>{sequence.serie}</td>
                  <td>{sequence.numeroSolicitud}</td>
                  <td>{sequence.numeroAutorizacion}</td>
                  <td className="whitespace-nowrap">{sequence.inicio}–{sequence.fin}</td>
                  <td className="num">{sequence.secuencia}</td>
                  <td>{formatDate(sequence.fecVenNcf)}</td>
                  <td>
                    <span className={`badge ${sequence.nulo === 0 ? "badge-success" : "badge-neutral"}`}>
                      {sequence.nulo === 0 ? "Activa" : "Inactiva"}
                    </span>
                  </td>
                </tr>
              ))}
              {sequences.length === 0 ? (
                <NcfEmptyRow colSpan={9} loading={loading} message="No hay secuencias disponibles." />
              ) : null}
            </tbody>
          </table>
        </div>
      </NcfPanel>

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_22rem]">
        <NcfPanel
          id="encf-types-title"
          title="Tipos de e-CF"
          description="Catálogo de comprobantes y su comportamiento en ventas."
          icon={FiList}
          busy={loading}
        >
          <div className="overflow-x-auto">
            <table className="min-w-[650px] text-[13px]">
              <thead>
                <tr>
                  <th scope="col">Tipo</th>
                  <th scope="col">Serie</th>
                  <th scope="col">Descripción</th>
                  <th scope="col">Uso en ventas</th>
                  <th scope="col" className="num">Alerta restante</th>
                  <th scope="col">Solicitar fecha</th>
                  <th scope="col">No enviar</th>
                </tr>
              </thead>
              <tbody>
                {types.map((type) => (
                  <tr key={type.tipoNcf}>
                    <td className="font-mono text-xs font-semibold text-primary">{type.tipoNcf}</td>
                    <td>{type.serie}</td>
                    <td>{type.descripcion}</td>
                    <td>{type.usoVentas ?? "—"}</td>
                    <td className="num">{type.alertaRestando}</td>
                    <td>{yesNo(Boolean(type.pedirFecha))}</td>
                    <td>{yesNo(Boolean(type.noEnviar))}</td>
                  </tr>
                ))}
                {types.length === 0 ? (
                  <NcfEmptyRow colSpan={7} loading={loading} message="No hay tipos de e-CF disponibles." />
                ) : null}
              </tbody>
            </table>
          </div>
        </NcfPanel>

        <NcfPanel
          id="encf-skips-title"
          title="NCF con saltos"
          description="Comprobantes omitidos en la secuencia."
          icon={FiAlertTriangle}
          busy={loading}
        >
          <div className="overflow-x-auto">
            <table className="text-[13px]">
              <thead>
                <tr>
                  <th scope="col">NCF</th>
                  <th scope="col">Usado</th>
                </tr>
              </thead>
              <tbody>
                {skips.map((skip) => (
                  <tr key={skip.ncf}>
                    <td className="font-mono text-xs">{skip.ncf}</td>
                    <td>{yesNo(Boolean(skip.usado))}</td>
                  </tr>
                ))}
                {skips.length === 0 ? (
                  <NcfEmptyRow colSpan={2} loading={loading} message="No hay saltos registrados." />
                ) : null}
              </tbody>
            </table>
          </div>
        </NcfPanel>
      </div>

      <NcfPanel
        id="certificate-title"
        title="Certificado, token y alertas"
        description="Credenciales para la facturación electrónica."
        icon={FiKey}
        toolbar={
          <div className="flex flex-wrap gap-2">
            <button type="button" className="btn btn-secondary" disabled title="No existe una ruta de backend verificada">
              Configurar certificado
            </button>
            <button type="button" className="btn btn-secondary" disabled title="No existe una ruta de backend verificada">
              Solicitar token
            </button>
            <button type="button" className="btn btn-secondary" disabled title="No existe una ruta de backend verificada">
              Enviar alertas
            </button>
          </div>
        }
      >
        <NcfNote>
          No hay una ruta de backend verificada para guardar certificados, contraseñas,
          correos de alerta, renovar tokens ni enviar correos. Por seguridad, esta pantalla
          no solicita ni almacena esas credenciales en el navegador.
        </NcfNote>
      </NcfPanel>
    </div>
  );
}

export default ConfEncf;
