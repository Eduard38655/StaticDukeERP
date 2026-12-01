import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";

import { useBanksStore } from "@/store/UseBanksStore";

import Pagination from "../clientes/Pagination";
import ManageTargetasDialog from "./ManageTargetasDialog";
import DeleteInfo from "./DeleteInfo";

import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";

export type TargetaData = {
  codtar: number;
  destar: string | null;
  nulo: number;
};

type DeleteTargetaData = {
  id: number;
  title: string;
};

function Targetas() {
  // 
  // STORE
  // 

  const cards = useBanksStore((state) => state.cards);

  const cargando = useBanksStore((state) => state.loading);

  const CargarTargetas = useBanksStore((state) => state.CargarTargetas);

  // 
  // PAGINACIÓN
  // 

  const [search, setSearch] = useState("");

  const [page, setPage] = useState(1);

  const pageSize = 10;

  // 
  // DIALOG TARJETA
  // 

  const [showDialog, setShowDialog] = useState(false);

  const [selectedTargeta, setSelectedTargeta] = useState<TargetaData | null>(
    null,
  );

  // 
  // DIALOG ELIMINAR
  // 

  const dialogRef = useRef<HTMLDialogElement>(null);

  const [selectedDelete, setSelectedDelete] =
    useState<DeleteTargetaData | null>(null);

  // 
  // CARGAR TARJETAS
  // 

  useEffect(() => {
    void CargarTargetas(search, page, pageSize);
  }, [search, page, CargarTargetas]);

  // 
  // NUEVA TARJETA
  // 

  const handleNewTargeta = () => {
    setSelectedTargeta(null);

    setShowDialog(true);
  };

  // 
  // EDITAR TARJETA
  // 

  const handleOpenTargetaDialog = (data: TargetaData) => {
    setSelectedTargeta(data);

    setShowDialog(true);
  };

  // 
  // CERRAR DIALOG TARJETA
  // 

  const handleCloseTargetaDialog = () => {
    setShowDialog(false);

    setSelectedTargeta(null);
  };

  // 
  // ABRIR DIALOG ELIMINAR
  // 

  const onOpenDelete = (id: number, title: string) => {
    setSelectedDelete({
      id,
      title,
    });

    dialogRef.current?.showModal();
  };

  // 
  // CERRAR DIALOG ELIMINAR
  // 

  const onCloseDelete = () => {
    dialogRef.current?.close();

    setSelectedDelete(null);
  };

  return (
    <>
      {/* 
          DIALOG ELIMINAR
       */}

      <DeleteInfo
        id={selectedDelete?.id ?? null}
        title={selectedDelete?.title ?? ""}
        dialogRef={dialogRef}
        onClose={onCloseDelete}
      />

      {/* 
          PÁGINA
       */}

      <EntityPage
        context="Tesorería"
        title="Tarjetas"
        description="Consulta las tarjetas registradas."
        count={cards?.totalItems ?? 0}
        countLabel="tarjetas"
        search={search}
        searchPlaceholder="Buscar tarjeta..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        footer={
          <Pagination
            page={page}
            totalPages={cards?.totalPages || 1}
            totalItems={cards?.totalItems ?? 0}
            currentItems={cards?.items.length ?? 0}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="tarjetas"
          />
        }
      >
        {/* 
            BOTÓN NUEVA TARJETA
         */}

        <div className="flex justify-end px-4 py-4 sm:px-5">
          <Access code={403} capability="create"><button
            type="button"
            className="btn btn-primary"
            onClick={handleNewTargeta}
          >
            Nueva Tarjeta
          </button></Access>
        </div>

        {/* 
            TABLA
         */}

        <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="table table-zebra w-full">
            <thead>
              <tr>
                <th>Código</th>
                <th>Descripción</th>
                <th>Estado</th>
                <th>Acciones</th>
              </tr>
            </thead>

            <tbody>
              {cargando ? (
                <tr>
                  <td colSpan={4} className="text-center">
                    Cargando tarjetas...
                  </td>
                </tr>
              ) : !cards || cards.items.length === 0 ? (
                <tr>
                  <td colSpan={4} className="text-center">
                    No hay tarjetas para mostrar.
                  </td>
                </tr>
              ) : (
                cards.items.map((item) => (
                  <tr key={item.codtar}>
                    <td>{item.codtar}</td>

                    <td>{item.destar}</td>

                    <td>{item.nulo === 0 ? "Activa" : "Inactiva"}</td>

                    <td className="whitespace-nowrap">
                      <div className="flex flex-wrap items-center gap-2">
                      <Access code={403} capability="modify"><button
                        type="button"
                        className="btn btn-sm btn-primary"
                        onClick={() => handleOpenTargetaDialog(item)}
                      >
                        Editar
                      </button></Access>

                      <button
                        type="button"
                        className="btn btn-sm btn-danger"
                        onClick={() =>
                          onOpenDelete(item.codtar, "Eliminar Tarjeta")
                        }
                      >
                        Eliminar
                      </button>
                      </div>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
        </ResponsiveTable>

        {/* 
            DIALOG AGREGAR / EDITAR
         */}

        {showDialog && (
          <ManageTargetasDialog
            Show={showDialog}
            onClose={handleCloseTargetaDialog}
            data={selectedTargeta}
            title={selectedTargeta ? "Editar Tarjeta" : "Nueva Tarjeta"}
          />
        )}
      </EntityPage>
    </>
  );
}

export default Targetas;
