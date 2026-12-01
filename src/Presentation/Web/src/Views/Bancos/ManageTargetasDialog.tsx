import { Access } from "@/modules/security/PermissionAccess";
import { useEffect } from "react";
import { useForm } from "react-hook-form";

import { useBanksStore } from "@/store/UseBanksStore";

import type { TargetaData } from "./Targetas";

type TarjetaFormData = {
  codtar: number;
  destar: string;
  nulo: number;
};

type ManageTargetasDialogProps = {
  id?: number;
  title: string;
  Show: boolean;
  onClose: () => void;
  data: TargetaData | null;
};

function ManageTargetasDialog({
  title,
  Show,
  onClose,
  data,
}: ManageTargetasDialogProps) {
  // STORE

  const NewTarjeta = useBanksStore((state) => state.InsertCard);

  const EditarTarjeta = useBanksStore((state) => state.updateCard);

  // REACT HOOK FORM

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<TarjetaFormData>({
    defaultValues: {
      codtar: 0,
      destar: "",
      nulo: 0,
    },
  });

  // CARGAR DATOS AL EDITAR

  useEffect(() => {
    if (data) {
      reset({
        codtar: data.codtar,
        destar: data.destar ?? "",
        nulo: data.nulo,
      });
    } else {
      reset({
        codtar: 0,
        destar: "",
        nulo: 0,
      });
    }
  }, [data, reset]);

  // SUBMIT

  const onSubmit = async (formData: TarjetaFormData) => {
    console.log("Datos del formulario:", formData);

    try {
      if (title === "Editar Tarjeta") {
        // EDITAR
        if (data) await EditarTarjeta(data.codtar, formData);
      } else {
        // CREAR
        await NewTarjeta(formData);
      }

      onClose();
    } catch (error) {
      console.error("Error guardando tarjeta:", error);
    }
  };

  return (
    <dialog open={Show} className="rounded-lg p-6">
      <form onSubmit={handleSubmit(onSubmit)}>
        {/* 
            TÍTULO
         */}

        <h2 className="mb-4 text-lg font-semibold">{title}</h2>

        {/* 
            CÓDIGO
         */}

        {data && (
          <div className="mb-4">
            <label htmlFor="codtar" className="block">
              Código
            </label>

            <input
              id="codtar"
              type="number"
              disabled
              {...register("codtar")}
              className="input input-bordered w-full"
            />
          </div>
        )}

        {/* 
            DESCRIPCIÓN
       */}

        <div className="mb-4">
          <label htmlFor="destar" className="block">
            Descripción de la tarjeta
          </label>

          <input
            id="destar"
            type="text"
            {...register("destar", {
              required: "La descripción es obligatoria",

              minLength: {
                value: 2,
                message: "La descripción debe tener al menos 2 caracteres",
              },
            })}
            className="input input-bordered w-full"
          />

          {errors.destar && (
            <p className="mt-1 text-sm text-red-500">{errors.destar.message}</p>
          )}
        </div>

        {/* 
            ESTADO
         */}

        <div className="mb-4">
          <label htmlFor="nulo" className="block">
            Estado de la tarjeta
          </label>

          <select
            id="nulo"
            {...register("nulo", {
              valueAsNumber: true,
            })}
            className="select select-bordered w-full"
          >
            <option value={0}>Activa</option>

            <option value={3}>Inactiva</option>
          </select>
        </div>

        {/* 
            BOTONES
         */}

        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} className="btn">
            Cerrar
          </button>

          <Access code={403} capability={["create", "modify"]}><button type="submit" className="btn btn-primary">
            Guardar
          </button></Access>
        </div>
      </form>
    </dialog>
  );
}

export default ManageTargetasDialog;
