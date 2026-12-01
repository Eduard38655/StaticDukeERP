import { Access } from "@/modules/security/PermissionAccess";
import { useRef, useState } from "react";
import { FiEdit2, FiTrash2 } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import DialogDeleteClient from "../clientes/DialogDelete";
import type { PaginaInventory } from "@/api/Inventory";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";

interface InventoryContentProps {
  inventory: PaginaInventory | null;
}

function InventoryContent({ inventory }: InventoryContentProps) {
  const [selectedProduct, setSelectedProduct] = useState<number | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const navigate = useNavigate();
  const items = inventory?.items ?? [];
  const cards = useCardsLayout("lg");

  const onOpen = (productId: number) => {
    setSelectedProduct(productId);
    dialogRef.current?.showModal();
  };

  const onClose = () => dialogRef.current?.close();

  return (
    <>
      <DialogDeleteClient
        ChoosenId={selectedProduct}
        dialogRef={dialogRef}
        onClose={onClose}
      />
      {items.length === 0 ? (
        <p className="px-6 py-16 text-center text-sm text-muted-foreground">
          No hay productos para mostrar.
        </p>
      ) : (
        <ResponsiveTable cardsBelow="lg" wrapperClassName="" className="text-[13px]">
          <thead>
            <tr>
              <th scope="col">Código</th>
              <th scope="col">Producto</th>
              <th scope="col">Existencia</th>
              <th scope="col">Precio</th>
              <th scope="col">SKU</th>
              <th scope="col">Departamento</th>
              <th scope="col">Disponibilidad</th>
              <th className="text-right" scope="col">Acciones</th>
            </tr>
          </thead>
          <tbody>
            {items.map((item) => {
              const disponible = Number(item.exiPro) > 0;

              return (
                <tr key={item.codPro}>
                  <td data-card="hide" className="font-mono text-xs text-muted-foreground">{item.codPro}</td>
                  <td data-card="title" className="font-medium text-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{item.codPro}</span> : null}{item.desPro}</td>
                  <td>{disponible ? item.exiPro : 0}</td>
                  <td>{item.cosPro}</td>
                  <td className="text-muted-foreground">{item.barPro}</td>
                  <td className="text-muted-foreground">{item.desDep}</td>
                  <td>
                    <span className={disponible ? "text-emerald-700" : "text-red-600"}>
                      {disponible ? "Disponible" : "Agotado"}
                    </span>
                  </td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <Access capability="modify"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary active:bg-primary/10 pointer-coarse:size-11"
                        onClick={() => navigate(`/inventario/editar/${item.codPro}`)}
                        aria-label={`Editar ${item.desPro}`}
                        title="Editar"
                      >
                        <FiEdit2 aria-hidden="true" />
                      </button></Access>
                      <Access capability="cancel"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive active:bg-red-50 pointer-coarse:size-11"
                        onClick={() => onOpen(item.codPro)}
                        aria-label={`Eliminar ${item.desPro}`}
                        title="Eliminar"
                      >
                        <FiTrash2 aria-hidden="true" />
                      </button></Access>
                    </div>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </ResponsiveTable>
      )}
    </>
  );
}

export default InventoryContent;
