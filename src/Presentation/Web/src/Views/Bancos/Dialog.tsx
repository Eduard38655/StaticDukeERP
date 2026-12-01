import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { useForm } from "react-hook-form";
import { FiSave, FiX } from "react-icons/fi";
import { useBanksStore } from "@/store/UseBanksStore";

type EditBankFormData = {
  codban: number;
  desban: string;
  rncban: string | null;
  nulo: number;
};

type EditBanksProps = {
  Show: boolean;
  onClose: () => void;
  onSaved: () => void;
  data: EditBankFormData | null;
  title: string;
};

function EditBanks({ Show, onClose, onSaved, data, title }: EditBanksProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<EditBankFormData>({
    defaultValues: {
      codban: 0,
      desban: "",
      rncban: "",
      nulo: 0,
    },
  });

  useEffect(() => {
    reset({
      codban: data?.codban ?? 0,
      desban: data?.desban ?? "",
      rncban: data?.rncban ?? "",
      nulo: data?.nulo ?? 0,
    });
  }, [data, reset]);

  const UpdateBank = useBanksStore((state) => state.UpdateBank);
  const createBank = useBanksStore((state) => state.createBank);

  // dialog.close() dispara el evento nativo "close" de forma síncrona, que ya
  // está conectado a onClose (ver el <dialog onClose={onClose}> más abajo),
  // así que basta con cerrar el elemento nativo sin llamar a onClose aquí.
  const close = () => dialogRef.current?.close();

  useEffect(() => {
    if (Show) dialogRef.current?.showModal();
  }, [Show]);

  const onSubmit = async (formData: EditBankFormData) => {
    setError(null);
    setSaving(true);

    try {
      if (title === "Editar Banco") {
        await UpdateBank(formData.codban, formData);
      } else {
        await createBank(formData);
      }

      onSaved();
      // No usamos close() (que toca dialogRef) dentro de este callback: al
      // desmontar el componente vía onClose, el <dialog> nativo se limpia solo.
      onClose();
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "No se pudo guardar el banco.",
      );
    } finally {
      setSaving(false);
    }
  };

  if (!Show) {
    return null;
  }

  return (
    <dialog
      ref={dialogRef}
      onClose={onClose}
      className="w-[min(100%-2rem,28rem)] rounded-2xl border border-border bg-card p-6 text-foreground shadow-2xl backdrop:bg-slate-950/45"
    >
      <div className="mb-6 flex items-start justify-between gap-4">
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

      <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
        <input type="hidden" {...register("codban", { valueAsNumber: true })} />

        <label className="block text-sm font-medium">
          Nombre del banco
          <input
            type="text"
            className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
            {...register("desban", {
              required: "El nombre del banco es obligatorio",
            })}
          />
          {errors.desban && (
            <span className="mt-1 block text-xs text-destructive">
              {errors.desban.message}
            </span>
          )}
        </label>

        <label className="block text-sm font-medium">
          RNC
          <input
            type="text"
            className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
            {...register("rncban")}
          />
        </label>

        <label className="block text-sm font-medium">
          Estado
          <select
            className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
            {...register("nulo", { valueAsNumber: true })}
          >
            <option value={0}>Activo</option>
            <option value={1}>Inactivo</option>
          </select>
        </label>

        {error && (
          <p className="text-sm text-destructive" role="alert">
            {error}
          </p>
        )}

        <div className="flex justify-end gap-3 pt-2">
          <button
            type="button"
            onClick={close}
            disabled={saving}
            className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium transition hover:bg-muted"
          >
            Cancelar
          </button>

          <Access code={402} capability={title === "Editar Banco" ? "modify" : "create"}><button
            type="submit"
            disabled={saving}
            className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:opacity-60"
          >
            <FiSave aria-hidden="true" />
            {saving ? "Guardando..." : "Guardar cambios"}
          </button></Access>
        </div>
      </form>
    </dialog>
  );
}

export default EditBanks;
