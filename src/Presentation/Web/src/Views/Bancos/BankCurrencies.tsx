import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { FiEdit2, FiPlus, FiTrash2 } from "react-icons/fi";
import type { Currency } from "@/api/Banks";
import Pagination from "@/Views/clientes/Pagination";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice } from "@/components/ui/StatusViews";
import { useBankTreasuryStore } from "@/store/useBankTreasuryStore";

type CurrencyForm = Omit<Currency, "codmon"> & { codmon: number };
const emptyCurrency: CurrencyForm = {
  codmon: 0,
  desmon: "",
  abrmon: "",
  tasmon: 1,
  codigoIso: null,
  nulo: 0,
};

function CurrencyDialog({
  currency,
  onClose,
  onSaved,
}: {
  currency: Currency | null;
  onClose: () => void;
  onSaved: () => Promise<void>;
}) {
  const save = useBankTreasuryStore((state) => state.saveCurrency);
  const saving = useBankTreasuryStore((state) => state.saving);
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CurrencyForm>({ defaultValues: emptyCurrency });
  useEffect(() => {
    reset(currency ?? emptyCurrency);
  }, [currency, reset]);
  const submit = async (values: CurrencyForm) => {
    await save(
      { ...values, codigoIso: values.codigoIso || null },
      currency?.codmon ?? null,
    );
    await onSaved();
    onClose();
  };
  return (
    <dialog
      open
      className="fixed inset-0 z-50 m-auto w-full max-w-lg rounded-xl border bg-card p-6 shadow-xl"
    >
      <div className="mb-5 flex items-center justify-between">
        <h2 className="text-lg font-semibold">
          {currency ? "Editar moneda" : "Nueva moneda"}
        </h2>
        <button type="button" onClick={onClose}>
          Cerrar
        </button>
      </div>
      <form onSubmit={handleSubmit(submit)} className="space-y-4">
        <label className="block text-sm">
          Descripción
          <input
            className="mt-1 w-full rounded-md border px-3 py-2"
            {...register("desmon", {
              required: "La descripción es obligatoria",
            })}
          />
          {errors.desmon && (
            <span className="text-xs text-red-600">
              {errors.desmon.message}
            </span>
          )}
        </label>
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="text-sm">
            Abreviatura
            <input
              className="mt-1 w-full rounded-md border px-3 py-2"
              {...register("abrmon", {
                required: "La abreviatura es obligatoria",
              })}
            />
            {errors.abrmon && (
              <span className="text-xs text-red-600">
                {errors.abrmon.message}
              </span>
            )}
          </label>
          <label className="text-sm">
            Tasa
            <input
              type="number"
              step="0.0001"
              className="mt-1 w-full rounded-md border px-3 py-2"
              {...register("tasmon", { valueAsNumber: true, min: 0 })}
            />
          </label>
          <label className="text-sm">
            Código ISO
            <input
              type="number"
              className="mt-1 w-full rounded-md border px-3 py-2"
              {...register("codigoIso", { valueAsNumber: true })}
            />
          </label>
        </div>
        <div className="flex justify-end gap-3">
          <button
            type="button"
            onClick={onClose}
            className="rounded-md border px-4 py-2"
          >
            Cancelar
          </button>
          <Access capability={["create", "modify"]}><button
            disabled={saving}
            type="submit"
            className="rounded-md bg-primary px-4 py-2 text-white"
          >
            Guardar
          </button></Access>
        </div>
      </form>
    </dialog>
  );
}

export default function BankCurrencies() {
  const {
    currencies,
    totalCurrencies,
    totalCurrencyPages,
    loading,
    error,
    loadCurrencies,
    removeCurrency,
  } = useBankTreasuryStore();
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Currency | null>(null);
  const [showForm, setShowForm] = useState(false);
  const refresh = async () => {
    await loadCurrencies(search, page, 10);
  };
  useEffect(() => {
    void loadCurrencies(search, page, 10);
  }, [loadCurrencies, page, search]);
  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-sm text-muted-foreground">Tesorería</p>
          <h1 className="text-2xl font-semibold">Monedas</h1>
          <p className="text-sm text-muted-foreground">
            Catálogo de monedas de invdbfmonedas.
          </p>
        </div>
        <Access capability="create"><button
          type="button"
          onClick={() => {
            setEditing(null);
            setShowForm(true);
          }}
          className="inline-flex items-center gap-2 rounded-md bg-primary px-4 py-2 text-white"
        >
          <FiPlus /> Nueva moneda
        </button></Access>
      </div>
      <input
        value={search}
        onChange={(event) => {
          setSearch(event.target.value);
          setPage(1);
        }}
        placeholder="Buscar moneda"
        className="h-10 w-full rounded-md border bg-background px-3 text-sm"
      />
      {error && <ErrorNotice error={error} onRetry={() => void refresh()} retrying={loading} />}
      <div className="rounded-lg border bg-card">
        <ResponsiveTable wrapperClassName="overflow-x-auto" className="w-full text-sm">
          <thead>
            <tr className="border-b text-left">
              <th className="p-3">Código</th>
              <th className="p-3">Descripción</th>
              <th className="p-3">Abreviatura</th>
              <th className="p-3">Tasa</th>
              <th className="p-3">Acciones</th>
            </tr>
          </thead>
          <tbody>
            {loading ? (
              <tr>
                <td className="p-8 text-center" colSpan={5}>
                  Cargando monedas...
                </td>
              </tr>
            ) : (
              currencies.map((currency) => (
                <tr key={currency.codmon} className="border-b">
                  <td className="p-3">{currency.codmon}</td>
                  <td className="p-3">
                    {currency.desmon?.trim() || "Sin descripción"}
                  </td>
                  <td className="p-3">{currency.abrmon}</td>
                  <td className="p-3">{currency.tasmon}</td>
                  <td className="p-3">
                    <div className="flex gap-2">
                      <Access capability="modify"><button
                        type="button"
                        className="btn-icon"
                        title="Editar"
                        aria-label={`Editar moneda ${currency.codmon}`}
                        onClick={() => {
                          setEditing(currency);
                          setShowForm(true);
                        }}
                      >
                        <FiEdit2 />
                      </button></Access>
                      <Access capability="cancel"><button
                        type="button"
                        className="btn-icon is-danger"
                        title="Desactivar"
                        aria-label={`Desactivar moneda ${currency.codmon}`}
                        onClick={() =>
                          void removeCurrency(currency.codmon).then(refresh)
                        }
                      >
                        <FiTrash2 />
                      </button></Access>
                    </div>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </ResponsiveTable>
        <Pagination
          page={page}
          totalPages={totalCurrencyPages || 1}
          totalItems={totalCurrencies}
          currentItems={currencies.length}
          cargando={loading}
          onPageChange={setPage}
          countLabel="monedas"
        />
      </div>
      {showForm && (
        <CurrencyDialog
          currency={editing}
          onClose={() => setShowForm(false)}
          onSaved={refresh}
        />
      )}
    </section>
  );
}
