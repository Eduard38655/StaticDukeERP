import { Access } from "@/modules/security/PermissionAccess";
import { FiSave, FiPlus } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { useForm } from "react-hook-form";
import { useUnitStore } from "@/store/useUnitStore";

type UnidadForm = {
  desUni: string;
  abrUni: string;
  nulo: number;
};

interface SaveItemsProps {
  dialogRefSave: React.RefObject<HTMLDialogElement | null>;
  onClose: () => void;
}

function SaveItems({ dialogRefSave, onClose }: SaveItemsProps) {
  const createUnidad = useUnitStore((state) => state.createUnidad);

  const isLoading = useUnitStore((state) => state.isLoading);

  const error = useUnitStore((state) => state.error);

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    watch,
    formState: { errors },
  } = useForm<UnidadForm>({
    defaultValues: {
      desUni: "",
      abrUni: "",
      nulo: 0,
    },
  });

  const currentStatus = watch("nulo");

  const onSubmit = async (data: UnidadForm) => {
    try {
      const payload = {
        desUni: data.desUni.trim(),
        abrUni: data.abrUni.trim(),
        nulo: data.nulo,
      };

      await createUnidad(payload);

      reset({
        desUni: "",
        abrUni: "",
        nulo: 0,
      });

      onClose();
    } catch (err) {
      console.error("ERROR AL CREAR:", err);
    }
  };

  const handleClose = () => {
    reset({
      desUni: "",
      abrUni: "",
      nulo: 0,
    });

    onClose();
  };

  return (
    <AppDialog
      dialogRef={dialogRefSave}
      onClose={handleClose}
      closeDisabled={isLoading}
      size="sm"
      tone="success"
      icon={<FiPlus />}
      title={"Nueva unidad"}
      description="Registra una unidad de medida para los productos."
      footer={
        <>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={handleClose}
            disabled={isLoading}
          >
            Cancelar
          </button>
          <Access code={4} capability={["create", "modify"]}><button
            type="submit"
            form="unidad-nueva-form"
            className="btn btn-primary"
            disabled={isLoading}
          >
            <FiSave aria-hidden="true" />
            {isLoading ? "Guardando..." : "Guardar"}
          </button></Access>
        </>
      }
    >
      <form id="unidad-nueva-form" onSubmit={handleSubmit(onSubmit)} className="grid gap-4">
          <label className="field" htmlFor="desUni">
            <span className="field-label">Descripción</span>
            <input
              id="desUni"
              type="text"
              placeholder="Descripción"
              {...register("desUni", {
                required: "La descripción es requerida",
                validate: (value) =>
                  value.trim().length > 0 || "La descripción es requerida",
              })}
            />
            {errors.desUni && (
              <span className="field-error">{errors.desUni.message}</span>
            )}
          </label>
          <label className="field" htmlFor="abrUni">
            <span className="field-label">Abreviatura</span>
            <input
              id="abrUni"
              type="text"
              placeholder="Ej. UND"
              {...register("abrUni", {
                required: "La abreviatura es requerida",
                maxLength: {
                  value: 5,
                  message: "Máximo 5 caracteres",
                },
                validate: (value) =>
                  value.trim().length > 0 || "La abreviatura es requerida",
              })}
            />
            {errors.abrUni && (
              <span className="field-error">{errors.abrUni.message}</span>
            )}
          </label>
          <div className="field">
            <span className="field-label">Estado</span>
            <div className="segmented" role="group" aria-label="Estado">
              <button
                type="button"
                disabled={isLoading}
                aria-pressed={currentStatus === 0}
                onClick={() =>
                  setValue("nulo", 0, { shouldDirty: true, shouldValidate: true })
                }
              >
                Activo
              </button>
              <button
                type="button"
                disabled={isLoading}
                aria-pressed={currentStatus !== 0}
                onClick={() =>
                  setValue("nulo", 3, { shouldDirty: true, shouldValidate: true })
                }
              >
                Inactivo
              </button>
            </div>
          </div>

        {error && (
          <p role="alert" className="empleados-error">
            {error}
          </p>
        )}
      </form>
    </AppDialog>
  );
}

export default SaveItems;
