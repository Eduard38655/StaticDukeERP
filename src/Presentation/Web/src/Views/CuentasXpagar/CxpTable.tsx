import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState } from "react";
import dayjs from "dayjs";
import { FiEdit2, FiPlus, FiXCircle } from "react-icons/fi";
import { useCxpStore } from "@/store/useCxpStore";
import Pagination from "../clientes/Pagination";
import { EntityPage } from "@/components/ui/EntityPage";
import RegistroFacturaDialog from "@/modules/cxpBancos/components/RegistroFacturaDialog";
import { CancelarDialog } from "@/modules/cxpBancos/components/Comunes";
import { cancelarRegistro } from "@/modules/cxpBancos/cxpBancosApi";
import DialogCompras from "./DialogCompras";

const numero = new Intl.NumberFormat("es-DO", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

function CxpTable() {
  const [search, setSearch] = useState<string>("");
  const [page, setPage] = useState<number>(1);

  const cargando = useCxpStore((state) => state.loading);
  const CargarCxp = useCxpStore((state) => state.CargarRegistros);
  const DatosCxp = useCxpStore((state) => state.Registros);

  useEffect(() => {
    void CargarCxp(search, page, 10);
  }, [CargarCxp, search, page]);

  // undefined = cerrado, "" = nuevo registro, número = modificar (pa_cxp_registros_facturas).
  const [editando, setEditando] = useState<string | undefined>(undefined);
  const [cancelando, setCancelando] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const recargar = () => void CargarCxp(search, page, 10);
  const [registroCompra, setRegistroCompra] = useState<string | null>(null);

  const items = DatosCxp?.items ?? [];

  return (
    <>
      {editando !== undefined && (
        <RegistroFacturaDialog
          numero={editando || undefined}
          onClose={() => setEditando(undefined)}
          onSaved={(documento) => {
            setMensaje(`Registro ${documento.numero} guardado correctamente.`);
            recargar();
          }}
        />
      )}
      {cancelando && (
        <CancelarDialog
          titulo="Cancelar registro de factura"
          documento={cancelando}
          advertencia="Solo se cancelan facturas sin pagos ni notas aplicadas. Se usa el procedimiento legacy pa_cxp_registros_cancelacion."
          onClose={() => setCancelando(null)}
          onConfirm={async (motivo) => {
            const documento = await cancelarRegistro(cancelando, { motivo });
            setMensaje(`Registro ${documento.numero} cancelado.`);
            recargar();
          }}
        />
      )}
      {registroCompra && (
        <DialogCompras
          key={`registro-${registroCompra}`}
          identificador={registroCompra}
          tipo="registro"
          onClose={() => setRegistroCompra(null)}
        />
      )}

      <EntityPage
        context="Cuentas por pagar"
        title="Registro de facturas"
        description="Consulta los documentos de tus suplidores y revisa el detalle de cada factura."
        count={DatosCxp?.totalItems ?? 0}
        countLabel="registrados"
        action={
          <Access code={68} capability="create">
            <button type="button" className="btn btn-primary" onClick={() => setEditando("")}>
              <FiPlus aria-hidden="true" /> Nuevo registro
            </button>
          </Access>
        }
        search={search}
        searchPlaceholder="Buscar cuenta por pagar..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        footer={
          <Pagination
            page={page}
            totalPages={DatosCxp?.totalPages ?? 1}
            totalItems={DatosCxp?.totalItems ?? 0}
            currentItems={items.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="registros"
          />
        }
      >
        {mensaje && (
          <p role="status" className="mx-4 mt-3 rounded-xl border border-emerald-300 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
            {mensaje}
          </p>
        )}
        {cargando && items.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            Cargando cuentas por pagar...
          </p>
        ) : items.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            No hay cuentas por pagar para mostrar.
          </p>
        ) : (
          <table className="min-w-[1080px] text-[13px]">
            <thead>
              <tr>
                <th scope="col">Registro</th>
                <th scope="col">Fecha</th>
                <th scope="col">Suplidor</th>
                <th scope="col">Gasto / Concepto</th>
                <th scope="col" className="num">
                  Saldo
                </th>
                <th scope="col">Empleado</th>
                <th scope="col">Sucursal</th>
                <th scope="col">Estado</th>
                <th scope="col" className="text-right">
                  Acciones
                </th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => {
                const activo = Number(item.registro.nulo) === 0;

                return (
                  <tr key={item.registro.numreg}>
                    <td>
                      <button
                        type="button"
                        className="font-mono text-xs font-semibold text-primary underline-offset-4 hover:underline"
                        onClick={() => setRegistroCompra(item.registro.numreg)}
                        aria-label={`Ver artículos de la factura ${item.registro.numreg}`}
                        title="Ver artículos de la factura"
                      >
                        #{item.registro.numreg.slice(4, 10)}
                      </button>
                    </td>
                    <td className="whitespace-nowrap text-muted-foreground">
                      {dayjs(item.registro.fecreg).format("DD/MM/YYYY")}
                    </td>
                    <td className="font-medium text-foreground">
                      {item.datos.nomsup}
                    </td>
                    <td>
                      <span className="block font-medium text-foreground">
                        {item.datos.desgas}
                      </span>
                      <span className="block text-xs text-muted-foreground">
                        {item.datos.descon}
                      </span>
                    </td>
                    <td className="num font-semibold text-foreground">
                      <span className="mr-1 text-xs font-medium text-muted-foreground">
                        {item.datos.abrmon}
                      </span>
                      {numero.format(item.registro.totreg)}
                    </td>
                    <td>
                      {item.datos.nomemp ? (
                        item.datos.nomemp
                      ) : (
                        <span className="text-muted-foreground italic">
                          No asignado
                        </span>
                      )}
                    </td>
                    <td className="text-muted-foreground">
                      {item.datos.dessuc}
                    </td>
                    <td>
                      <span
                        className={`badge ${activo ? "badge-success" : "badge-neutral"}`}
                      >
                        {activo ? "Activo" : "Cancelado"}
                      </span>
                    </td>
                    <td>
                      <div className="flex justify-end gap-2">
                        <Access code={68} capability="modify">
                          <button
                            type="button"
                            className="btn-icon"
                            disabled={!activo}
                            onClick={() => setEditando(item.registro.numreg.trim())}
                            aria-label={`Editar registro ${item.registro.numreg}`}
                            title="Editar"
                          >
                            <FiEdit2 aria-hidden="true" />
                          </button>
                        </Access>
                        <Access code={68} capability="cancel">
                          <button
                            type="button"
                            className="btn-icon is-danger"
                            disabled={!activo}
                            onClick={() => setCancelando(item.registro.numreg.trim())}
                            aria-label={`Cancelar registro ${item.registro.numreg}`}
                            title="Cancelar"
                          >
                            <FiXCircle aria-hidden="true" />
                          </button>
                        </Access>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        )}
      </EntityPage>
    </>
  );
}

export default CxpTable;
