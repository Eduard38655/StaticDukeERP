import { Access } from "@/modules/security/PermissionAccess";
import { FiSave, FiEdit2 } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { useEffect } from "react";
import { useForm } from "react-hook-form";

import { useUnitStore } from "@/store/useUnitStore";

import type { Unidad } from "@/api/Unidad";

type UnidadForm = {
  codUni: number;
  desUni: string;
  abrUni: string;
  nulo: number;
};

interface DialogUnitProps {
  item: Unidad | null;
  dialogRefEdit: React.RefObject<HTMLDialogElement | null>;
  onClose: () => void;
}

function DialogUnit({ item, dialogRefEdit, onClose }: DialogUnitProps) {
  const updateUnidad = useUnitStore((state) => state.updateUnidad);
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
      codUni: 0,
      desUni: "",
      abrUni: "",
      nulo: 0,
    },
  });

  // Cargar datos
  useEffect(() => {
    if (!item) {
      reset({
        codUni: 0,
        desUni: "",
        abrUni: "",
        nulo: 0,
      });
      return;
    }

    reset({
      codUni: item.codUni ?? 0,
      desUni: item.desUni ?? "",
      abrUni: item.abrUni ?? "",
      nulo: item.nulo ?? 0,
    });
  }, [item, reset]);

  const currentStatus = watch("nulo");

  const onSubmit = async (data: UnidadForm) => {
    if (!item) return;

    try {
      console.log("DATOS A ACTUALIZAR:", data);
      await updateUnidad(data.codUni, {
        desUni: data.desUni.trim(),
        abrUni: data.abrUni.trim(),
        nulo: data.nulo,
      });
      onClose(); // Cerrar diálogo solo si la actualización fue exitosa
    } catch (err) {
      console.error("ERROR AL ACTUALIZAR:", err);
    }
  };

  return (
    <AppDialog
      dialogRef={dialogRefEdit}
      onClose={onClose}
      closeDisabled={isLoading}
      size="sm"
      tone="primary"
      icon={<FiEdit2 />}
      title={"Actualizar unidad"}
      description="Modifica la descripción, abreviatura o estado."
      footer={
        <>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={isLoading}
          >
            Cancelar
          </button>
          <Access code={4} capability={["create", "modify"]}><button
            type="submit"
            form="unidad-editar-form"
            className="btn btn-primary"
            disabled={isLoading}
          >
            <FiSave aria-hidden="true" />
            {isLoading ? "Guardando..." : "Guardar"}
          </button></Access>
        </>
      }
    >
      <form id="unidad-editar-form" onSubmit={handleSubmit(onSubmit)} className="grid gap-4">
          <label className="field" htmlFor="desUni">
            <span className="field-label">Descripción</span>
            <input
              id="desUni"
              type="text"
              placeholder="Descripción"
              {...register("desUni", {
                required: "La descripción es requerida",
                minLength: {
                  value: 1,
                  message: "La descripción es requerida",
                },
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

export default DialogUnit;
