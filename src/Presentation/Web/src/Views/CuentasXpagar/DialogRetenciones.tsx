import { Access } from "@/modules/security/PermissionAccess";
import React, { useEffect } from "react";
import { FiCheck, FiEdit2, FiPercent, FiTrash2, FiX } from "react-icons/fi";
import CatalogoDialog from "./CatalogoDialog";
import type { CxpRetencion } from "@/Types/cxp";
import { useForm } from "react-hook-form";
import { useCxpRetencionStore } from "@/store/useCxpStore";

interface DialogRetencionesProps {
  setShowDialogoRetenciones: (show: boolean) => void;
}

function DialogRetenciones({
  setShowDialogoRetenciones,
}: DialogRetencionesProps) {
  const CargarRetenciones = useCxpRetencionStore(
    (state) => state.CargarRetenciones,
  );

  const DeleteRetenciones = useCxpRetencionStore(
    (state) => state.DeleteRetencion,
  );

  const UpdateRetenciones = useCxpRetencionStore(
    (state) => state.UpdateRetencion,
  );

  const CreateRetenciones = useCxpRetencionStore(
    (state) => state.CreateRetencion,
  );

  const Retenciones = useCxpRetencionStore((state) => state.Retenciones);

  const cargando = useCxpRetencionStore((state) => state.loading);
  const totalItems = useCxpRetencionStore((state) => state.totalItems);
  const totalPages = useCxpRetencionStore((state) => state.totalPages);

  const [search, setSearch] = React.useState("");
  const [page, setPage] = React.useState(1);
  const [SetNewValue, setSetNewValue] = React.useState(false);

  const pageSize = 10;

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CxpRetencion>({ defaultValues: { codtip: 0, nulo: 1 } });

  useEffect(() => {
    void CargarRetenciones(search, page, pageSize);
  }, [search, page, CargarRetenciones]);

  const onSubmit = async (data: CxpRetencion) => {
    try {
      const nextCodtip =
        Math.max(0, ...Retenciones.map((retencion) => retencion.codtip)) + 1;
      await CreateRetenciones({ ...data, codtip: nextCodtip });

      setSetNewValue(false);
      reset();

      await CargarRetenciones(search, page, pageSize);
    } catch (error) {
      console.error("Error al crear el Retenciones:", error);
    }
  };

  const siguienteCodigo =
    Math.max(0, ...Retenciones.map((retencion) => retencion.codtip)) + 1;

  return (
    <CatalogoDialog
      title="Tipos de retención"
      description="Selecciona o administra los tipos de retención aplicables."
      icon={<FiPercent />}
      tone="warning"
      search={search}
      searchPlaceholder="Buscar retenciones..."
      onSearch={(value) => {
        setSearch(value);
        setPage(1);
      }}
      onAdd={() => setSetNewValue(true)}
      addDisabled={SetNewValue}
      columns={["Código", "Descripción", "Estado", "Acciones"]}
      isEmpty={Retenciones.length === 0 && !SetNewValue}
      cargando={cargando}
      page={page}
      totalPages={totalPages || 1}
      totalItems={totalItems}
      currentItems={Retenciones.length}
      countLabel="retenciones"
      onPageChange={setPage}
      onClose={() => setShowDialogoRetenciones(false)}
    >
      {SetNewValue && (
        <tr className="bg-amber-50/60">
          <td className="w-24">
            <input type="number" value={siguienteCodigo} disabled />
            <input type="hidden" {...register("codtip", { valueAsNumber: true })} />
          </td>
          <td>
            <input
              type="text"
              placeholder="Descripción"
              autoFocus
              {...register("destip", {
                required: "La descripción es obligatoria",
              })}
            />
            {errors.destip && (
              <span className="field-error">{errors.destip.message}</span>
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
      {Retenciones.map((ret) => (
        <tr key={ret.codtip}>
          <td className="font-mono text-xs text-muted-foreground">{ret.codtip}</td>
          <td className="font-medium text-foreground">{ret.destip}</td>
          <td>
            <span className={`badge ${ret.nulo === 1 ? "badge-success" : "badge-neutral"}`}>
              {ret.nulo === 1 ? "Activo" : "Inactivo"}
            </span>
          </td>
          <td>
            <div className="flex justify-end gap-2">
              <Access capability="modify"><button
                type="button"
                className="btn-icon"
                onClick={() => UpdateRetenciones(ret.codtip, ret)}
                aria-label={`Editar ${ret.destip}`}
                title="Editar"
              >
                <FiEdit2 aria-hidden="true" />
              </button></Access>
              <Access capability="cancel"><button
                type="button"
                className="btn-icon is-danger"
                onClick={() => DeleteRetenciones(ret.codtip)}
                aria-label={`Eliminar ${ret.destip}`}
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

export default DialogRetenciones;
