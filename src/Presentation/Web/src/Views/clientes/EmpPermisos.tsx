import type { EmpleadoDetalle } from "@/api/Empleados";
import { UserPermissionsEditor } from "@/modules/catalogos/PermisosUsuariosPage";

// Programa 16 PERMISOS A USUARIOS: el editor lee y guarda con /api/permisos-usuarios
// (pa_gen_permisos_usuarios). Antes el formulario mostraba los permisos sin guardarlos.
interface EmpPermisosProps {
  employee: EmpleadoDetalle;
}

function EmpPermisos({ employee }: EmpPermisosProps) {
  return <UserPermissionsEditor employeeCode={employee.codEmp} />;
}

export default EmpPermisos;
