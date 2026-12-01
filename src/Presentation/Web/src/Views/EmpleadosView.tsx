import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState } from "react";
import dayjs from "dayjs";
import DialogDeleteClient from "./clientes/DialogDelete";
import { useRef } from "react";
import {
  FiCheck,
  FiEdit2,
  FiMail,
  FiPhone,
  FiPlus,
  FiRefreshCw,
  FiSearch,
  FiTrash2,
  FiUsers,
} from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { useAppStore } from "@/store/useAppStore";
import { PageHeader } from "@/components/ui/PageHeader";
import Pagination from "@/Views/clientes/Pagination";

export default function EmpleadosView() {
  const [EmployeeId, SetCodEmp] = useState<number | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);

  const datos = useAppStore((state) => state.empleados.datos);

  const cargando = useAppStore((state) => state.empleados.cargando);

  const error = useAppStore((state) => state.empleados.error);

  const cargar = useAppStore((state) => state.cargarEmpleados);
  const navigate = useNavigate();
  // ==========================================
  // CARGAR EMPLEADOS
  // ==========================================

  useEffect(() => {
    void cargar(search, page, 10);
  }, [cargar, page, search]);

  const empleados = datos?.items ?? [];
  const totalPages = datos?.totalPages ?? 1;
  const totalItems = datos?.totalItems ?? 0;

  // ==========================================
  // LOADING
  // ==========================================

  if (cargando && !datos) {
    return (
      <section className="empleados-page loading-page">
        <div className="loading-header">
          <div className="loading-line loading-small" />
          <div className="loading-line loading-title" />
          <div className="loading-line loading-description" />
        </div>

        <div className="loading-table" />
      </section>
    );
  }

  // ==========================================
  // DIALOG EDIT / NEW
  // ==========================================

  function onOpen(Codemp: number) {
    SetCodEmp(Codemp);
    dialogRef.current?.showModal();
  }

  function onClose() {
    dialogRef.current?.close();
  }

  return (
    <>
      <DialogDeleteClient
        ChoosenId={EmployeeId}
        dialogRef={dialogRef}
        onClose={onClose}
      />

      <section className="empleados-page" aria-labelledby="empleados-title">
        {/* ==========================================
          HEADER
      ========================================== */}

        <PageHeader
          id="empleados-title"
          context="Operaciones"
          title="Nómina"
          description="Consulta rápidamente los datos principales de cada colaborador."
          action={
            <div className="flex flex-wrap items-center gap-2">
              <div className="empleados-counter">
                <FiUsers size={16} />
                <span>{totalItems} colaboradores</span>
              </div>
              <Access capability="create">
                <button
                  type="button"
                  className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground"
                  onClick={() => navigate("/empleados/nuevo")}
                >
                  <FiPlus aria-hidden="true" /> Nuevo empleado
                </button>
              </Access>
            </div>
          }
        />

        {/* ==========================================
          ERROR
      ========================================== */}

        {error && (
          <div className="empleados-error" role="alert">
            <span>No se pudieron cargar los empleados: {error.message}</span>

            <button type="button" onClick={() => void cargar(search, page, 10)}>
              <FiRefreshCw size={14} className={cargando ? "icon-spin" : ""} />
              Reintentar
            </button>
          </div>
        )}

        {/* ==========================================
          TABLA
      ========================================== */}

        <article className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
          {/* ========================================
            TOOLBAR
        ======================================== */}

          <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-3">
                <h2 className="text-sm font-semibold text-foreground">Directorio de personal</h2>

                {cargando ? (
                  <span className="status-updating text-xs">
                    <FiRefreshCw size={11} className="icon-spin" />
                    Actualizando
                  </span>
                ) : (
                  <span className="status-synced text-xs">
                    <span className="status-dot" />
                    Sincronizado
                  </span>
                )}
              </div>

              <p className="mt-1 text-xs text-muted-foreground">Información registrada en la base de nómina</p>
            </div>

            {/* BUSCADOR */}

            <label className="relative block w-full max-w-md">
              <span className="sr-only">Buscar empleado</span>

              <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />

              <input
                type="search"
                placeholder="Buscar empleado…"
                className="h-10 w-full rounded-xl border border-border bg-background pl-10 text-sm outline-none transition placeholder:text-muted-foreground focus:border-primary focus:ring-2 focus:ring-primary/15"
                value={search}
                onChange={(event) => {
                  setSearch(event.target.value);
                  setPage(1);
                }}
              />
            </label>
          </div>

          {/* ========================================
            TABLA DESKTOP
        ======================================== */}

          <div className="overflow-x-auto">
            <table className="min-w-[860px] text-[13px]">
              <thead>
                <tr>
                  <th scope="col">Empleado</th>

                  <th scope="col">Identificación</th>

                  <th scope="col">Contacto</th>

                  <th scope="col">Cargo</th>

                  <th scope="col">Ingreso</th>
                  <th className="text-right" scope="col">Acciones</th>
                </tr>
              </thead>

              <tbody>
                {empleados.length > 0 ? (
                  empleados.map((empleado) => (
                    <tr key={empleado.codEmp}>
                      {/* EMPLEADO */}

                      <td>
                        <div className="employee-name">
                          <p className="font-semibold text-foreground" title={empleado.nomEmp}>
                            {empleado.nomEmp || "Sin nombre"}
                          </p>

                          <span className="mt-1 block text-xs text-muted-foreground">#{empleado.codEmp}</span>
                        </div>
                      </td>

                      {/* IDENTIFICACIÓN */}

                      <td>
                        <div className="font-medium text-foreground">
                          {empleado.cedEmp || "—"}
                        </div>

                        <div className="mt-1 text-xs text-muted-foreground">Documento</div>
                      </td>

                      {/* CONTACTO */}

                      <td>
                        <div className="grid gap-1.5">
                          <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                            <FiPhone size={11} aria-hidden="true" />

                            <span title={empleado.telEmp || ""}>
                              {empleado.telEmp || "Sin teléfono"}
                            </span>
                          </div>

                          <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                            <FiMail size={11} aria-hidden="true" />

                            <span title={empleado.emaEmp || ""}>
                              {empleado.emaEmp || "Sin correo"}
                            </span>
                          </div>
                        </div>
                      </td>

                      {/* CARGO */}

                      <td>
                        <span
                          className="text-xs text-muted-foreground"
                          title={empleado.carEmp || ""}
                        >
                          {empleado.carEmp || "Sin cargo"}
                        </span>
                      </td>

                      {/* INGRESO */}

                      <td>
                        <span className="text-xs text-muted-foreground">
                          {empleado.fecIng && dayjs(empleado.fecIng).isValid()
                            ? dayjs(empleado.fecIng).format("DD/MM/YY")
                            : "—"}
                        </span>
                      </td>

                      {/* ACCIONES*/}

                      <td>
                        <div className="flex justify-end gap-2">
                          <Access capability="modify"><button
                            type="button"
                            className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                            onClick={() => navigate(`/empleados/${empleado.codEmp}`)}
                            aria-label={`Editar ${empleado.nomEmp || "empleado"}`}
                            title="Editar"
                          >
                            <FiEdit2 aria-hidden="true" />
                          </button></Access>

                          <Access capability="cancel"><button
                            type="button"
                            className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                            onClick={() => onOpen(empleado.codEmp)}
                            aria-label={`Eliminar ${empleado.nomEmp || "empleado"}`}
                            title="Eliminar"
                          >
                            <FiTrash2 aria-hidden="true" />
                          </button></Access>
                        </div>
                      </td>
                    </tr>
                  ))
                ) : (
                  <tr>
                    <td colSpan={6} className="!border-0 px-6 py-16">
                      <div className="flex flex-col items-center justify-center gap-2 text-center">
                        <FiUsers className="size-6 text-muted-foreground" aria-hidden="true" />
                        <p className="font-semibold text-foreground">
                          {search ? "No encontramos empleados" : "No hay empleados registrados"}
                        </p>
                        <span className="text-sm text-muted-foreground">
                          {search ? "Prueba con otro nombre, cédula o código." : "Cuando existan registros aparecerán aquí."}
                        </span>
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>

          {/* ========================================
            PAGINACIÓN
        ======================================== */}

          <Pagination
            page={page}
            totalPages={totalPages}
            totalItems={totalItems}
            currentItems={empleados.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="empleados"
          />
        </article>

        {/* ==========================================
          ESTADO
      ========================================== */}

        <p className="employees-sync">
          <FiCheck size={13} />
          Datos sincronizados con el API de nómina
        </p>
      </section>
    </>
  );
}
