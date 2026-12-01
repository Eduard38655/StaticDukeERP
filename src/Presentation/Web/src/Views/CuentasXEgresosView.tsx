import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type CSSProperties } from "react";
import dayjs from "dayjs";
import {
  FiCreditCard,
  FiFileText,
  FiClock,
  FiRepeat,
  FiDollarSign,
  FiEdit2,
  FiLayers,
  FiPlus,
  FiXCircle,
} from "react-icons/fi";

import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice } from "@/components/ui/StatusViews";
import Pagination from "@/Views/clientes/Pagination";
import { useCxpEgresoStore } from "@/store/useCxpStore";
import { useAppStore } from "@/store/useAppStore";
import type { CxcBeneficiario, CxpEgresosRegistro } from "@/Types/cxp";
import DialogEgresos from "@/Views/CxpEgresos/DialogEgresos";
import DialogBeneficiarios from "@/Views/CxpEgresos/DialogBeneficiarios";

const money = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
});

const acento = (color: string) => ({ "--kpi-accent": color }) as CSSProperties;

interface EgresoResumen {
  showDialog: boolean;
  registro: CxpEgresosRegistro | null;
}

function CuentasXEgresosView() {
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [ShowDialog, setShowDialog] = useState<EgresoResumen>({
    showDialog: false,
    registro: null,
  });
  const [showBeneficiarios, setShowBeneficiarios] = useState(false);
  const [beneficiarioSeleccionado, setBeneficiarioSeleccionado] =
    useState<CxcBeneficiario | null>(null);
  const pageSize = 10;

  const egresos = useCxpEgresoStore((state) => state.Egresos);
  const calculos = useCxpEgresoStore((state) => state.Calculos);
  const totalItems = useCxpEgresoStore((state) => state.totalItems);
  const totalPages = useCxpEgresoStore((state) => state.totalPages);
  const cargando = useCxpEgresoStore((state) => state.loading);
  const error = useCxpEgresoStore((state) => state.error);
  const cargarEgresos = useCxpEgresoStore((state) => state.CargarEgresos);
  const eliminarEgreso = useCxpEgresoStore((state) => state.DeleteEgreso);
  const saving = useCxpEgresoStore((state) => state.saving);
  const usuario = Number(
    useAppStore((state) => state.sesion?.employeeCode ?? 0),
  );

  useEffect(() => {
    void cargarEgresos(search, page, pageSize);
  }, [cargarEgresos, search, page]);

  const resumen = calculos
    ? [
        {
          label: "Total",
          valor: calculos.totalEgreso,
          icono: FiDollarSign,
          color: "#5b5ce2",
        },
        {
          label: "Efectivo",
          valor: calculos.totalEfectivo,
          icono: FiLayers,
          color: "#059669",
        },
        {
          label: "Cheque",
          valor: calculos.totalCheque,
          icono: FiFileText,
          color: "#0284c7",
        },
        {
          label: "Tarjeta",
          valor: calculos.totalTarjeta,
          icono: FiCreditCard,
          color: "#8b5cf6",
        },
        {
          label: "Transferencia",
          valor: calculos.totalTransferencia,
          icono: FiRepeat,
          color: "#0891b2",
        },
        {
          label: "Otros",
          valor: calculos.totalOtros,
          icono: FiDollarSign,
          color: "#64748b",
        },
        {
          label: "Balance pendiente",
          valor: calculos.balancePendiente,
          icono: FiClock,
          color: "#d97706",
        },
      ]
    : [];

  return (
    <div className="space-y-4">
      {ShowDialog.showDialog && (
        <DialogEgresos
          onClose={() => {
            setShowDialog({ showDialog: false, registro: null });
            setBeneficiarioSeleccionado(null);
          }}
          registro={ShowDialog.registro}
          beneficiario={beneficiarioSeleccionado}
          onSaved={() => cargarEgresos(search, page, pageSize)}
        />
      )}
      {showBeneficiarios && (
        <DialogBeneficiarios
          onClose={() => setShowBeneficiarios(false)}
          onSelect={(beneficiario) => {
            setBeneficiarioSeleccionado(beneficiario);
            setShowBeneficiarios(false);
            setShowDialog({ showDialog: true, registro: null });
          }}
        />
      )}
      <div className="flex justify-end">
        <Access capability="create">
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => {
              setBeneficiarioSeleccionado(null);
              setShowDialog({ showDialog: true, registro: null });
            }}
          >
            <FiPlus aria-hidden="true" />
            Nuevo recibo de egreso
          </button>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => setShowBeneficiarios(true)}
          >
            <FiFileText aria-hidden="true" />
            Páguese
          </button>
        </Access>
      </div>
      <EntityPage
        context="Cuentas por pagar"
        title="Egresos"
        description="Consulta los egresos y sus importes por forma de pago."
        count={totalItems}
        countLabel="egresos"
        search={search}
        searchPlaceholder="Buscar número, suplidor o concepto..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        footer={
          <Pagination
            page={page}
            totalPages={Math.max(totalPages, 1)}
            totalItems={totalItems}
            currentItems={egresos.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="egresos"
          />
        }
      >
        {error && (
          <ErrorNotice
            className="m-4"
            error={error}
            onRetry={() => void cargarEgresos(search, page, pageSize)}
            retrying={cargando}
          />
        )}

        {resumen.length > 0 && (
          <section
            aria-labelledby="cxp-egresos-resumen"
            className="border-b border-border bg-background/60 p-4"
          >
            <h2
              id="cxp-egresos-resumen"
              className="mb-3 text-xs font-semibold uppercase tracking-widest text-muted-foreground"
            >
              Totales de egresos filtrados
            </h2>

            <dl className="kpi-grid">
              {resumen.map(({ label, valor, icono: Icono, color }) => (
                <div key={label} className="kpi-card" style={acento(color)}>
                  <dt>
                    <Icono aria-hidden="true" />
                    {label}
                  </dt>
                  <dd>{money.format(valor)}</dd>
                </div>
              ))}
            </dl>
          </section>
        )}

        <ResponsiveTable cardsBelow="lg" wrapperClassName="" className="min-w-295 text-[13px]">
          <thead>
            <tr>
              <th scope="col">Número</th>
              <th scope="col">Fecha</th>
              <th scope="col">Suplidor</th>
              <th scope="col">Concepto</th>
              <th scope="col" className="num">
                Total
              </th>
              <th scope="col" className="num">
                Efectivo
              </th>
              <th scope="col" className="num">
                Cheque
              </th>
              <th scope="col" className="num">
                Tarjeta
              </th>
              <th scope="col" className="num">
                Transferencia
              </th>
              <th scope="col" className="num">
                Otros
              </th>
              <th scope="col" className="text-right">
                Acciones
              </th>
            </tr>
          </thead>

          <tbody>
            {egresos.map(({ egreso, calculos: calculoFila }) => (
              <tr key={egreso.numreg}>
                <td className="font-mono text-xs font-semibold text-primary">
                  #{egreso.numreg.slice(5, 10)}
                </td>
                <td className="whitespace-nowrap text-muted-foreground">
                  {dayjs(egreso.fecreg).format("DD/MM/YYYY")}
                </td>
                <td className="font-medium text-foreground">{egreso.nomsup}</td>
                <td
                  className="max-w-64 truncate text-muted-foreground"
                  title={egreso.conreg}
                >
                  {egreso.conreg}
                </td>
                <td className="num font-semibold text-foreground">
                  {money.format(calculoFila.totalEgreso)}
                </td>
                <MontoCelda valor={calculoFila.totalEfectivo} />
                <MontoCelda valor={calculoFila.totalCheque} />
                <MontoCelda valor={calculoFila.totalTarjeta} />
                <MontoCelda valor={calculoFila.totalTransferencia} />
                <MontoCelda valor={calculoFila.totalOtros} />
                <td>
                  <div className="flex justify-end gap-2">
                    <Access capability="modify">
                      <button
                        type="button"
                        className="btn-icon"
                        aria-label={`Editar egreso ${egreso.numreg}`}
                        title="Editar"
                        onClick={() => {
                          setBeneficiarioSeleccionado(null);
                          setShowDialog({
                            showDialog: true,
                            registro: { egreso, calculos: calculoFila },
                          });
                        }}
                      >
                        <FiEdit2 aria-hidden="true" />
                      </button>
                    </Access>
                    <Access capability="cancel">
                      <button
                        type="button"
                        className="btn-icon is-danger"
                        aria-label={`Cancelar egreso ${egreso.numreg}`}
                        title="Cancelar"
                        disabled={saving}
                        onClick={async () => {
                          const motivo = window.prompt(
                            `Motivo para cancelar el egreso ${egreso.numreg}:`,
                          );
                          if (!motivo?.trim() || usuario <= 0) return;
                          await eliminarEgreso(
                            egreso.numreg,
                            usuario,
                            motivo.trim(),
                          );
                          if (!useCxpEgresoStore.getState().error) {
                            await cargarEgresos(search, page, pageSize);
                          }
                        }}
                      >
                        <FiXCircle aria-hidden="true" />
                      </button>
                    </Access>
                  </div>
                </td>
              </tr>
            ))}

            {egresos.length === 0 && (
              <tr>
                <td
                  colSpan={11}
                  className="py-16 text-center text-sm text-muted-foreground"
                >
                  {cargando
                    ? "Cargando egresos..."
                    : "No se encontraron egresos."}
                </td>
              </tr>
            )}
          </tbody>
        </ResponsiveTable>
      </EntityPage>
    </div>
  );
}

function MontoCelda({ valor }: { valor: number }) {
  return (
    <td
      // En tarjetas (móvil/tablet) no se muestran las formas de pago en cero: solo hacen ruido.
      data-card={valor === 0 ? "hide" : undefined}
      className={`num ${valor === 0 ? "text-muted-foreground/50" : "text-foreground"}`}
    >
      {money.format(valor)}
    </td>
  );
}

export default CuentasXEgresosView;
