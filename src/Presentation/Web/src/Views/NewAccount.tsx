import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { useForm } from "react-hook-form";
import { FiSave, FiX } from "react-icons/fi";
import { useBanksStore } from "@/store/UseBanksStore";
import { getAccountTypes } from "@/api/Banks";
import type { AccountType } from "@/api/Banks";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { AccountTypeDialog } from "@/Views/Bancos/AccountTypes";

export interface NewAccountFormData {
  codcue: number;
  numcue: string;
  codban: number;
  descue: string;
  dircue: string;
  telcue: string;
  gercue: string;
  ultche: number;
  balini: number;
  fecini: Date;
  forche: number;
  tipcue: number;
  nulo: number;
  cuecon: string;
  codtar: number | null;
  cuenta: number | null;
  orden: number | null;
  fornom: number | null;
  cuepri: string | null;
}

// Campos que el usuario puede editar en el formulario. El resto de las
// columnas de NewAccountFormData (ultche, forche, cuecon, codtar, cuenta,
// orden, fornom, cuepri) son técnicas/heredadas: se preservan tal cual venían
// en `data` (o en sus valores por defecto al crear) sin mostrarse en el modal.
type VisibleFields = Pick<
  NewAccountFormData,
  | "numcue"
  | "descue"
  | "tipcue"
  | "balini"
  | "fecini"
  | "nulo"
  | "dircue"
  | "telcue"
  | "gercue"
>;

const emptyValues: NewAccountFormData = {
  codcue: 0,
  numcue: "",
  codban: 0,
  descue: "",
  dircue: "",
  telcue: "",
  gercue: "",
  ultche: 0,
  balini: 0,
  fecini: new Date(),
  forche: 0,
  tipcue: 0,
  nulo: 0,
  cuecon: "",
  codtar: null,
  cuenta: null,
  orden: 1,
  fornom: 1,
  cuepri: "",
};

function NewAccount({
  Show,
  onClose,
  onSaved,
  data,
  title,
}: {
  Show: boolean;
  onClose: () => void;
  onSaved: () => void;
  data: NewAccountFormData | null;
  title: string;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [accountTypes, setAccountTypes] = useState<AccountType[]>([]);
  const [typeError, setTypeError] = useState<string | null>(null);
  const [showTypeDialog, setShowTypeDialog] = useState(false);

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    watch,
    formState: { errors },
  } = useForm<VisibleFields>({
    defaultValues: data ?? emptyValues,
  });

  const createBankAccount = useBanksStore((state) => state.InsertBank);
  const updateBankAccount = useBanksStore((state) => state.UpdateBankAccount);
  const selectedType = watch("tipcue");

  useEffect(() => {
    let active = true;
    void getAccountTypes("", 1, 100)
      .then((page) => {
        if (active) setAccountTypes(page.items);
      })
      .catch((failure: unknown) => {
        if (active)
          setTypeError(
            failure instanceof Error
              ? failure.message
              : "No se pudieron cargar los tipos de cuenta.",
          );
      });
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    reset(data ?? emptyValues);
  }, [data, reset]);

  useEffect(() => {
    if (Show) dialogRef.current?.showModal();
  }, [Show]);

  // dialog.close() dispara el evento nativo "close" de forma síncrona, que ya
  // está conectado a onClose (ver el <dialog onClose={onClose}> más abajo),
  // así que basta con cerrar el elemento nativo sin llamar a onClose aquí.
  const close = () => dialogRef.current?.close();

  const onSubmit = async (formValues: VisibleFields) => {
    setError(null);
    setSaving(true);

    // Las columnas que no se muestran en el formulario (ultche, forche,
    // cuecon, codtar, cuenta, orden, fornom, cuepri, codcue, codban) se
    // conservan tal cual venían para no perder datos al editar.
    const payload: NewAccountFormData = {
      ...(data ?? emptyValues),
      ...formValues,
    };

    try {
      if (title === "Editar Cuenta") {
        await updateBankAccount(payload);
      } else {
        await createBankAccount(payload);
      }

      onSaved();
      // No usamos close() (que toca dialogRef) dentro de este callback: al
      // desmontar el componente vía onClose, el <dialog> nativo se limpia solo.
      onClose();
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "No se pudo guardar la cuenta.",
      );
    } finally {
      setSaving(false);
    }
  };

  if (!Show) {
    return null;
  }

  return (
    <>
      {showTypeDialog && (
        <AccountTypeDialog
          item={null}
          onClose={() => setShowTypeDialog(false)}
          onCreated={(typeId) => {
            setValue("tipcue", typeId, {
              shouldDirty: true,
              shouldValidate: true,
            });
            void getAccountTypes("", 1, 100).then((page) =>
              setAccountTypes(page.items),
            );
          }}
        />
      )}
      <dialog
        ref={dialogRef}
        onClose={onClose}
        className="w-[min(100%-2rem,32rem)] rounded-2xl border border-border bg-card p-6 text-foreground shadow-2xl backdrop:bg-slate-950/45"
      >
        <div className="mb-1 flex items-start justify-between gap-4">
          <h2 className="text-xl font-bold">{title}</h2>

          <button
            type="button"
            onClick={close}
            aria-label="Cerrar"
            className="grid size-9 place-items-center rounded-lg text-muted-foreground transition hover:bg-muted hover:text-foreground"
          >
            <FiX aria-hidden="true" />
          </button>
        </div>
        <p className="text-sm text-muted-foreground">
          Complete los datos de la cuenta
        </p>

        <form
          onSubmit={handleSubmit(onSubmit)}
          className="mt-5 grid grid-cols-1 gap-4 sm:grid-cols-2"
        >
          <label className="text-sm font-medium">
            Número de cuenta
            <input
              type="text"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("numcue", { required: "Requerido" })}
            />
            {errors.numcue && (
              <span className="mt-1 block text-xs text-destructive">
                {errors.numcue.message}
              </span>
            )}
          </label>

          <div className="text-sm font-medium">
            <SearchableSelect
              label="Tipo de cuenta"
              placeholder="Seleccione un tipo"
              value={selectedType ? String(selectedType) : ""}
              options={accountTypes.map((type) => ({
                value: String(type.codtip),
                text: type.destip.trim(),
              }))}
              onChange={(value) =>
                setValue("tipcue", Number(value), {
                  shouldDirty: true,
                  shouldValidate: true,
                })
              }
              createActionLabel="Crear tipo de cuenta"
              onCreateAction={() => setShowTypeDialog(true)}
            />
            <input
              type="hidden"
              {...register("tipcue", {
                valueAsNumber: true,
                required: "Requerido",
              })}
            />
            {errors.tipcue && (
              <span className="mt-1 block text-xs text-destructive">
                {errors.tipcue.message}
              </span>
            )}
            {typeError && (
              <span
                role="alert"
                className="mt-1 block text-xs text-destructive"
              >
                {typeError}
              </span>
            )}
          </div>

          <label className="text-sm font-medium sm:col-span-2">
            Descripción
            <input
              type="text"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("descue")}
            />
          </label>

          <label className="text-sm font-medium sm:col-span-2">
            Dirección
            <input
              type="text"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("dircue")}
            />
          </label>

          <label className="text-sm font-medium">
            Teléfono
            <input
              type="text"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("telcue")}
            />
          </label>

          <label className="text-sm font-medium">
            Gerente
            <input
              type="text"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("gercue")}
            />
          </label>

          <label className="text-sm font-medium">
            Balance inicial
            <input
              type="number"
              step="0.01"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("balini", { valueAsNumber: true })}
            />
          </label>

          <label className="text-sm font-medium">
            Fecha inicio
            <input
              type="date"
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("fecini", { valueAsDate: true })}
            />
          </label>

          <label className="text-sm font-medium">
            Estado
            <select
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              {...register("nulo", { valueAsNumber: true })}
            >
              <option value={0}>Activa</option>
              <option value={1}>Inactiva</option>
            </select>
          </label>

          {error && (
            <p className="text-sm text-destructive sm:col-span-2" role="alert">
              {error}
            </p>
          )}

          <div className="mt-2 flex justify-end gap-3 sm:col-span-2">
            <button
              type="button"
              onClick={close}
              disabled={saving}
              className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium transition hover:bg-muted"
            >
              Cancelar
            </button>
            <Access
              code={400}
              capability={title === "Editar Cuenta" ? "modify" : "create"}
            >
              <button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:opacity-60"
              >
                <FiSave aria-hidden="true" />
                {saving ? "Guardando..." : "Guardar"}
              </button>
            </Access>
          </div>
        </form>
      </dialog>
    </>
  );
}

export default NewAccount;
