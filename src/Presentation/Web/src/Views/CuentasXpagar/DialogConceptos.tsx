import { Access } from "@/modules/security/PermissionAccess";
import React, { useEffect } from "react";
import { FiCheck, FiEdit2, FiTag, FiTrash2, FiX } from "react-icons/fi";
import CatalogoDialog from "./CatalogoDialog";
import type { CxpConcepto } from "@/Types/cxp";
import { useForm } from "react-hook-form";
import { useCxpConceptoStore } from "@/store/useCxpStore";

interface DialogConceptosProps {
  setShowDialogoConceptos: (show: boolean) => void;
}

function DialogConceptos({ setShowDialogoConceptos }: DialogConceptosProps) {
  const CargarConceptos = useCxpConceptoStore((state) => state.CargarConceptos);

  const DeleteConceptos = useCxpConceptoStore((state) => state.DeleteConcepto);

  const UpdateConceptos = useCxpConceptoStore((state) => state.UpdateConcepto);

  const CreateConceptos = useCxpConceptoStore((state) => state.CreateConcepto);

  const Conceptos = useCxpConceptoStore((state) => state.Conceptos);

  const cargando = useCxpConceptoStore((state) => state.loading);
  const totalItems = useCxpConceptoStore((state) => state.totalItems);
  const totalPages = useCxpConceptoStore((state) => state.totalPages);

  const [search, setSearch] = React.useState("");
  const [page, setPage] = React.useState(1);
  const [SetNewValue, setSetNewValue] = React.useState(false);

  const pageSize = 10;

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CxpConcepto>({ defaultValues: { codcon: 0, nulo: 1 } });

  useEffect(() => {
    void CargarConceptos(search, page, pageSize);
  }, [search, page, CargarConceptos]);

  const onSubmit = async (data: CxpConcepto) => {
    try {
      const nextCodcon =
        Math.max(0, ...Conceptos.map((concepto) => concepto.codcon)) + 1;
      await CreateConceptos({ ...data, codcon: nextCodcon });

      setSetNewValue(false);
      reset();

      await CargarConceptos(search, page, pageSize);
    } catch (error) {
      console.error("Error al crear el Conceptos:", error);
    }
  };

  const siguienteCodigo =
    Math.max(0, ...Conceptos.map((concepto) => concepto.codcon)) + 1;

  return (
    <CatalogoDialog
      title="Conceptos"
      description="Selecciona o administra los conceptos de cuentas por pagar."
      icon={<FiTag />}
      tone="info"
      search={search}
      searchPlaceholder="Buscar conceptos..."
      onSearch={(value) => {
        setSearch(value);
        setPage(1);
      }}
      onAdd={() => setSetNewValue(true)}
      addDisabled={SetNewValue}
      columns={["Código", "Descripción", "Estado", "Acciones"]}
      isEmpty={Conceptos.length === 0 && !SetNewValue}
      cargando={cargando}
      page={page}
      totalPages={totalPages || 1}
      totalItems={totalItems}
      currentItems={Conceptos.length}
      countLabel="conceptos"
      onPageChange={setPage}
      onClose={() => setShowDialogoConceptos(false)}
    >
      {SetNewValue && (
        <tr className="bg-sky-50/60">
          <td className="w-24">
            <input type="number" value={siguienteCodigo} disabled />
            <input type="hidden" {...register("codcon", { valueAsNumber: true })} />
          </td>
          <td>
            <input
              type="text"
              placeholder="Descripción"
              autoFocus
              {...register("descon", {
                required: "La descripción es obligatoria",
              })}
            />
            {errors.descon && (
              <span className="field-error">{errors.descon.message}</span>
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
      {Conceptos.map((concepto) => (
        <tr key={concepto.codcon}>
          <td className="font-mono text-xs text-muted-foreground">{concepto.codcon}</td>
          <td className="font-medium text-foreground">{concepto.descon}</td>
          <td>
            <span className={`badge ${concepto.nulo === 1 ? "badge-success" : "badge-neutral"}`}>
              {concepto.nulo === 1 ? "Activo" : "Inactivo"}
            </span>
          </td>
          <td>
            <div className="flex justify-end gap-2">
              <Access capability="modify"><button
                type="button"
                className="btn-icon"
                onClick={() => UpdateConceptos(concepto.codcon, concepto)}
                aria-label={`Editar ${concepto.descon}`}
                title="Editar"
              >
                <FiEdit2 aria-hidden="true" />
              </button></Access>
              <Access capability="cancel"><button
                type="button"
                className="btn-icon is-danger"
                onClick={() => DeleteConceptos(concepto.codcon)}
                aria-label={`Eliminar ${concepto.descon}`}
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

export default DialogConceptos;
