import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useMemo, useRef, useState } from "react";
import { FiEdit2, FiPlus, FiTrash2 } from "react-icons/fi";
import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import type { BankAccount } from "@/api/Banks";
import { useBanksStore } from "@/store/UseBanksStore";
import Pagination from "../clientes/Pagination";
import EditBanks from "./Dialog";
import NewAccount from "../NewAccount";
import DeleteInfo from "./DeleteInfo";

import type {
  NewAccountFormData,
  EditBankFormData,
} from "@/Types/Banks/banks.types";

const formatoMoneda = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
  minimumFractionDigits: 2,
});

function CuentaRow({
  cuenta,
  onEdit,
  onOpen,
}: {
  cuenta: BankAccount;
  onEdit: (cuenta: BankAccount) => void;
  onOpen: (id: number, title: string) => void;
}) {
  return (
    <tr>
      <td className="font-mono text-xs text-muted-foreground">
        {cuenta.codcue}
      </td>

      <td className="font-medium text-foreground">{cuenta.numcue.trim()}</td>

      <td>{cuenta.descue.trim()}</td>

      <td>{cuenta.tipcue}</td>

      <td className="text-right font-medium">
        {formatoMoneda.format(cuenta.balini)}
      </td>

      <td className="text-right">
        <div className="flex items-center justify-end gap-2">
          <Access code={400} capability="modify"><button
            type="button"
            className="grid size-9 place-items-center rounded-lg border pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            onClick={() => onEdit(cuenta)}
            aria-label={`Editar cuenta ${cuenta.numcue.trim()}`}
            title="Editar"
          >
            <FiEdit2 aria-hidden="true" />
          </button></Access>

          <Access code={400} capability="cancel"><button
            type="button"
            className="grid size-9 place-items-center rounded-lg border pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
            onClick={() => onOpen(cuenta.codcue ?? 0, "Eliminar Cuenta")}
            aria-label={`Eliminar cuenta ${cuenta.numcue.trim()}`}
            title="Eliminar"
          >
            <FiTrash2 aria-hidden="true" />
          </button></Access>
        </div>
      </td>
    </tr>
  );
}

function BanksView() {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const cargarBancos = useBanksStore((state) => state.CargarBanks);

  const datos = useBanksStore((state) => state.datos);

  const error = useBanksStore((state) => state.error);

  const cargando = useBanksStore((state) => state.loading);

  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");

  //
  // BANCO
  //

  const [selectedBank, setSelectedBank] = useState<EditBankFormData | null>(
    null,
  );

  const [showBankDialog, setShowBankDialog] = useState(false);

  //
  // CUENTA
  //

  const [selectedAccount, setSelectedAccount] =
    useState<NewAccountFormData | null>(null);

  const [showAccountDialog, setShowAccountDialog] = useState(false);

  useEffect(() => {
    void cargarBancos(search, page, 10);
  }, [cargarBancos, page, search]);

  //
  // TOTALES (página actual)
  //

  const totales = useMemo(() => {
    const items = datos?.items ?? [];

    return items.reduce(
      (acumulado, grupo) => ({
        bancos: acumulado.bancos + 1,
        saldo: acumulado.saldo + grupo.balance.saldoAcumuladoBanco,
        credito: acumulado.credito + grupo.balance.totalCredito,
        debito: acumulado.debito + grupo.balance.totalDebito,
      }),
      { bancos: 0, saldo: 0, credito: 0, debito: 0 },
    );
  }, [datos]);

  //
  // EDITAR BANCO
  //

  const handleOpenBankDialog = (bank: EditBankFormData) => {
    setSelectedBank(bank);
    setShowBankDialog(true);
  };

  const handleCloseBankDialog = () => {
    setShowBankDialog(false);
    setSelectedBank(null);
  };

  //
  // AGREGAR CUENTA
  //

  const handleAddAccount = (codban: number) => {
    setSelectedAccount({
      codcue: 0,
      numcue: "",
      codban,
      descue: "",
      dircue: "",
      telcue: "",
      gercue: "",
      ultche: 0,
      balini: 0,
      fecini: new Date(),
      forche: 0,
      tipcue: 0,
      nulo: 0,
      cuecon: "",
      codtar: null,
      cuenta: null,
      orden: 1,
      fornom: 1,
      cuepri: "",
    });

    setShowAccountDialog(true);
  };

  //
  // EDITAR CUENTA
  //

  const handleEditAccount = (cuenta: BankAccount) => {
    setSelectedAccount({
      codcue: cuenta.codcue,
      numcue: cuenta.numcue?.trim() ?? "",
      codban: cuenta.codban,
      descue: cuenta.descue?.trim() ?? "",
      dircue: cuenta.dircue?.trim() ?? "",
      telcue: cuenta.telcue?.trim() ?? "",
      gercue: cuenta.gercue?.trim() ?? "",
      ultche: cuenta.ultche,
      balini: cuenta.balini,
      fecini: cuenta.fecini,
      forche: cuenta.forche,
      tipcue: cuenta.tipcue,
      nulo: cuenta.nulo,
      cuecon: cuenta.cuecon?.trim() ?? "",
      codtar: cuenta.codtar ?? null,
      cuenta: cuenta.cuenta ?? null,
      orden: cuenta.orden ?? null,
      fornom: cuenta.fornom ?? null,
      cuepri: cuenta.cuepri ?? null,
    });

    setShowAccountDialog(true);
  };

  //
  // CERRAR CUENTA
  //

  const handleCloseAccountDialog = () => {
    setShowAccountDialog(false);
    setSelectedAccount(null);
  };

  //
  // ELIMINAR CUENTA
  //

  const [selectedProduct, setSelectedProduct] = useState<{
    id: number | null;
    title: string;
  } | null>(null);

  const onOpen = (productId: number, title: string) => {
    setSelectedProduct({ id: productId, title: title });
    dialogRef.current?.showModal();
  };

  const onClose = () => dialogRef.current?.close();

  const refrescar = () => void cargarBancos(search, page, 10);

  return (
    <>
      <DeleteInfo
        id={selectedProduct?.id ?? null}
        title={selectedProduct?.title ?? ""}
        dialogRef={dialogRef}
        onClose={onClose}
        onSaved={refrescar}
      />
      <EntityPage
        context="Tesorería"
        title="Bancos"
        description="Consulta los bancos y sus cuentas asociadas."
        count={datos?.totalItems ?? 0}
        countLabel="bancos"
        search={search}
        searchPlaceholder="Buscar banco o cuenta..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        action={
          <Access capability="create"><button
            type="button"
            onClick={() => {
              setSelectedBank(null);
              setShowBankDialog(true);
            }}
            className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground"
          >
            <FiPlus aria-hidden="true" /> Nuevo banco
          </button></Access>
        }
        footer={
          <Pagination
            page={page}
            totalPages={datos?.totalPages || 1}
            totalItems={datos?.totalItems ?? 0}
            currentItems={datos?.items.length ?? 0}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="bancos"
          />
        }
      >
        {error ? (
          <div className="p-4">
            <ErrorNotice error={error} onRetry={() => void refrescar()} retrying={cargando} />
          </div>
        ) : cargando ? (
          <ListSkeleton rows={4} label="Cargando bancos..." />
        ) : !datos || datos.items.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            No hay bancos para mostrar.
          </p>
        ) : (
          <div className="divide-y divide-border">
            <div className="grid grid-cols-2 gap-3 p-4 sm:gap-4 sm:p-6 lg:grid-cols-4">
              <div className="min-w-0 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
                <p className="text-sm font-medium text-muted-foreground">
                  Bancos en esta página
                </p>
                <p className="mt-2 break-words text-lg font-semibold tracking-[-0.02em] tabular-nums sm:mt-3 sm:text-2xl text-foreground">
                  {totales.bancos}
                </p>
              </div>

              <div className="min-w-0 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
                <p className="text-sm font-medium text-muted-foreground">
                  Saldo total
                </p>
                <p className="mt-2 break-words text-lg font-semibold tracking-[-0.02em] tabular-nums sm:mt-3 sm:text-2xl text-foreground">
                  {formatoMoneda.format(totales.saldo)}
                </p>
              </div>

              <div className="min-w-0 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
                <p className="text-sm font-medium text-muted-foreground">
                  Crédito total
                </p>
                <p className="mt-2 break-words text-lg font-semibold tracking-[-0.02em] tabular-nums sm:mt-3 sm:text-2xl text-emerald-700">
                  {formatoMoneda.format(totales.credito)}
                </p>
              </div>

              <div className="min-w-0 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
                <p className="text-sm font-medium text-muted-foreground">
                  Débito total
                </p>
                <p className="mt-2 break-words text-lg font-semibold tracking-[-0.02em] tabular-nums sm:mt-3 sm:text-2xl text-red-700">
                  {formatoMoneda.format(totales.debito)}
                </p>
              </div>
            </div>

            {datos.items.map((grupo) => {
              const banco = grupo.banco[0];

              return (
                <article
                  key={banco?.codban ?? "sin-banco"}
                  className="p-5 sm:p-6"
                >
                  <div className="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
                    <div>
                      <p className="font-mono text-xs text-muted-foreground">
                        Banco #{banco?.codban ?? "-"}
                      </p>

                      <h2 className="mt-1 text-lg font-semibold text-foreground">
                        {banco?.desban?.trim() || "Banco sin descripción"}
                      </h2>

                      <p className="mt-1 text-sm text-muted-foreground">
                        RNC: {banco?.rncban || "No registrado"}
                      </p>
                    </div>

                    <div className="flex flex-col items-start gap-3 lg:items-end">
                      <dl className="grid grid-cols-2 gap-x-6 gap-y-2 text-sm sm:grid-cols-4">
                        <div>
                          <dt className="text-muted-foreground">Cuentas</dt>

                          <dd className="font-semibold text-foreground">
                            {grupo.cuentas.length}
                          </dd>
                        </div>

                        <div>
                          <dt className="text-muted-foreground">Saldo</dt>

                          <dd className="font-semibold text-foreground">
                            {formatoMoneda.format(
                              grupo.balance.saldoAcumuladoBanco,
                            )}
                          </dd>
                        </div>

                        <div>
                          <dt className="text-muted-foreground">Crédito</dt>

                          <dd className="font-semibold text-emerald-700">
                            {formatoMoneda.format(grupo.balance.totalCredito)}
                          </dd>
                        </div>

                        <div>
                          <dt className="text-muted-foreground">Débito</dt>

                          <dd className="font-semibold text-red-700">
                            {formatoMoneda.format(grupo.balance.totalDebito)}
                          </dd>
                        </div>
                      </dl>

                      <div className="flex items-center gap-2 lg:justify-end">
                        <Access capability="modify"><button
                          type="button"
                          className="grid size-8 place-items-center rounded-lg border pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                          onClick={() =>
                            handleOpenBankDialog({
                              codban: banco?.codban ?? 0,
                              desban: banco?.desban?.trim() ?? "",
                              rncban: banco?.rncban ?? null,
                              nulo: banco?.nulo ?? 0,
                            })
                          }
                          aria-label={`Editar banco ${banco?.desban?.trim() ?? ""}`}
                          title="Editar banco"
                        >
                          <FiEdit2 aria-hidden="true" />
                        </button></Access>

                        <Access capability="cancel"><button
                          type="button"
                          className="grid size-8 place-items-center rounded-lg border pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                          onClick={() =>
                            onOpen(banco?.codban ?? 0, "Eliminar Banco")
                          }
                          aria-label={`Eliminar banco ${banco?.desban?.trim() ?? ""}`}
                          title="Eliminar banco"
                        >
                          <FiTrash2 aria-hidden="true" />
                        </button></Access>

                        <Access code={400} capability="create"><button
                          type="button"
                          className="inline-flex items-center gap-2 rounded-lg border border-border bg-card px-2.5 py-1.5 text-xs font-semibold text-foreground transition hover:bg-muted pointer-coarse:min-h-11 pointer-coarse:px-3.5 pointer-coarse:text-sm"
                          onClick={() => handleAddAccount(banco?.codban ?? 0)}
                        >
                          <FiPlus aria-hidden="true" /> Agregar cuenta
                        </button></Access>
                      </div>
                    </div>
                  </div>

                  {grupo.cuentas.length === 0 ? (
                    <p className="mt-5 text-sm text-muted-foreground">
                      Este banco no tiene cuentas activas.
                    </p>
                  ) : (
                    <div className="mt-5 rounded-xl border border-border">
                      <ResponsiveTable wrapperClassName="overflow-x-auto rounded-xl" className="w-full text-[13px]">
                        <thead>
                          <tr>
                            <th>Código</th>
                            <th>Número</th>
                            <th>Descripción</th>
                            <th>Tipo</th>
                            <th className="text-right">Balance inicial</th>
                            <th className="text-right">Acciones</th>
                          </tr>
                        </thead>

                        <tbody>
                          {grupo.cuentas.map((cuenta) => (
                            <CuentaRow
                              key={cuenta.codcue}
                              cuenta={cuenta}
                              onEdit={handleEditAccount}
                              onOpen={onOpen}
                            />
                          ))}
                        </tbody>
                      </ResponsiveTable>
                    </div>
                  )}

                  <div className="mt-4 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted-foreground">
                    <span>Tipos de cuenta: {grupo.tiposCuentas.length}</span>

                    <span>Monedas disponibles: {grupo.monedas.length}</span>
                  </div>
                </article>
              );
            })}
          </div>
        )}

        {/* EDITAR BANCO */}

        {showBankDialog && (
          <EditBanks
            Show={showBankDialog}
            onClose={handleCloseBankDialog}
            onSaved={refrescar}
            data={selectedBank}
            title={
              selectedBank?.codban && selectedBank.codban > 0
                ? "Editar Banco"
                : "Nuevo Banco"
            }
          />
        )}

        {/* AGREGAR / EDITAR CUENTA */}

        {showAccountDialog && (
          <NewAccount
            Show={showAccountDialog}
            onClose={handleCloseAccountDialog}
            onSaved={refrescar}
            data={selectedAccount}
            title={
              selectedAccount?.codcue && selectedAccount.codcue > 0
                ? "Editar Cuenta"
                : "Agregar Cuenta"
            }
          />
        )}
      </EntityPage>
    </>
  );
}

export default BanksView;
