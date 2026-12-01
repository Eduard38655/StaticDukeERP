import { useEffect, useId, useRef, type ReactNode, type RefObject } from "react";
import { FiX } from "react-icons/fi";

export type TonoDialogo = "primary" | "info" | "success" | "warning" | "danger";

interface AppDialogProps {
  title: string;
  description?: string;
  icon?: ReactNode;
  tone?: TonoDialogo;
  size?: "sm" | "md" | "lg" | "xl";
  onClose: () => void;
  // Modo controlado: el diálogo se abre como modal mientras `open` sea true.
  open?: boolean;
  // Modo imperativo: el padre llama a `dialogRef.current.showModal()`.
  dialogRef?: RefObject<HTMLDialogElement | null>;
  closeDisabled?: boolean;
  footer?: ReactNode;
  children: ReactNode;
}

const anchos = {
  sm: "w-[min(100%-2rem,28rem)]",
  md: "w-[min(100%-2rem,36rem)]",
  lg: "w-[min(100%-2rem,52rem)]",
  xl: "w-[min(100%-2rem,72rem)]",
};

export function AppDialog({
  title,
  description,
  icon,
  tone = "primary",
  size = "md",
  onClose,
  open,
  dialogRef,
  closeDisabled = false,
  footer,
  children,
}: AppDialogProps) {
  const refInterno = useRef<HTMLDialogElement | null>(null);
  const tituloId = useId();

  useEffect(() => {
    const dialogo = refInterno.current;
    if (!dialogo || open === undefined) return;

    if (open && !dialogo.open) dialogo.showModal();
    if (!open && dialogo.open) dialogo.close();
  }, [open]);

  return (
    <dialog
      ref={(nodo) => {
        refInterno.current = nodo;
        if (dialogRef) dialogRef.current = nodo;
      }}
      data-tone={tone}
      className={`app-dialog ${anchos[size]}`}
      aria-labelledby={tituloId}
      onCancel={(event) => {
        event.preventDefault();
        if (!closeDisabled) onClose();
      }}
    >
      <header className="app-dialog-header">
        {icon ? (
          <span className="app-dialog-icon" aria-hidden="true">
            {icon}
          </span>
        ) : null}
        <div className="min-w-0 flex-1">
          <h2 id={tituloId} className="app-dialog-title">
            {title}
          </h2>
          {description ? (
            <p className="app-dialog-description">{description}</p>
          ) : null}
        </div>
        <button
          type="button"
          className="app-dialog-close"
          onClick={onClose}
          disabled={closeDisabled}
          aria-label="Cerrar"
        >
          <FiX aria-hidden="true" />
        </button>
      </header>

      <div className="app-dialog-body">{children}</div>

      {footer ? <footer className="app-dialog-footer">{footer}</footer> : null}
    </dialog>
  );
}
