import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useForm, type SubmitHandler } from "react-hook-form";
import { FiEdit2, FiPlus, FiRefreshCw, FiXCircle } from "react-icons/fi";
import { Access } from "@/modules/security/PermissionAccess";
import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import Pagination from "@/Views/clientes/Pagination";
import { getAccountTypes, getBankAccounts } from "@/api/Banks";
import { getAccountingAccounts } from "@/modules/salesReturns/salesReturnApi";
import { useAppStore } from "@/store/useAppStore";
import { useCajaChicaStore } from "@/store/useCajaChicaStore";
import type {
  GastoCajaChica,
  GastoCajaChicaInput,
  GastoElegibleCajaChica,
  ReposicionCajaChicaInput,
} from "@/modules/cajaChica/cajaChicaApi";

const money = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
});

const dateText = (date: Date) => new Intl.DateTimeFormat("es-DO").format(date);

function GastoDialog({
  gasto,
  onClose,
  onSaved,
}: {
  gasto: GastoCajaChica | null;
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const session = useAppStore((state) => state.sesion);
  const crear = useCajaChicaStore((state) => state.crearGasto);
  const actualizar = useCajaChicaStore((state) => state.actualizarGasto);
  const saving = useCajaChicaStore((state) => state.saving);
  const storeError = useCajaChicaStore((state) => state.error);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const { register, handleSubmit, reset } = useForm<GastoCajaChicaInput>({
    defaultValues: {
      fecreg: new Date().toISOString().slice(0, 10),
      nomsup: "",
      refreg: "",
      totreg: 0,
      codcue: "",
      codcon: 0,
      notreg: "",
      ncfreg: "",
      codusu: Number(session?.employeeCode ?? 0),
      sucursal: 0,
    },
  });

  useEffect(() => {
    reset({
      fecreg:
        gasto?.fecreg.toISOString().slice(0, 10) ??
        new Date().toISOString().slice(0, 10),
      nomsup: gasto?.nomsup ?? "",
      refreg: gasto?.refreg ?? "",
      totreg: gasto?.totreg ?? 0,
      codcue: gasto?.codcue ?? "",
      codcon: gasto?.codcon ?? 0,
      notreg: gasto?.notreg ?? "",
      ncfreg: gasto?.ncfreg ?? "",
      codusu: gasto?.codusu ?? Number(session?.employeeCode ?? 0),
      sucursal: gasto?.sucursal ?? 0,
    });
  }, [gasto, reset, session?.employeeCode]);

  const submit: SubmitHandler<GastoCajaChicaInput> = async (values) => {
    setSubmitError(null);
    if (gasto) await actualizar(gasto.numreg, values);
    else await crear(values);

    const error = useCajaChicaStore.getState().error;
    if (error) {
      setSubmitError(error);
      return;
    }
    await onSaved();
    onClose();
  };

  return (
    <dialog
      open
      className="fixed inset-0 z-50 m-auto w-[min(100%-2rem,44rem)] rounded-lg border border-border bg-card p-6 text-foreground shadow-2xl backdrop:bg-slate-950/50"
    >
      <div className="mb-5 flex items-center justify-between gap-4">
        <h2 className="text-lg font-semibold">
          {gasto ? `Editar gasto ${gasto.numreg}` : "Nuevo gasto menor"}
        </h2>
        <button
          type="button"
          className="btn-icon"
          onClick={onClose}
          aria-label="Cerrar"
        >
          ×
        </button>
      </div>
      <form
        onSubmit={handleSubmit(submit)}
        className="grid gap-4 sm:grid-cols-2"
      >
        <label className="text-sm">
          Fecha
          <input
            type="date"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("fecreg", { required: true })}
          />
        </label>
        <label className="text-sm">
          Beneficiario
          <input
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("nomsup", { required: true })}
          />
        </label>
        <label className="text-sm">
          Referencia
          <input
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("refreg")}
          />
        </label>
        <label className="text-sm">
          Total
          <input
            type="number"
            min="0.01"
            step="0.01"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("totreg", { valueAsNumber: true, min: 0.01 })}
          />
        </label>
        <label className="text-sm">
          Cuenta contable de caja
          <input
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("codcue", { required: true })}
          />
        </label>
        <label className="text-sm">
          Código de concepto
          <input
            type="number"
            min="1"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("codcon", { valueAsNumber: true, min: 1 })}
          />
        </label>
        <label className="text-sm">
          NCF
          <input
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("ncfreg")}
          />
        </label>
        <label className="text-sm">
          Sucursal
          <input
            type="number"
            min="1"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("sucursal", { valueAsNumber: true, min: 1 })}
          />
        </label>
        <label className="text-sm sm:col-span-2">
          Nota
          <textarea
            rows={3}
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("notreg")}
          />
        </label>
        <label className="text-sm">
          Usuario
          <input
            type="number"
            min="1"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("codusu", { valueAsNumber: true, min: 1 })}
          />
        </label>
        {(submitError || storeError) && (
          <p role="alert" className="text-sm text-destructive sm:col-span-2">
            {submitError ?? storeError}
          </p>
        )}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={saving}
          >
            Cerrar
          </button>
          <button type="submit" className="btn btn-primary" disabled={saving}>
            {saving ? "Guardando..." : "Guardar gasto"}
          </button>
        </div>
      </form>
    </dialog>
  );
}

function ReposicionDialog({
  gastos,
  onClose,
  onSaved,
}: {
  gastos: GastoElegibleCajaChica[];
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const session = useAppStore((state) => state.sesion);
  const crear = useCajaChicaStore((state) => state.crearReposicion);
  const saving = useCajaChicaStore((state) => state.saving);
  const storeError = useCajaChicaStore((state) => state.error);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [selected, setSelected] = useState<string[]>([]);
  const [bankAccounts, setBankAccounts] = useState<
    Array<{ value: string; text: string }>
  >([]);
  const [bankTypes, setBankTypes] = useState<
    Array<{ value: string; text: string }>
  >([]);
  const [accountingAccounts, setAccountingAccounts] = useState<
    Array<{ value: string; text: string }>
  >([]);
  const [bankAccount, setBankAccount] = useState("");
  const [bankType, setBankType] = useState("");
  const [debitAccount, setDebitAccount] = useState("");
  const [creditAccount, setCreditAccount] = useState("");
  const [accountingType, setAccountingType] = useState("");
  const selectedExpenses = gastos.filter((gasto) =>
    selected.includes(gasto.numreg),
  );
  const total = selectedExpenses.reduce((sum, gasto) => sum + gasto.totreg, 0);

  useEffect(() => {
    let alive = true;
    void Promise.all([
      getBankAccounts("", 1, 100),
      getAccountTypes("", 1, 100),
      getAccountingAccounts(),
    ])
      .then(([bankPage, typePage, accounts]) => {
        if (!alive) return;
        setBankAccounts(
          bankPage.items
            .flatMap((group) => group.cuentas)
            .map((account) => ({
              value: String(account.codcue),
              text: `${account.numcue.trim()} · ${account.descue.trim()}`,
            })),
        );
        setBankTypes(
          typePage.items.map((type) => ({
            value: String(type.codtip),
            text: type.destip.trim(),
          })),
        );
        setAccountingAccounts(
          accounts.map((account) => ({
            value: account.codigo,
            text: `${account.codigo} · ${account.descripcion}`,
          })),
        );
      })
      .catch((error: unknown) => {
        if (alive)
          setSubmitError(
            error instanceof Error
              ? error.message
              : "No se pudieron cargar los catálogos financieros.",
          );
      });
    return () => {
      alive = false;
    };
  }, []);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSubmitError(null);
    const form = new FormData(event.currentTarget);
    if (selectedExpenses.length === 0) {
      setSubmitError("Seleccione al menos una factura pendiente.");
      return;
    }
    if (Boolean(bankAccount) !== Boolean(bankType)) {
      setSubmitError(
        "Seleccione tanto la cuenta como el tipo de movimiento bancario.",
      );
      return;
    }
    if (accountingType && (!debitAccount || !creditAccount)) {
      setSubmitError("Seleccione las cuentas de débito y crédito del asiento.");
      return;
    }

    const payload: ReposicionCajaChicaInput = {
      fecreg: String(form.get("fecreg")),
      codusu: Number(form.get("codusu")),
      sucursal: Number(form.get("sucursal")),
      moneda: Number(form.get("moneda")),
      concepto: String(form.get("concepto")),
      totreg: total,
      comrep: String(form.get("comrep")),
      detalles: selectedExpenses.map((gasto) => ({
        numreg: gasto.numreg,
        fecreg: gasto.fecreg.toISOString(),
        codsup: gasto.codsup,
        monreg: gasto.totreg,
        ncfreg: gasto.ncfreg,
      })),
      cuentaBanco: bankAccount ? Number(bankAccount) : null,
      tipoMovimientoBanco: bankType ? Number(bankType) : null,
      beneficiarioCheque: bankAccount ? String(form.get("beneficiario")) : null,
      conceptoCheque: bankAccount ? String(form.get("conceptoCheque")) : null,
      numeroCheque: bankAccount ? Number(form.get("numeroCheque") || 0) : null,
      tipoAsiento: accountingType ? Number(accountingType) : null,
      lineasContables: accountingType
        ? [
            { codcue: debitAccount, mondeb: total, moncre: 0, orden: 1 },
            { codcue: creditAccount, mondeb: 0, moncre: total, orden: 2 },
          ]
        : [],
    };

    await crear(payload);
    const error = useCajaChicaStore.getState().error;
    if (error) {
      setSubmitError(error);
      return;
    }
    await onSaved();
    onClose();
  };

  return (
    <dialog
      open
      className="fixed inset-0 z-50 m-auto max-h-[90vh] w-[min(100%-2rem,58rem)] overflow-auto rounded-lg border border-border bg-card p-6 text-foreground shadow-2xl backdrop:bg-slate-950/50"
    >
      <div className="mb-5 flex items-center justify-between gap-4">
        <div>
          <h2 className="text-lg font-semibold">Nueva reposición</h2>
          <p className="text-sm text-muted-foreground">
            Solo aparecen facturas pendientes de procesar.
          </p>
        </div>
        <button
          type="button"
          className="btn-icon"
          onClick={onClose}
          aria-label="Cerrar"
        >
          ×
        </button>
      </div>
      <form onSubmit={submit} className="space-y-5">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          <label className="text-sm">
            Fecha
            <input
              name="fecreg"
              type="date"
              required
              defaultValue={new Date().toISOString().slice(0, 10)}
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
          <label className="text-sm">
            Usuario
            <input
              name="codusu"
              type="number"
              min="1"
              required
              defaultValue={Number(session?.employeeCode ?? 0)}
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
          <label className="text-sm">
            Sucursal
            <input
              name="sucursal"
              type="number"
              min="1"
              required
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
          <label className="text-sm">
            Moneda
            <input
              name="moneda"
              type="number"
              min="1"
              required
              defaultValue={1}
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
          <label className="text-sm">
            Concepto
            <input
              name="concepto"
              required
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
          <label className="text-sm">
            Comentario
            <input
              name="comrep"
              className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            />
          </label>
        </div>

        <fieldset className="space-y-2">
          <legend className="text-sm font-semibold">Facturas pendientes</legend>
          <div className="max-h-56 overflow-auto rounded-md border">
            <table className="w-full text-sm">
              <thead>
                <tr>
                  <th className="p-2 text-left">Incluir</th>
                  <th className="p-2 text-left">Número</th>
                  <th className="p-2 text-left">Fecha</th>
                  <th className="p-2 text-left">Suplidor</th>
                  <th className="p-2 text-right">Total</th>
                </tr>
              </thead>
              <tbody>
                {gastos.map((gasto) => (
                  <tr key={gasto.numreg} className="border-t">
                    <td className="p-2">
                      <input
                        aria-label={`Incluir gasto ${gasto.numreg}`}
                        type="checkbox"
                        checked={selected.includes(gasto.numreg)}
                        onChange={(event) =>
                          setSelected((current) =>
                            event.target.checked
                              ? [...current, gasto.numreg]
                              : current.filter(
                                  (number) => number !== gasto.numreg,
                                ),
                          )
                        }
                      />
                    </td>
                    <td className="p-2 font-mono">{gasto.numreg}</td>
                    <td className="p-2">{dateText(gasto.fecreg)}</td>
                    <td className="p-2">{gasto.nomsup}</td>
                    <td className="p-2 text-right">
                      {money.format(gasto.totreg)}
                    </td>
                  </tr>
                ))}
                {gastos.length === 0 && (
                  <tr>
                    <td
                      className="p-6 text-center text-muted-foreground"
                      colSpan={5}
                    >
                      No hay facturas elegibles.
                    </td>
                  </tr>
                )}
              </tbody>
              <tfoot>
                <tr className="border-t font-semibold">
                  <td className="p-2" colSpan={4}>
                    Total seleccionado
                  </td>
                  <td className="p-2 text-right">{money.format(total)}</td>
                </tr>
              </tfoot>
            </table>
          </div>
        </fieldset>

        <details className="rounded-md border p-3">
          <summary className="cursor-pointer text-sm font-semibold">
            Movimiento bancario opcional
          </summary>
          <div className="mt-3 grid gap-3 sm:grid-cols-2">
            <SearchableSelect
              label="Cuenta bancaria"
              placeholder="Sin movimiento bancario"
              value={bankAccount}
              options={bankAccounts}
              onChange={setBankAccount}
            />
            <SearchableSelect
              label="Tipo de movimiento"
              placeholder="Seleccione tipo"
              value={bankType}
              options={bankTypes}
              onChange={setBankType}
            />
            <label className="text-sm">
              Beneficiario
              <input
                name="beneficiario"
                className="mt-1 w-full rounded-md border bg-background px-3 py-2"
              />
            </label>
            <label className="text-sm">
              Concepto bancario
              <input
                name="conceptoCheque"
                className="mt-1 w-full rounded-md border bg-background px-3 py-2"
              />
            </label>
            <label className="text-sm">
              Número de cheque
              <input
                name="numeroCheque"
                type="number"
                className="mt-1 w-full rounded-md border bg-background px-3 py-2"
              />
            </label>
          </div>
        </details>

        <details className="rounded-md border p-3">
          <summary className="cursor-pointer text-sm font-semibold">
            Asiento contable opcional
          </summary>
          <div className="mt-3 grid gap-3 sm:grid-cols-2">
            <label className="text-sm">
              Tipo de asiento
              <input
                value={accountingType}
                onChange={(event) => setAccountingType(event.target.value)}
                inputMode="numeric"
                className="mt-1 w-full rounded-md border bg-background px-3 py-2"
              />
            </label>
            <span className="self-end pb-2 text-sm text-muted-foreground">
              El asiento se genera balanceado por el total seleccionado.
            </span>
            <SearchableSelect
              label="Cuenta de débito"
              placeholder="Seleccione cuenta"
              value={debitAccount}
              options={accountingAccounts}
              onChange={setDebitAccount}
            />
            <SearchableSelect
              label="Cuenta de crédito"
              placeholder="Seleccione cuenta"
              value={creditAccount}
              options={accountingAccounts}
              onChange={setCreditAccount}
            />
          </div>
        </details>

        {(submitError || storeError) && (
          <p role="alert" className="text-sm text-destructive">
            {submitError ?? storeError}
          </p>
        )}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={saving}
          >
            Cancelar
          </button>
          <button
            type="submit"
            className="btn btn-primary"
            disabled={saving || total <= 0}
          >
            {saving ? "Procesando..." : "Crear reposición"}
          </button>
        </div>
      </form>
    </dialog>
  );
}

export default function CajaChicaView() {
  const [tab, setTab] = useState<"gastos" | "reposiciones">("gastos");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [showGastoDialog, setShowGastoDialog] = useState(false);
  const [selectedGasto, setSelectedGasto] = useState<GastoCajaChica | null>(
    null,
  );
  const [showReposicionDialog, setShowReposicionDialog] = useState(false);
  const gastos = useCajaChicaStore((state) => state.gastos);
  const elegibles = useCajaChicaStore((state) => state.elegibles);
  const reposiciones = useCajaChicaStore((state) => state.reposiciones);
  const loading = useCajaChicaStore((state) => state.loading);
  const saving = useCajaChicaStore((state) => state.saving);
  const error = useCajaChicaStore((state) => state.error);
  const cargarGastos = useCajaChicaStore((state) => state.cargarGastos);
  const cargarElegibles = useCajaChicaStore((state) => state.cargarElegibles);
  const cargarReposiciones = useCajaChicaStore(
    (state) => state.cargarReposiciones,
  );
  const cancelar = useCajaChicaStore((state) => state.cancelarGasto);
  const userId = Number(
    useAppStore((state) => state.sesion?.employeeCode ?? 0),
  );
  const pageSize = 10;

  useEffect(() => {
    if (tab === "gastos") {
      void cargarGastos(search, page, pageSize);
      return;
    }
    void Promise.all([
      cargarReposiciones(search, page, pageSize),
      cargarElegibles(),
    ]);
  }, [tab, search, page, cargarGastos, cargarReposiciones, cargarElegibles]);

  const tabs = useMemo(
    () => [
      {
        id: "gastos" as const,
        label: "Gastos menores",
        count: gastos?.totalItems ?? 0,
      },
      {
        id: "reposiciones" as const,
        label: "Reposiciones",
        count: reposiciones?.totalItems ?? 0,
      },
    ],
    [gastos?.totalItems, reposiciones?.totalItems],
  );

  const refreshGastos = () => cargarGastos(search, page, pageSize);
  const refreshReposiciones = async () => {
    await Promise.all([
      cargarReposiciones(search, page, pageSize),
      cargarElegibles(),
    ]);
  };

  const cancelExpense = async (gasto: GastoCajaChica) => {
    const reason = window.prompt(
      `Motivo para cancelar el gasto ${gasto.numreg}:`,
    );
    if (!reason?.trim()) return;
    await cancelar(gasto.numreg, userId, reason.trim());
    if (!useCajaChicaStore.getState().error) await refreshGastos();
  };

  const activePage = tab === "gastos" ? gastos : reposiciones;

  return (
    <div className="space-y-4">
      <div
        role="tablist"
        aria-label="Secciones de caja chica"
        className="flex w-fit gap-1 border-b border-border"
      >
        {tabs.map(({ id, label, count }) => (
          <button
            key={id}
            type="button"
            role="tab"
            aria-selected={tab === id}
            onClick={() => {
              setTab(id);
              setPage(1);
              setSearch("");
            }}
            className={`border-b-2 px-4 py-2 text-sm font-semibold pointer-coarse:min-h-11 ${tab === id ? "border-primary text-primary" : "border-transparent text-muted-foreground hover:text-foreground"}`}
          >
            {label} <span className="ml-1 font-normal">{count}</span>
          </button>
        ))}
      </div>

      {showGastoDialog && (
        <GastoDialog
          gasto={selectedGasto}
          onClose={() => {
            setShowGastoDialog(false);
            setSelectedGasto(null);
          }}
          onSaved={refreshGastos}
        />
      )}
      {showReposicionDialog && (
        <ReposicionDialog
          gastos={elegibles}
          onClose={() => setShowReposicionDialog(false)}
          onSaved={refreshReposiciones}
        />
      )}

      {tab === "gastos" ? (
        <EntityPage
          context="Financiero"
          title="Gastos menores"
          description="Registra y consulta gastos de caja chica con su referencia de auditoría."
          count={gastos?.totalItems ?? 0}
          countLabel="gastos"
          search={search}
          searchPlaceholder="Buscar número, suplidor, concepto o NCF..."
          onSearch={(value) => {
            setSearch(value);
            setPage(1);
          }}
          action={
            <Access capability="create">
              <button
                type="button"
                className="btn btn-primary"
                onClick={() => setShowGastoDialog(true)}
              >
                <FiPlus aria-hidden="true" /> Nuevo gasto
              </button>
            </Access>
          }
          footer={
            <Pagination
              page={page}
              totalPages={Math.max(gastos?.totalPages ?? 0, 1)}
              totalItems={gastos?.totalItems ?? 0}
              currentItems={gastos?.items.length ?? 0}
              cargando={loading}
              onPageChange={setPage}
              countLabel="gastos"
            />
          }
        >
          {error && (
            <ErrorNotice className="m-4" error={error} onRetry={() => void refreshGastos()} retrying={loading} />
          )}
          <ResponsiveTable cardsBelow="lg" wrapperClassName="" className="min-w-225 text-sm">
            <thead>
              <tr>
                <th>Número</th>
                <th>Fecha</th>
                <th>Beneficiario</th>
                <th>Concepto</th>
                <th>NCF</th>
                <th className="text-right">Total</th>
                <th className="text-right">Acciones</th>
              </tr>
            </thead>
            <tbody>
              {(gastos?.items ?? []).map((gasto) => (
                <tr key={gasto.numreg}>
                  <td className="font-mono">{gasto.numreg}</td>
                  <td>{dateText(gasto.fecreg)}</td>
                  <td>{gasto.nomsup}</td>
                  <td>{gasto.descon}</td>
                  <td className="font-mono">{gasto.ncfreg}</td>
                  <td className="text-right">{money.format(gasto.totreg)}</td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <Access capability="modify">
                        <button
                          type="button"
                          className="btn-icon"
                          aria-label={`Editar ${gasto.numreg}`}
                          onClick={() => {
                            setSelectedGasto(gasto);
                            setShowGastoDialog(true);
                          }}
                        >
                          <FiEdit2 aria-hidden="true" />
                        </button>
                      </Access>
                      <Access capability="cancel">
                        <button
                          type="button"
                          className="btn-icon is-danger"
                          aria-label={`Cancelar ${gasto.numreg}`}
                          disabled={saving}
                          onClick={() => void cancelExpense(gasto)}
                        >
                          <FiXCircle aria-hidden="true" />
                        </button>
                      </Access>
                    </div>
                  </td>
                </tr>
              ))}
              {loading && (gastos?.items.length ?? 0) === 0 && (
                <tr>
                  <td colSpan={7} className="p-0">
                    <ListSkeleton rows={4} label="Cargando gastos..." />
                  </td>
                </tr>
              )}
              {!loading && (gastos?.items.length ?? 0) === 0 && (
                <tr>
                  <td
                    colSpan={7}
                    className="p-12 text-center text-muted-foreground"
                  >
                    No hay gastos para mostrar.
                  </td>
                </tr>
              )}
            </tbody>
          </ResponsiveTable>
        </EntityPage>
      ) : (
        <EntityPage
          context="Financiero"
          title="Reposiciones de caja chica"
          description="Agrupa facturas pendientes y opcionalmente registra el movimiento bancario y el asiento contable."
          count={reposiciones?.totalItems ?? 0}
          countLabel="reposiciones"
          search={search}
          searchPlaceholder="Buscar reposición, banco o egreso..."
          onSearch={(value) => {
            setSearch(value);
            setPage(1);
          }}
          action={
            <Access capability="create">
              <button
                type="button"
                className="btn btn-primary"
                disabled={elegibles.length === 0}
                onClick={() => setShowReposicionDialog(true)}
              >
                <FiPlus aria-hidden="true" /> Nueva reposición
              </button>
            </Access>
          }
          footer={
            <Pagination
              page={page}
              totalPages={Math.max(reposiciones?.totalPages ?? 0, 1)}
              totalItems={reposiciones?.totalItems ?? 0}
              currentItems={reposiciones?.items.length ?? 0}
              cargando={loading}
              onPageChange={setPage}
              countLabel="reposiciones"
            />
          }
        >
          {error && (
            <ErrorNotice className="m-4" error={error} onRetry={() => void refreshReposiciones()} retrying={loading} />
          )}
          <div className="flex items-center gap-2 border-b border-border p-3 text-sm text-muted-foreground">
            <FiRefreshCw aria-hidden="true" /> {elegibles.length} facturas
            pendientes disponibles
          </div>
          <ResponsiveTable cardsBelow="lg" wrapperClassName="" className="min-w-195 text-sm">
            <thead>
              <tr>
                <th>Número</th>
                <th>Fecha</th>
                <th>Banco</th>
                <th>Cuenta</th>
                <th>Referencia contable</th>
                <th className="text-right">Total</th>
              </tr>
            </thead>
            <tbody>
              {(reposiciones?.items ?? []).map((item) => (
                <tr key={item.numrep}>
                  <td className="font-mono">{item.numrep}</td>
                  <td>{dateText(item.fecreg)}</td>
                  <td>{item.desban.trim()}</td>
                  <td className="font-mono">{item.numcue.trim()}</td>
                  <td>{item.codtra?.trim() ?? ""}</td>
                  <td className="text-right">{money.format(item.totreg)}</td>
                </tr>
              ))}
              {loading && (reposiciones?.items.length ?? 0) === 0 && (
                <tr>
                  <td colSpan={6} className="p-0">
                    <ListSkeleton rows={4} label="Cargando reposiciones..." />
                  </td>
                </tr>
              )}
              {!loading && (reposiciones?.items.length ?? 0) === 0 && (
                <tr>
                  <td
                    colSpan={6}
                    className="p-12 text-center text-muted-foreground"
                  >
                    No hay reposiciones para mostrar.
                  </td>
                </tr>
              )}
            </tbody>
          </ResponsiveTable>
        </EntityPage>
      )}
      {activePage && loading && (
        <p className="sr-only" aria-live="polite">
          Cargando...
        </p>
      )}
    </div>
  );
}
