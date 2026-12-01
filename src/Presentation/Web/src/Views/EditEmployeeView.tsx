import { Access } from "@/modules/security/PermissionAccess";
import { useAccess } from "@/modules/security/useAccess";
import EmpNomina from "./clientes/EmpNomina";
import EmpPermisos from "./clientes/EmpPermisos";
import { useState } from "react";
import { useEffect } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { useEmployeeStore } from "@/store/useEmployeeStore";
import { FaSave } from "react-icons/fa";
import { PageHeader } from "@/components/ui/PageHeader";
import { EMPLEADO_FORM_ID, EmpleadoForm } from "@/modules/nomina/EmpleadoForm";
import EmpleadoRrhh from "@/modules/nomina/EmpleadoRrhh";

// 500 Empleados: "/empleados/nuevo" crea; "/empleados/:id" consulta/modifica (POST/PUT /api/payroll/employees).
function EditEmployeeView() {
  const [section, setsection] = useState<string | null>("profile");
  const [guardando, setGuardando] = useState(false);
  const { employeeId } = useParams();
  const navigate = useNavigate();
  const esNuevo = employeeId === "nuevo";
  const codigo = esNuevo ? null : Number(employeeId);
  const puedeCrear = useAccess(500, "create");
  const puedeModificar = useAccess(500, "modify");
  const puedeGuardar = esNuevo ? puedeCrear : puedeModificar;

  const findUser = useEmployeeStore((state) => state.findUser);
  const employee = useEmployeeStore((state) => state.employee);
  const loading = useEmployeeStore((state) => state.loading);
  const error = useEmployeeStore((state) => state.error);

  useEffect(() => {
    if (!codigo) return;

    findUser(codigo).catch(() => undefined);
  }, [codigo, findUser]);

  if (!esNuevo) {
    if (loading && !employee) {
      return <p role="status">Cargando empleado...</p>;
    }

    if (error) {
      return <p role="alert">{error}</p>;
    }

    if (!employee || employee.codEmp !== codigo) {
      return loading ? <p role="status">Cargando empleado...</p> : <p>Empleado no encontrado</p>;
    }
  }

  const tabClass = (activo: boolean) =>
    `inline-flex min-h-11 items-center rounded-xl px-4 text-sm font-semibold ${activo ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:bg-muted"}`;

  return (
    <article className="flex min-w-0 flex-col gap-4">
      <PageHeader
        id="empleado-titulo"
        context="Recursos humanos"
        title={esNuevo ? "Nuevo empleado" : `Empleado ${codigo} · ${employee?.nomEmp.trim() ?? ""}`}
        description={esNuevo ? "Registra un empleado para nómina." : "Edita los detalles del empleado."}
        action={
          <div className="flex flex-wrap gap-2">
            <button type="button" className="inline-flex min-h-11 items-center rounded-xl border border-border px-4 text-sm font-semibold" disabled={guardando} onClick={() => navigate("/empleados")}>Cancelar</button>
            {puedeGuardar && section === "profile" ? (
              <button type="submit" form={EMPLEADO_FORM_ID} disabled={guardando} className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground disabled:opacity-50">
                <FaSave aria-hidden="true" /> {guardando ? "Guardando…" : esNuevo ? "Crear empleado" : "Guardar Cambios"}
              </button>
            ) : null}
          </div>
        }
      />

      {!esNuevo ? (
        <ul className="flex flex-wrap gap-1 rounded-2xl border border-border bg-card p-1.5" role="tablist">
          <li><button type="button" role="tab" aria-selected={section === "profile"} className={tabClass(section === "profile")} onClick={() => setsection("profile")}>Perfil</button></li>
          <li><button type="button" role="tab" aria-selected={section === "nomina"} className={tabClass(section === "nomina")} onClick={() => setsection("nomina")}>Nómina y horario</button></li>
          <li><button type="button" role="tab" aria-selected={section === "rrhh"} className={tabClass(section === "rrhh")} onClick={() => setsection("rrhh")}>Recursos humanos</button></li>
          <li><Access code={16}><button type="button" role="tab" aria-selected={section === "permisos"} className={tabClass(section === "permisos")} onClick={() => setsection("permisos")}>Permisos</button></Access></li>
        </ul>
      ) : null}

      {section === "profile" || esNuevo ? (
        <EmpleadoForm
          key={esNuevo ? "nuevo" : codigo}
          codigo={codigo}
          empleado={esNuevo ? null : employee}
          soloLectura={!puedeGuardar}
          onGuardando={setGuardando}
          onGuardado={(nuevo) => {
            if (esNuevo) navigate(`/empleados/${nuevo}`, { replace: true });
            else void findUser(nuevo).catch(() => undefined);
          }}
        />
      ) : section === "nomina" && employee ? (
        <EmpNomina findUser={findUser} employee={employee} />
      ) : section === "rrhh" && codigo ? (
        <EmpleadoRrhh codigoEmpleado={codigo} />
      ) : section === "permisos" && employee ? (
        <Access code={16}><EmpPermisos employee={employee} /></Access>
      ) : null}
    </article>
  );
}

export default EditEmployeeView;
