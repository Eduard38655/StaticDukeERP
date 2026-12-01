import { useEffect } from "react";
import { FiShoppingCart } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { useCxpStore } from "@/store/useCxpStore";

interface DialogComprasProps {
  identificador: string;
  tipo: "compra" | "registro";
  onClose: () => void;
}

const formatoImporte = new Intl.NumberFormat("es-DO", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const formatoCantidad = new Intl.NumberFormat("es-DO", {
  minimumFractionDigits: 0,
  maximumFractionDigits: 4,
});

function DialogCompras({
  identificador,
  tipo,
  onClose,
}: DialogComprasProps) {
  const compra = useCxpStore((state) => state.CompraSeleccionada);
  const error = useCxpStore((state) => state.ErrorCompra);
  const cargando = useCxpStore((state) => state.CargandoCompra);
  const cargarCompra = useCxpStore((state) => state.CargarCompra);
  const limpiarCompra = useCxpStore((state) => state.LimpiarCompra);

  useEffect(() => {
    const controller = new AbortController();
    void cargarCompra(identificador, tipo, controller.signal);

    return () => {
      controller.abort();
      limpiarCompra();
    };
  }, [cargarCompra, identificador, limpiarCompra, tipo]);

  return (
    <AppDialog
      open
      size="xl"
      icon={<FiShoppingCart />}
      title="Detalle de factura de compra"
      description={`Factura ${compra?.compra.numfac ?? identificador}`}
      onClose={onClose}
    >
      {error ? (
        <p role="alert">{error}</p>
      ) : cargando ? (
        <p role="status">Cargando factura y artículos...</p>
      ) : compra ? (
        <>
          <dl className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <div>
              <dt className="field-label">Factura</dt>
              <dd>{compra.compra.numfac}</dd>
            </div>
            <div>
              <dt className="field-label">Fecha</dt>
              <dd>
                {new Date(compra.compra.fecfac).toLocaleDateString("es-DO")}
              </dd>
            </div>
            <div>
              <dt className="field-label">Suplidor (código)</dt>
              <dd>{compra.compra.codsup}</dd>
            </div>
            <div>
              <dt className="field-label">NCF</dt>
              <dd>{compra.compra.ncffac || "—"}</dd>
            </div>
            <div>
              <dt className="field-label">Referencia</dt>
              <dd>{compra.compra.reffac || "—"}</dd>
            </div>
            <div>
              <dt className="field-label">Subtotal</dt>
              <dd>{formatoImporte.format(compra.compra.subtot)}</dd>
            </div>
            <div>
              <dt className="field-label">Descuento</dt>
              <dd>{formatoImporte.format(compra.compra.totdes)}</dd>
            </div>
            <div>
              <dt className="field-label">ITBIS</dt>
              <dd>{formatoImporte.format(compra.compra.totitb)}</dd>
            </div>
            <div>
              <dt className="field-label">Flete</dt>
              <dd>{formatoImporte.format(compra.compra.totfle)}</dd>
            </div>
            <div>
              <dt className="field-label">Total</dt>
              <dd className="font-semibold">
                {formatoImporte.format(compra.compra.totfac)}
              </dd>
            </div>
          </dl>

          <h3 className="mt-6 font-semibold">Artículos</h3>
          {compra.detalles.length === 0 ? (
            <p>No hay artículos asociados a esta factura.</p>
          ) : (
            <div className="mt-3 overflow-x-auto">
              <table className="min-w-[900px] text-[13px]">
                <thead>
                  <tr>
                    <th scope="col">No.</th>
                    <th scope="col">Código</th>
                    <th scope="col">Descripción</th>
                    <th scope="col">Unidad</th>
                    <th scope="col" className="text-right">Cantidad</th>
                    <th scope="col" className="text-right">Precio unitario</th>
                    <th scope="col" className="text-right">Descuento</th>
                    <th scope="col" className="text-right">ITBIS</th>
                    <th scope="col" className="text-right">Importe</th>
                  </tr>
                </thead>
                <tbody>
                  {compra.detalles.map((detalle) => (
                    <tr key={`${detalle.numfac}-${detalle.numord}`}>
                      <td>{detalle.numord}</td>
                      <td>{detalle.codpro}</td>
                      <td>{detalle.despro || "Descripción no disponible"}</td>
                      <td>{detalle.desuni || detalle.coduni}</td>
                      <td className="text-right">
                        {detalle.cancom === null
                          ? "—"
                          : formatoCantidad.format(detalle.cancom)}
                      </td>
                      <td className="text-right">
                        {detalle.precom === null
                          ? "—"
                          : formatoImporte.format(detalle.precom)}
                      </td>
                      <td className="text-right">
                        {formatoImporte.format(detalle.mondes)}
                      </td>
                      <td className="text-right">
                        {formatoImporte.format(detalle.monitb)}
                      </td>
                      <td className="text-right font-medium">
                        {formatoImporte.format(detalle.monimp)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      ) : (
        <p>No se encontró información para esta factura.</p>
      )}
    </AppDialog>
  );
}

export default DialogCompras;
