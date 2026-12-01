import { Access } from "@/modules/security/PermissionAccess";
import { FiSave, FiGrid } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { useEffect } from "react";

import { useForm } from "react-hook-form";

import { useDepartmentStore } from "@/store/useDepartmentStore";

type DepartmentFormData = {
  codDep: number;
  desDep: string;
  nulo: number;
};

interface Department {
  codDep: number;
  desDep: string;
  nulo: number;
}

interface DepartmentFormProps {
  dialogRefEdit: React.RefObject<HTMLDialogElement | null>;
  onClose: () => void;
  onEdit: Department | null;

  // Se ejecuta solamente después de guardar correctamente
  onSaved?: () => void;
}

function DepartmentForm({
  dialogRefEdit,
  onClose,
  onEdit,
  onSaved,
}: DepartmentFormProps) {
  const createDepartment = useDepartmentStore(
    (state) => state.createDepartment,
  );

  const updateDepartment = useDepartmentStore(
    (state) => state.updateDepartment,
  );

  const isLoading = useDepartmentStore((state) => state.isLoading);

  const error = useDepartmentStore((state) => state.error);

  const {
    register,
    handleSubmit,
    reset,
    watch,
    setValue,
    formState: { errors },
  } = useForm<DepartmentFormData>({
    defaultValues: {
      codDep: 0,
      desDep: "",
      nulo: 0,
    },
  });

  const currentStatus = watch("nulo");

  // ============================================
  // CARGAR DATOS
  // ============================================

  useEffect(() => {
    if (onEdit) {
      reset({
        codDep: onEdit.codDep,
        desDep: onEdit.desDep,
        nulo: onEdit.nulo,
      });
    } else {
      reset({
        codDep: 0,
        desDep: "",
        nulo: 0,
      });
    }
  }, [onEdit, reset]);

  // ============================================
  // GUARDAR
  // ============================================

  const onSubmit = async (data: DepartmentFormData) => {
    try {
      const nombre = data.desDep.trim();

      if (!nombre) {
        return;
      }

      // ========================================
      // EDITAR
      // ========================================

      if (onEdit) {
        const payload = {
          desDep: nombre,
          nulo: data.nulo,
        };

        const response = await updateDepartment(onEdit.codDep, payload);

        // Backend rechazó la operación
        if (!response.success) {
          return;
        }

        reset();

        onClose();

        onSaved?.();

        return;
      }

      // ========================================
      // CREAR
      // ========================================

      const payload = {
        desDep: nombre,
        nulo: 0,
      };

      const response = await createDepartment(payload);

      // Backend rechazó el INSERT
      if (!response.success) {
        return;
      }

      reset();

      onClose();

      onSaved?.();
    } catch (err) {
      console.error("ERROR AL GUARDAR DEPARTAMENTO:", err);
    }
  };

  // ============================================
  // CERRAR
  // ============================================

  const handleClose = () => {
    reset({
      codDep: 0,
      desDep: "",
      nulo: 0,
    });

    onClose();
  };

  return (
    <AppDialog
      dialogRef={dialogRefEdit}
      onClose={handleClose}
      closeDisabled={isLoading}
      size="sm"
      tone="info"
      icon={<FiGrid />}
      title={onEdit ? "Editar departamento" : "Nuevo departamento"}
      description="Agrupa los productos del inventario por departamento."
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
          <Access code={2} capability={["create", "modify"]}><button
            type="submit"
            form="departamento-form"
            className="btn btn-primary"
            disabled={isLoading}
          >
            <FiSave aria-hidden="true" />
            {isLoading ? "Guardando..." : onEdit ? "Actualizar" : "Guardar"}
          </button></Access>
        </>
      }
    >
      <form id="departamento-form" onSubmit={handleSubmit(onSubmit)} className="grid gap-4">
          <label className="field" htmlFor="desDep">
            <span className="field-label">Departamento</span>
            <input
              id="desDep"
              type="text"
              placeholder="Nombre del departamento"
              disabled={isLoading}
              {...register("desDep", {
                required: "El departamento es requerido",
                validate: (value) =>
                  value.trim().length > 0 || "El departamento es requerido",
              })}
            />
            {errors.desDep && (
              <span className="field-error">{errors.desDep.message}</span>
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
                  setValue("nulo", 1, { shouldDirty: true, shouldValidate: true })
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

export default DepartmentForm;
