import type { EmpleadoDetalle } from "@/api/Empleados";
import type { EmpleadoInput } from "./nominaApi";

const fecha = (valor: string | null | undefined) => {
  const texto = (valor ?? "").slice(0, 10);
  return texto && texto > "1900-01-01" ? texto : "";
};

export function empleadoInicial(empleado: EmpleadoDetalle | null): EmpleadoInput {
  if (!empleado) {
    return {
      nombre: "", direccion: "", telefono: "", celular: "", cedula: "", correo: "", codigoDepartamento: 0, codigoHorario: 0, cargo: "",
      sueldo: 0, vendedor: 0, mecanico: 0, tipoNomina: 0, tipoPago: 2, referencia: "", cuentaBanco: "",
      fechaIngreso: new Date().toISOString().slice(0, 10), fechaNacimiento: null, fechaSalida: null, motivoSalida: "",
      sinAfp: 0, sinArs: 0, sinIsr: 0, excluirNomina: 0, nulo: 0,
    };
  }
  return {
    nombre: empleado.nomEmp.trim(), direccion: empleado.dirEmp.trim(), telefono: empleado.telEmp.trim(), celular: (empleado.celEmp ?? "").trim(),
    cedula: empleado.cedEmp.trim(), correo: (empleado.emaEmp ?? "").trim(), codigoDepartamento: empleado.codDep, codigoHorario: empleado.codHor,
    cargo: empleado.carEmp.trim(), sueldo: empleado.sueEmp, vendedor: empleado.venEmp ? 1 : 0, mecanico: empleado.empMec ? 1 : 0,
    tipoNomina: empleado.tipNom, tipoPago: empleado.tipPag, referencia: empleado.refEmp.trim(), cuentaBanco: empleado.cueBan.trim(),
    fechaIngreso: fecha(empleado.fecIng), fechaNacimiento: fecha(empleado.fecNac) || null, fechaSalida: fecha(empleado.fecSal) || null,
    motivoSalida: (empleado.motSal ?? "").trim(), sinAfp: empleado.sinAfp ? 1 : 0, sinArs: empleado.sinArs ? 1 : 0, sinIsr: empleado.sinIsr ? 1 : 0,
    excluirNomina: empleado.noNomina ? 1 : 0, nulo: empleado.nulo ? 1 : 0,
  };
}

export function errorEmpleado(valores: EmpleadoInput): string | null {
  if (!valores.nombre.trim()) return "Escriba el nombre del empleado.";
  if (!valores.codigoDepartamento) return "Seleccione el departamento de nómina.";
  if (!valores.codigoHorario) return "Seleccione el horario.";
  if (!valores.tipoNomina) return "Seleccione el tipo de nómina.";
  if (!valores.fechaIngreso) return "Indique la fecha de ingreso.";
  if (valores.sueldo < 0) return "El sueldo no puede ser negativo.";
  return null;
}
