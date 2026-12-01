import { Access } from "@/modules/security/PermissionAccess";
import React, { useEffect } from "react";
import { FiCheck, FiEdit2, FiShoppingBag, FiTrash2, FiX } from "react-icons/fi";
import CatalogoDialog from "./CatalogoDialog";
import type { CxpGasto } from "@/Types/cxp";
import { useForm } from "react-hook-form";
import { useCxpGastoStore } from "@/store/useCxpStore";

interface DialogGastosProps {
  setShowDialogoGastos: (show: boolean) => void;
}

function DialogGastos({ setShowDialogoGastos }: DialogGastosProps) {
  const CargarGastos = useCxpGastoStore((state) => state.CargarGastos);

  const DeleteGasto = useCxpGastoStore((state) => state.DeleteGasto);

  const UpdateGasto = useCxpGastoStore((state) => state.UpdateGasto);

  const CreateGasto = useCxpGastoStore((state) => state.CreateGasto);

  const gastos = useCxpGastoStore((state) => state.Gastos);

  const cargando = useCxpGastoStore((state) => state.loading);

  const [search, setSearch] = React.useState("");
  const [page, setPage] = React.useState(1);
  const [SetNewValue, setSetNewValue] = React.useState(false);

  const pageSize = 10;

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CxpGasto>();

  useEffect(() => {
    void CargarGastos(search, page, pageSize);
  }, [search, page, CargarGastos]);

  const onSubmit = async (data: CxpGasto) => {
    try {
      await CreateGasto(data);

      setSetNewValue(false);
      reset();

      await CargarGastos(search, page, pageSize);
    } catch (error) {
      console.error("Error al crear el gasto:", error);
    }
  };

  const listaGastos = gastos?.items ?? [];

  return (
    <CatalogoDialog
      title="Gastos"
      description="Selecciona o administra los tipos de gasto."
      icon={<FiShoppingBag />}
      tone="success"
      search={search}
      searchPlaceholder="Buscar gasto..."
      onSearch={(value) => {
        setSearch(value);
        setPage(1);
      }}
      onAdd={() => setSetNewValue(true)}
      addDisabled={SetNewValue}
      columns={["Código", "Descripción", "Estado", "ITBIS proporc.", "Acciones"]}
      isEmpty={listaGastos.length === 0 && !SetNewValue}
      cargando={cargando}
      page={page}
      totalPages={gastos?.totalPages || 1}
      totalItems={gastos?.totalItems ?? 0}
      currentItems={listaGastos.length}
      countLabel="gastos"
      onPageChange={setPage}
      onClose={() => setShowDialogoGastos(false)}
    >
      {SetNewValue && (
        <tr className="bg-emerald-50/60">
          <td className="w-24">
            <input type="number" value={listaGastos.length + 1} disabled />
          </td>
          <td>
            <input
              type="text"
              placeholder="Descripción"
              autoFocus
              {...register("desgas", {
                required: "La descripción es obligatoria",
              })}
            />
            {errors.desgas && (
              <span className="field-error">{errors.desgas.message}</span>
            )}
          </td>
          <td>
            <select
              {...register("nulo", {
                valueAsNumber: true,
              })}
              defaultValue={1}
            >
              <option value={1}>Activo</option>
              <option value={0}>Inactivo</option>
            </select>
          </td>
          <td className="w-36">
            <input
              type="number"
              step="0.01"
              placeholder="0.00"
              {...register("itbisProporcionalidad", {
                valueAsNumber: true,
              })}
            />
          </td>
          <td>
            <div className="flex justify-end gap-2">
              <button
                type="button"
                className="btn-icon is-success"
                onClick={handleSubmit(onSubmit)}
                aria-label="Guardar"
                title="Guardar"
              >
                <FiCheck aria-hidden="true" />
              </button>
              <button
                type="button"
                className="btn-icon is-danger"
                onClick={() => {
                  setSetNewValue(false);
                  reset();
                }}
                aria-label="Cancelar"
                title="Cancelar"
              >
                <FiX aria-hidden="true" />
              </button>
            </div>
          </td>
        </tr>
      )}
      {listaGastos.map((gasto) => (
        <tr key={gasto.codgas}>
          <td className="font-mono text-xs text-muted-foreground">{gasto.codgas}</td>
          <td className="font-medium text-foreground">{gasto.desgas}</td>
          <td>
            <span className={`badge ${gasto.nulo === 1 ? "badge-success" : "badge-neutral"}`}>
              {gasto.nulo === 1 ? "Activo" : "Inactivo"}
            </span>
          </td>
          <td className="text-muted-foreground">{gasto.itbisProporcionalidad ?? "N/A"}</td>
          <td>
            <div className="flex justify-end gap-2">
              <Access capability="modify"><button
                type="button"
                className="btn-icon"
                onClick={() => UpdateGasto(gasto.codgas, gasto)}
                aria-label={`Editar ${gasto.desgas}`}
                title="Editar"
              >
                <FiEdit2 aria-hidden="true" />
              </button></Access>
              <Access capability="cancel"><button
                type="button"
                className="btn-icon is-danger"
                onClick={() => DeleteGasto(gasto.codgas)}
                aria-label={`Eliminar ${gasto.desgas}`}
                title="Eliminar"
              >
                <FiTrash2 aria-hidden="true" />
              </button></Access>
            </div>
          </td>
        </tr>
      ))}
    </CatalogoDialog>
  );
}

export default DialogGastos;
