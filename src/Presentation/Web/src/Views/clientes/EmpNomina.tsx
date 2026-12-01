import type { EmpleadoDetalle } from "@/api/Empleados";

interface EmpNominaProps {
  findUser: (employeeId: number) => Promise<void>;
  employee: EmpleadoDetalle;
}

function EmpNomina({ employee }: EmpNominaProps) {
  return (
    <div>
      <form>
        {/* ================================= */}
        {/* HORARIO */}
        {/* ================================= */}

        <div>
          <h2>Horario</h2>

          {employee.horario ? (
            <div>
              <p>
                <strong>Descripción:</strong> {employee.horario.desHor}
              </p>

              <p>
                <strong>Entrada mañana:</strong> {employee.horario.entMan}
              </p>

              <p>
                <strong>Salida mañana:</strong> {employee.horario.salMan}
              </p>

              <p>
                <strong>Entrada tarde:</strong> {employee.horario.entTar}
              </p>

              <p>
                <strong>Salida tarde:</strong> {employee.horario.salTar}
              </p>
            </div>
          ) : (
            <p>El empleado no tiene horario asignado.</p>
          )}
        </div>

        {/* ================================= */}
        {/* DETALLE DE NÓMINA */}
        {/* ================================= */}

        <div>
          <h2>Detalle de nómina</h2>

          {employee.detallesNomina.length > 0 ? (
            employee.detallesNomina.map((detalle) => (
              <div key={detalle.numReg}>
                <p>
                  <strong>Monto:</strong> {detalle.monNom}
                </p>

                <p>
                  <strong>Número de nómina:</strong> {detalle.numNom}
                </p>

                <p>
                  <strong>Registro:</strong> {detalle.numReg}
                </p>

                <p>
                  <strong>Cheque:</strong> {detalle.numChe ?? "Sin cheque"}
                </p>

                <hr />
              </div>
            ))
          ) : (
            <p>No hay detalles de nómina.</p>
          )}
        </div>
      </form>
    </div>
  );
}

export default EmpNomina;
