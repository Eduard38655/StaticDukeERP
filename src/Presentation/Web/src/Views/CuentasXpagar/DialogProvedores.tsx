import { FiTruck } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";

interface DialogProvedoresProps {
  setShowDialogoProveedor: (show: boolean) => void;
}

function DialogProvedores({ setShowDialogoProveedor }: DialogProvedoresProps) {
  const cerrar = () => setShowDialogoProveedor(false);

  return (
    <AppDialog
      open
      tone="info"
      icon={<FiTruck />}
      title="Seleccionar suplidor"
      description="Busca el suplidor asociado al registro."
      onClose={cerrar}
      footer={
        <button type="button" className="btn btn-secondary" onClick={cerrar}>
          Cerrar
        </button>
      }
    >
      <p className="py-6 text-center text-sm text-muted-foreground">
        La búsqueda de suplidores todavía no está disponible.
      </p>
    </AppDialog>
  );
}

export default DialogProvedores;
