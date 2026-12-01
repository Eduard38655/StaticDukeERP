import { useEffect, useRef } from "react";
import { useForm } from "react-hook-form";

type NotaDebCreFormValues = {
  registro: string;
  suplidor: string;
  nombre: string;
  fecha: string;
  ncf: string;
  referencia: string;
  bienesGravado: string;
  bienesExento: string;
  bienesSelectivoConsumo: string;
  bienesOtrosTasas: string;
  bienesPropina: string;
  bienesItbis: string;
  serviciosGravado: string;
  serviciosExento: string;
  serviciosSelectivoConsumo: string;
  serviciosOtrosTasas: string;
  serviciosPropina: string;
  serviciosItbis: string;
  importe: string;
  itbis: string;
  total: string;
};

type DialogNotasDebCreProps = {
  open: boolean;
  onClose: () => void;
  onSave: (values: NotaDebCreFormValues) => void;
};

function DialogNotasDebCre({ open, onClose, onSave }: DialogNotasDebCreProps) {
  const dialogRef = useRef<HTMLDialogElement | null>(null);
  const { register, handleSubmit, reset } = useForm<NotaDebCreFormValues>();

  useEffect(() => {
    const dialogElement = dialogRef.current;
    if (!dialogElement) {
      return;
    }

    if (open && !dialogElement.open) {
      dialogElement.showModal();
      return;
    }

    if (!open && dialogElement.open) {
      dialogElement.close();
    }
  }, [open]);

  const cerrar = () => {
    reset();
    onClose();
  };

  const guardar = (values: NotaDebCreFormValues) => {
    onSave(values);
    cerrar();
  };

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby="nota-debcre-form-titulo"
      className="w-full max-w-4xl rounded-lg p-6"
      onClose={cerrar}
    >
      <form className="space-y-4" onSubmit={handleSubmit(guardar)}>
        <header className="flex items-center justify-between">
          <h2 id="nota-debcre-form-titulo">Nota de débito o crédito</h2>
          <button type="button" aria-label="Cerrar diálogo" onClick={cerrar}>Cerrar</button>
        </header>

        <fieldset className="grid gap-3 md:grid-cols-3">
          <legend>Información del documento</legend>
          <label>Registro<input {...register("registro")} /></label>
          <label>Código de suplidor<input {...register("suplidor")} /></label>
          <label>Nombre del suplidor<input {...register("nombre")} /></label>
          <label>Fecha<input type="date" {...register("fecha")} /></label>
          <label>NCF<input {...register("ncf")} /></label>
          <label>Referencia<input {...register("referencia")} /></label>
        </fieldset>

        <div className="grid gap-4 md:grid-cols-2">
          <fieldset className="grid gap-2">
            <legend>Bienes</legend>
            <label>Gravado<input type="number" inputMode="decimal" step="0.01" {...register("bienesGravado")} /></label>
            <label>Exento<input type="number" inputMode="decimal" step="0.01" {...register("bienesExento")} /></label>
            <label>Impuesto selectivo al consumo<input type="number" inputMode="decimal" step="0.01" {...register("bienesSelectivoConsumo")} /></label>
            <label>Otros impuestos o tasas<input type="number" inputMode="decimal" step="0.01" {...register("bienesOtrosTasas")} /></label>
            <label>Propina legal<input type="number" inputMode="decimal" step="0.01" {...register("bienesPropina")} /></label>
            <label>ITBIS<input type="number" inputMode="decimal" step="0.01" {...register("bienesItbis")} /></label>
          </fieldset>

          <fieldset className="grid gap-2">
            <legend>Servicios</legend>
            <label>Gravado<input type="number" inputMode="decimal" step="0.01" {...register("serviciosGravado")} /></label>
            <label>Exento<input type="number" inputMode="decimal" step="0.01" {...register("serviciosExento")} /></label>
            <label>Impuesto selectivo al consumo<input type="number" inputMode="decimal" step="0.01" {...register("serviciosSelectivoConsumo")} /></label>
            <label>Otros impuestos o tasas<input type="number" inputMode="decimal" step="0.01" {...register("serviciosOtrosTasas")} /></label>
            <label>Propina legal<input type="number" inputMode="decimal" step="0.01" {...register("serviciosPropina")} /></label>
            <label>ITBIS<input type="number" inputMode="decimal" step="0.01" {...register("serviciosItbis")} /></label>
          </fieldset>
        </div>

        <fieldset className="grid gap-3 md:grid-cols-3">
          <legend>Totales</legend>
          <label>Importe<input type="number" inputMode="decimal" step="0.01" {...register("importe")} /></label>
          <label>ITBIS<input type="number" inputMode="decimal" step="0.01" {...register("itbis")} /></label>
          <label>Total<input type="number" inputMode="decimal" step="0.01" {...register("total")} /></label>
        </fieldset>

        <footer className="flex justify-end gap-2">
          <button type="button" onClick={cerrar}>Cancelar</button>
          <button type="submit">Guardar</button>
        </footer>
      </form>
    </dialog>
  );
}

export default DialogNotasDebCre;