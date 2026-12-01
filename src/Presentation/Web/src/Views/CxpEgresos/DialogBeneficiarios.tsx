import { useEffect, useState } from "react";
import { FiUserCheck } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { getCxpBeneficiarios } from "@/api/cxpApi";
import type { CxcBeneficiario } from "@/Types/cxp";

interface DialogBeneficiariosProps {
  onClose: () => void;
  onSelect: (beneficiario: CxcBeneficiario) => void;
}

function DialogBeneficiarios({
  onClose,
  onSelect,
}: DialogBeneficiariosProps) {
  const [beneficiarios, setBeneficiarios] = useState<CxcBeneficiario[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void getCxpBeneficiarios(controller.signal)
      .then(setBeneficiarios)
      .catch((loadError: unknown) => {
        if (!controller.signal.aborted) {
          setError(
            loadError instanceof Error
              ? loadError.message
              : "No se pudieron cargar los beneficiarios.",
          );
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  return (
    <AppDialog
      open
      size="lg"
      icon={<FiUserCheck />}
      title="Seleccionar beneficiario"
      description="Beneficiarios disponibles registrados en el sistema."
      onClose={onClose}
    >
      {error ? (
        <p role="alert" className="empleados-error">{error}</p>
      ) : loading ? (
        <p role="status">Cargando beneficiarios...</p>
      ) : beneficiarios.length === 0 ? (
        <p>No hay beneficiarios registrados.</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="min-w-[480px] text-[13px]">
            <thead>
              <tr>
                <th scope="col">Código</th>
                <th scope="col">Beneficiario</th>
                <th scope="col">Estado</th>
                <th scope="col">Acción</th>
              </tr>
            </thead>
            <tbody>
              {beneficiarios.map((beneficiario) => (
                <tr key={beneficiario.codben}>
                  <td>{beneficiario.codben}</td>
                  <td>{beneficiario.nomben}</td>
                  <td>{beneficiario.nulo === 0 ? "Activo" : "Inactivo"}</td>
                  <td>
                    <button
                      type="button"
                      className="btn btn-secondary"
                      onClick={() => onSelect(beneficiario)}
                    >
                      Seleccionar
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </AppDialog>
  );
}

export default DialogBeneficiarios;
