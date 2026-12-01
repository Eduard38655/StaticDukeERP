import { Access } from "@/modules/security/PermissionAccess";
import { useEffect } from "react";
import { useForm } from "react-hook-form";

import { useEmployeeStore } from "@/store/useEmployeeStore";
import type { EmpleadoDetalle } from "@/api/Empleados";

interface EmployeeForm {
  codEmp: number;
  nomEmp: string;
  dirEmp: string;
  telEmp: string;
  cedEmp: string;
  celEmp: string;

  codDep: number;
  codHor: number;

  carEmp: string;

  sueEmp: number;
  venEmp: number;

  tipNom: number;
  tipPag: number;

  refEmp: string;
  cueBan: string;

  cuoPre: number;

  fecIng: string;
  fecNac: string;
  fecSal: string;

  sinAfp: number;
  sinArs: number;
  sinIsr: number;

  nulo: number;

  balEmp: number;

  empMec: number | null;
  vacEmp: number | null;
  codAlm: number | null;

  disEmp: string;
  nomUsu: string;

  pantalla: number | null;
  noNomina: number | null;

  motSal: string;
  emaEmp: string;

  carnet: string;
  tipEmp: number | null;

  codNac: string;
  codCar: string;
}

interface EmpProfileProps {
  findUser: (EmployeeId: number) => Promise<void>;
  employee: EmpleadoDetalle;
}

function EmpProfile({ employee }: EmpProfileProps) {
  const loading = useEmployeeStore((state) => state.loading);
  const error = useEmployeeStore((state) => state.error);

  const { register, handleSubmit, reset } = useForm<EmployeeForm>();

  // ==========================================
  // CARGAR DATOS DEL EMPLEADO
  // ==========================================

  useEffect(() => {
    if (!employee) return;

    reset({
      codEmp: employee.codEmp,
      nomEmp: employee.nomEmp,
      dirEmp: employee.dirEmp,
      telEmp: employee.telEmp,
      cedEmp: employee.cedEmp,
      celEmp: employee.celEmp ?? "",

      codDep: employee.codDep,
      codHor: employee.codHor,

      carEmp: employee.carEmp,

      sueEmp: employee.sueEmp,
      venEmp: employee.venEmp,

      tipNom: employee.tipNom,
      tipPag: employee.tipPag,

      refEmp: employee.refEmp,
      cueBan: employee.cueBan,

      cuoPre: employee.cuoPre,

      fecIng: employee.fecIng ? employee.fecIng.substring(0, 10) : "",

      fecNac: employee.fecNac ? employee.fecNac.substring(0, 10) : "",

      fecSal: employee.fecSal ? employee.fecSal.substring(0, 10) : "",

      sinAfp: employee.sinAfp,
      sinArs: employee.sinArs,
      sinIsr: employee.sinIsr,

      nulo: employee.nulo,

      balEmp: employee.balEmp,

      empMec: employee.empMec ?? null,
      vacEmp: employee.vacEmp ?? null,
      codAlm: employee.codAlm ?? null,

      disEmp: employee.disEmp ?? "",
      nomUsu: employee.nomUsu ?? "",

      pantalla: employee.pantalla ?? null,
      noNomina: employee.noNomina ?? null,

      motSal: employee.motSal ?? "",
      emaEmp: employee.emaEmp ?? "",

      carnet: employee.carnet ?? "",
      tipEmp: employee.tipEmp ?? null,

      codNac: employee.codNac ?? "",
      codCar: employee.codCar ?? "",
    });
  }, [employee, reset]);

  // ==========================================
  // GUARDAR
  // ==========================================

  const onSubmit = (data: EmployeeForm) => {
    console.log("Datos del empleado:", data);
  };

  if (loading) {
    return <p>Cargando empleado...</p>;
  }

  if (error) {
    return <p>{error}</p>;
  }

  // ==========================================
  // FORMULARIO
  // ==========================================

  return (
    <div>
      <h1>Información del empleado</h1>

      <form onSubmit={handleSubmit(onSubmit)}>
        {/* ========================================== */}
        {/* IDENTIFICACIÓN */}
        {/* ========================================== */}

        <section>
          <h2>Identificación</h2>

          <div>
            <label htmlFor="codEmp">Código empleado</label>
            <input
              id="codEmp"
              type="number"
              {...register("codEmp", {
                valueAsNumber: true,
              })}
              readOnly
            />
          </div>

          <div>
            <label htmlFor="nomEmp">Nombre</label>
            <input id="nomEmp" type="text" {...register("nomEmp")} />
          </div>

          <div>
            <label htmlFor="cedEmp">Cédula</label>
            <input id="cedEmp" type="text" {...register("cedEmp")} />
          </div>

          <div>
            <label htmlFor="carnet">Carnet</label>
            <input id="carnet" type="text" {...register("carnet")} />
          </div>

          <div>
            <label htmlFor="codNac">Código nacionalidad</label>
            <input id="codNac" type="text" {...register("codNac")} />
          </div>

          <div>
            <label htmlFor="codCar">Código cargo</label>
            <input id="codCar" type="text" {...register("codCar")} />
          </div>
        </section>

        {/* ========================================== */}
        {/* CONTACTO */}
        {/* ========================================== */}

        <section>
          <h2>Contacto</h2>

          <div>
            <label htmlFor="dirEmp">Dirección</label>
            <input id="dirEmp" type="text" {...register("dirEmp")} />
          </div>

          <div>
            <label htmlFor="telEmp">Teléfono</label>
            <input id="telEmp" type="text" {...register("telEmp")} />
          </div>

          <div>
            <label htmlFor="celEmp">Celular</label>
            <input id="celEmp" type="text" {...register("celEmp")} />
          </div>

          <div>
            <label htmlFor="emaEmp">Correo electrónico</label>
            <input id="emaEmp" type="email" {...register("emaEmp")} />
          </div>
        </section>

        {/* ========================================== */}
        {/* FECHAS */}
        {/* ========================================== */}

        <section>
          <h2>Fechas</h2>

          <div>
            <label htmlFor="fecNac">Fecha de nacimiento</label>

            <input id="fecNac" type="date" {...register("fecNac")} />
          </div>

          <div>
            <label htmlFor="fecIng">Fecha de ingreso</label>

            <input id="fecIng" type="date" {...register("fecIng")} />
          </div>

          <div>
            <label htmlFor="fecSal">Fecha de salida</label>

            <input id="fecSal" type="date" {...register("fecSal")} />
          </div>

          <div>
            <label htmlFor="motSal">Motivo de salida</label>

            <input id="motSal" type="text" {...register("motSal")} />
          </div>
        </section>

        {/* ========================================== */}
        {/* DATOS LABORALES */}
        {/* ========================================== */}

        <section>
          <h2>Información laboral</h2>

          <div>
            <label htmlFor="codDep">Código departamento</label>

            <input
              id="codDep"
              type="number"
              {...register("codDep", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="codHor">Código horario</label>

            <input
              id="codHor"
              type="number"
              {...register("codHor", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="carEmp">Cargo</label>

            <input id="carEmp" type="text" {...register("carEmp")} />
          </div>

<div>
            <label htmlFor="tipEmp">Tipo empleado</label>

            <input
              id="tipEmp"
              type="number"
              {...register("tipEmp", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="disEmp">Discapacidad / condición</label>

            <input id="disEmp" type="text" {...register("disEmp")} />
          </div>
        </section>

        {/* ========================================== */}
        {/* NÓMINA */}
        {/* ========================================== */}

        <section>
          <h2>Información de nómina</h2>

          <div>
            <label htmlFor="sueEmp">Sueldo</label>

            <input
              id="sueEmp"
              type="number"
              step="0.01"
              {...register("sueEmp", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="venEmp">Vencimiento</label>

            <input
              id="venEmp"
              type="number"
              {...register("venEmp", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="tipNom">Tipo de nómina</label>

            <input
              id="tipNom"
              type="number"
              {...register("tipNom", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="tipPag">Tipo de pago</label>

            <input
              id="tipPag"
              type="number"
              {...register("tipPag", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="noNomina">Número de nómina</label>

            <input
              id="noNomina"
              type="number"
              {...register("noNomina", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="cuoPre">Cuota préstamo</label>

            <input
              id="cuoPre"
              type="number"
              step="0.01"
              {...register("cuoPre", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="balEmp">Balance empleado</label>

            <input
              id="balEmp"
              type="number"
              step="0.01"
              {...register("balEmp", {
                valueAsNumber: true,
              })}
            />
          </div>
        </section>

        {/* ========================================== */}
        {/* INFORMACIÓN BANCARIA */}
        {/* ========================================== */}

        <section>
          <h2>Información bancaria</h2>

          <div>
            <label htmlFor="refEmp">Referencia</label>

            <input id="refEmp" type="text" {...register("refEmp")} />
          </div>

          <div>
            <label htmlFor="cueBan">Cuenta bancaria</label>

            <input id="cueBan" type="text" {...register("cueBan")} />
          </div>

          <div>
            <label htmlFor="codAlm">Código almacén</label>

            <input
              id="codAlm"
              type="number"
              {...register("codAlm", {
                valueAsNumber: true,
              })}
            />
          </div>
        </section>

        {/* ========================================== */}
        {/* SEGURIDAD SOCIAL */}
        {/* ========================================== */}

        <section>
          <h2>Seguridad social</h2>

          <div>
            <label htmlFor="sinAfp">Sin AFP</label>

            <input
              id="sinAfp"
              type="number"
              {...register("sinAfp", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="sinArs">Sin ARS</label>

            <input
              id="sinArs"
              type="number"
              {...register("sinArs", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="sinIsr">Sin ISR</label>

            <input
              id="sinIsr"
              type="number"
              {...register("sinIsr", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="empMec">Código mecánico</label>

            <input
              id="empMec"
              type="number"
              {...register("empMec", {
                valueAsNumber: true,
              })}
            />
          </div>

          <div>
            <label htmlFor="vacEmp">Vacaciones</label>

            <input
              id="vacEmp"
              type="number"
              {...register("vacEmp", {
                valueAsNumber: true,
              })}
            />
          </div>
        </section>

        {/* ========================================== */}
        {/* ACCESO AL SISTEMA */}
        {/* ========================================== */}

        <section>
          <h2>Acceso al sistema</h2>

          <div>
            <label htmlFor="nomUsu">Usuario</label>

            <input id="nomUsu" type="text" {...register("nomUsu")} />
          </div>

          <div>
            <label htmlFor="pantalla">Pantalla</label>

            <input
              id="pantalla"
              type="number"
              {...register("pantalla", {
                valueAsNumber: true,
              })}
            />
          </div>
        </section>

        {/* ========================================== */}
        {/* OTROS DATOS */}
        {/* ========================================== */}

        <section>
          <h2>Otros datos</h2>

          <div>
            <label htmlFor="nulo">Estado / Nulo</label>

            <input
              id="nulo"
              type="number"
              {...register("nulo", {
                valueAsNumber: true,
              })}
            />
          </div>
        </section>

        {/* ========================================== */}
        {/* BOTONES */}
        {/* ========================================== */}

        <div>
          <Access code={500} capability="modify"><button type="submit">Guardar cambios</button></Access>

          <button type="button">Cancelar</button>
        </div>
      </form>
    </div>
  );
}

export default EmpProfile;
