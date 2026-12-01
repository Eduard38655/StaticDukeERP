import { useState, type FormEvent } from "react";
import { useForm, type SubmitHandler } from "react-hook-form";
import { useCxpEgresoStore } from "@/store/useCxpStore";
import type {
  CxcBeneficiario,
  CxpEgreso,
  CxpEgresosRegistro,
} from "@/Types/cxp";

const nullableNumber = {
  setValueAs: (value: string) => (value === "" ? null : Number(value)),
};

const dateValue = (value?: string | null) => value?.slice(0, 10) ?? "";

function DialogEgresos({
  registro,
  beneficiario,
  onClose,
  onSaved,
}: {
  registro: CxpEgresosRegistro | null;
  beneficiario: CxcBeneficiario | null;
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const egreso = registro?.egreso;
  const createEgreso = useCxpEgresoStore((state) => state.CrearEgreso);
  const updateEgreso = useCxpEgresoStore((state) => state.UpdateEgreso);
  const saving = useCxpEgresoStore((state) => state.saving);
  const storeError = useCxpEgresoStore((state) => state.error);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const { register, handleSubmit } = useForm<CxpEgreso>({
    defaultValues: {
      numreg: "",
      refreg: "",
      horreg: "",
      nomsup: egreso?.nomsup ?? beneficiario?.nomben ?? "",
      conreg: "",
      comreg: "",
      totreg: 0,
      balreg: 0,
      codtra: "",
      codusu: 0,
      nulo: 1,
      notcan: "",
      usucan: 0,
      ...egreso,
      fecreg: dateValue(egreso?.fecreg),
      feccan: dateValue(egreso?.feccan),
      fechaRegistro: dateValue(egreso?.fechaRegistro),
    },
  });

  const onSubmit: SubmitHandler<CxpEgreso> = async (data) => {
    setSubmitError(null);
    if (egreso) {
      await updateEgreso(egreso.numreg, data);
    } else {
      await createEgreso(data);
    }
    const error = useCxpEgresoStore.getState().error;
    if (error) {
      setSubmitError(error);
      return;
    }
    await onSaved();
    onClose();
  };

  const registerNullableNumber = (
    name:
      | "balreg"
      | "totefe"
      | "totche"
      | "tottar"
      | "tottra"
      | "tototr"
      | "tasa"
      | "codsup"
      | "moneda"
      | "sucursal"
      | "numregban"
      | "numsol"
      | "faccer"
      | "numche"
      | "tipreg",
  ) => register(name, nullableNumber);

  const closeDialog = (event: FormEvent<HTMLDialogElement>) => {
    if (event.target === event.currentTarget) onClose();
  };

  return (
    <dialog open aria-labelledby="cxp-egresos-title" onClick={closeDialog}>
      <form onSubmit={handleSubmit(onSubmit)}>
        <div>
          <h2 id="cxp-egresos-title">
            {egreso ? "Editar egreso" : "Crear egreso"}
          </h2>
          <button type="button" onClick={onClose} disabled={saving}>
            Cerrar
          </button>
        </div>

        {submitError || storeError ? (
          <p role="alert">{submitError ?? storeError}</p>
        ) : null}

        <fieldset>
          <legend>Datos del egreso</legend>
          {beneficiario && !egreso ? (
            <>
              <label>
                Código del beneficiario
                <input value={beneficiario.codben} readOnly />
              </label>
              <p>
                El modelo de egreso existente almacena el nombre del suplidor,
                pero no tiene una columna para guardar el código del
                beneficiario.
              </p>
            </>
          ) : null}
          <label>
            Número de registro
            {/* El número lo genera pa_cxp_egresos (secuencia 44); el cliente no lo provee. */}
            <input readOnly placeholder="Se asigna al guardar" {...register("numreg")} />
          </label>
          <label>
            Fecha de registro
            <input type="date" {...register("fecreg")} />
          </label>
          <label>
            Referencia
            <input {...register("refreg")} />
          </label>
          <label>
            Hora
            <input type="time" {...register("horreg")} />
          </label>
          <label>
            {beneficiario ? "Beneficiario" : "Suplidor"}
            <input {...register("nomsup")} />
          </label>
          <label>
            Concepto
            <input {...register("conreg")} />
          </label>
          <label>
            Comentario
            <input {...register("comreg")} />
          </label>
          <label>
            Total
            <input
              type="number"
              step="0.01"
              {...register("totreg", { valueAsNumber: true })}
            />
          </label>
          <label>
            Balance pendiente
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("balreg")}
            />
          </label>
          <label>
            Estado
            <select {...register("nulo", { valueAsNumber: true })}>
              <option value={0}>Inactivo</option>
              <option value={1}>Activo</option>
              <option value={3}>Anulado</option>
            </select>
          </label>
        </fieldset>

        <fieldset>
          <legend>Formas de pago</legend>
          <label>
            Efectivo
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("totefe")}
            />
          </label>
          <label>
            Cheque
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("totche")}
            />
          </label>
          <label>
            Tarjeta
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("tottar")}
            />
          </label>
          <label>
            Transferencia
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("tottra")}
            />
          </label>
          <label>
            Otros
            <input
              type="number"
              step="0.01"
              {...registerNullableNumber("tototr")}
            />
          </label>
          <label>
            Número de cheque
            <input type="number" {...registerNullableNumber("numche")} />
          </label>
          <label>
            Registro bancario
            <input type="number" {...registerNullableNumber("numregban")} />
          </label>
          <label>
            Solicitud
            <input type="number" {...registerNullableNumber("numsol")} />
          </label>
          <label>
            Factura relacionada
            <input type="number" {...registerNullableNumber("faccer")} />
          </label>
        </fieldset>

        <fieldset>
          <legend>Moneda y suplidor</legend>
          <label>
            Código de suplidor
            <input type="number" {...registerNullableNumber("codsup")} />
          </label>
          <label>
            Moneda
            <input type="number" {...registerNullableNumber("moneda")} />
          </label>
          <label>
            Sucursal
            <input type="number" {...registerNullableNumber("sucursal")} />
          </label>
          <label>
            Tasa de cambio
            <input
              type="number"
              step="0.0001"
              {...registerNullableNumber("tasa")}
            />
          </label>
        </fieldset>

        <fieldset>
          <legend>Auditoría y cancelación</legend>
          <label>
            Código de transacción
            <input {...register("codtra")} />
          </label>
          <label>
            Usuario que registra
            <input
              type="number"
              {...register("codusu", { valueAsNumber: true })}
            />
          </label>
          <label>
            Tipo de registro
            <input type="number" {...registerNullableNumber("tipreg")} />
          </label>
          <label>
            Fecha de cancelación
            <input
              type="date"
              {...register("feccan", {
                setValueAs: (value: string) => value || null,
              })}
            />
          </label>
          <label>
            Usuario que cancela
            <input
              type="number"
              {...register("usucan", { valueAsNumber: true })}
            />
          </label>
          <label>
            Nota de cancelación
            <input {...register("notcan")} />
          </label>
          <label>
            Fecha de creación
            <input
              type="date"
              {...register("fechaRegistro", {
                setValueAs: (value: string) => value || null,
              })}
            />
          </label>
        </fieldset>

        <fieldset>
          <legend>Cálculos del egreso</legend>
          <label>
            Total calculado
            <input readOnly value={registro?.calculos.totalEgreso ?? 0} />
          </label>
          <label>
            Total efectivo
            <input readOnly value={registro?.calculos.totalEfectivo ?? 0} />
          </label>
          <label>
            Total cheque
            <input readOnly value={registro?.calculos.totalCheque ?? 0} />
          </label>
          <label>
            Total tarjeta
            <input readOnly value={registro?.calculos.totalTarjeta ?? 0} />
          </label>
          <label>
            Total transferencia
            <input
              readOnly
              value={registro?.calculos.totalTransferencia ?? 0}
            />
          </label>
          <label>
            Total otros
            <input readOnly value={registro?.calculos.totalOtros ?? 0} />
          </label>
          <label>
            Balance calculado
            <input readOnly value={registro?.calculos.balancePendiente ?? 0} />
          </label>
        </fieldset>

        <div>
          <button type="submit" disabled={saving}>
            {saving
              ? "Guardando..."
              : egreso
                ? "Guardar cambios"
                : "Crear egreso"}
          </button>
          <button type="button" onClick={onClose} disabled={saving}>
            Cancelar
          </button>
        </div>
      </form>
    </dialog>
  );
}

export default DialogEgresos;
