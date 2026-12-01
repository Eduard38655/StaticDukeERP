import { useEffect, useState } from "react";
import { useForm, type SubmitHandler } from "react-hook-form";
import { FiEdit2, FiPlus, FiTrash2 } from "react-icons/fi";
import { Access } from "@/modules/security/PermissionAccess";
import { getAccountTypes, type AccountType } from "@/api/Banks";
import Pagination from "@/Views/clientes/Pagination";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice } from "@/components/ui/StatusViews";
import {
  createAccountType,
  deleteAccountType,
  updateBankAccountType,
} from "@/modules/banks/accountTypesApi";

const emptyType: AccountType = {
  codtip: 0,
  destip: "",
  funtip: 0,
  abrtip: "",
  ncftip: 0,
  ultsec: 0,
  vertip: 0,
  nulo: 0,
  cuecon: "",
  tipent: "",
  capint: null,
  suplidorTarjeta: null,
};

export function AccountTypeDialog({
  item,
  onClose,
  onSaved,
  onCreated,
}: {
  item: AccountType | null;
  onClose: () => void;
  onSaved?: () => Promise<void>;
  onCreated?: (typeId: number) => void;
}) {
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { register, handleSubmit, reset } = useForm<AccountType>({
    defaultValues: emptyType,
  });

  useEffect(() => {
    reset(item ?? emptyType);
  }, [item, reset]);

  const submit: SubmitHandler<AccountType> = async (values) => {
    setSaving(true);
    setError(null);
    try {
      if (item) {
        await updateBankAccountType(item.codtip, values);
        await onSaved?.();
        onClose();
        return;
      }
      const result = await createAccountType(values);
      if (!result.success || !result.typeId) {
        throw new Error(
          result.message || "No se pudo crear el tipo de cuenta.",
        );
      }
      await onSaved?.();
      onCreated?.(result.typeId);
      onClose();
    } catch (failure) {
      setError(
        failure instanceof Error
          ? failure.message
          : "No se pudo guardar el tipo de cuenta.",
      );
    } finally {
      setSaving(false);
    }
  };

  return (
    <dialog
      open
      className="fixed inset-0 z-50 m-auto max-h-[90vh] w-[min(100%-2rem,42rem)] overflow-auto rounded-lg border border-border bg-card p-6 text-foreground shadow-2xl backdrop:bg-slate-950/50"
    >
      <div className="mb-5 flex items-center justify-between gap-4">
        <h2 className="text-lg font-semibold">
          {item ? "Editar tipo de cuenta" : "Nuevo tipo de cuenta"}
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
        className="grid gap-3 sm:grid-cols-2"
      >
        <label className="text-sm sm:col-span-2">
          Descripción
          <input
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("destip", { required: true })}
          />
        </label>
        <label className="text-sm">
          Función
          <input
            type="number"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("funtip", { valueAsNumber: true })}
          />
        </label>
        <label className="text-sm">
          Abreviatura
          <input
            maxLength={2}
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("abrtip", { required: true })}
          />
        </label>
        <label className="text-sm">
          Tipo NCF
          <input
            type="number"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("ncftip", { valueAsNumber: true })}
          />
        </label>
        <label className="text-sm">
          Última secuencia
          <input
            type="number"
            step="0.01"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("ultsec", { valueAsNumber: true })}
          />
        </label>
        <label className="text-sm">
          Versión
          <input
            type="number"
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("vertip", { valueAsNumber: true })}
          />
        </label>
        <label className="text-sm">
          Cuenta contable
          <input
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("cuecon", { required: true })}
          />
        </label>
        <label className="text-sm">
          Tipo de entrada
          <input
            maxLength={2}
            required
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("tipent", { required: true })}
          />
        </label>
        <label className="text-sm">
          Capital / interés
          <input
            type="number"
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("capint", {
              setValueAs: (value: string) =>
                value === "" ? null : Number(value),
            })}
          />
        </label>
        <label className="text-sm">
          Código suplidor tarjeta
          <input
            type="number"
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("suplidorTarjeta", {
              setValueAs: (value: string) =>
                value === "" ? null : Number(value),
            })}
          />
        </label>
        <label className="text-sm">
          Estado
          <select
            className="mt-1 w-full rounded-md border bg-background px-3 py-2"
            {...register("nulo", { valueAsNumber: true })}
          >
            <option value={0}>Activo</option>
            <option value={1}>Inactivo</option>
          </select>
        </label>
        {error && (
          <p role="alert" className="text-sm text-destructive sm:col-span-2">
            {error}
          </p>
        )}
        <div className="flex justify-end gap-2 sm:col-span-2">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={saving}
          >
            Cancelar
          </button>
          <button type="submit" className="btn btn-primary" disabled={saving}>
            {saving ? "Guardando..." : "Guardar tipo"}
          </button>
        </div>
      </form>
    </dialog>
  );
}

export default function AccountTypes() {
  const [items, setItems] = useState<AccountType[]>([]);
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<AccountType | null>(null);
  const [showForm, setShowForm] = useState(false);
  const pageSize = 10;

  const refresh = async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await getAccountTypes(search, page, pageSize);
      setItems(result.items);
      setTotalItems(result.totalItems);
      setTotalPages(result.totalPages);
    } catch (failure) {
      setError(
        failure instanceof Error
          ? failure.message
          : "No se pudieron cargar los tipos.",
      );
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    let active = true;
    void getAccountTypes(search, page, pageSize)
      .then((result) => {
        if (!active) return;
        setItems(result.items);
        setTotalItems(result.totalItems);
        setTotalPages(result.totalPages);
      })
      .catch((failure: unknown) => {
        if (active) {
          setError(
            failure instanceof Error
              ? failure.message
              : "No se pudieron cargar los tipos.",
          );
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [search, page]);

  const remove = async (item: AccountType) => {
    if (!window.confirm(`¿Desactivar el tipo ${item.destip.trim()}?`)) return;
    try {
      await deleteAccountType(item.codtip);
      await refresh();
    } catch (failure) {
      setError(
        failure instanceof Error
          ? failure.message
          : "No se pudo desactivar el tipo.",
      );
    }
  };

  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <p className="text-sm text-muted-foreground">Tesorería</p>
          <h1 className="text-xl font-semibold tracking-[-0.02em] sm:text-[1.4rem]">Tipos de movimientos</h1>
        </div>
        <Access code={401} capability="create">
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => {
              setEditing(null);
              setShowForm(true);
            }}
          >
            <FiPlus aria-hidden="true" /> Nuevo tipo
          </button>
        </Access>
      </div>
      <input
        value={search}
        onChange={(event) => {
          setSearch(event.target.value);
          setPage(1);
        }}
        placeholder="Buscar tipo de cuenta..."
        className="h-10 w-full max-w-md rounded-md border bg-background px-3 text-sm"
      />
      {error && <ErrorNotice error={error} onRetry={() => void refresh()} retrying={loading} />}
      <div className="rounded-md border bg-card">
        <ResponsiveTable wrapperClassName="overflow-x-auto" className="w-full text-sm">
          <thead>
            <tr>
              <th>Código</th>
              <th>Descripción</th>
              <th>Abrev.</th>
              <th>Cuenta contable</th>
              <th>Estado</th>
              <th className="text-right">Acciones</th>
            </tr>
          </thead>
          <tbody>
            {loading ? (
              <tr>
                <td colSpan={6} className="p-8 text-center">
                  Cargando tipos...
                </td>
              </tr>
            ) : (
              items.map((item) => (
                <tr key={item.codtip}>
                  <td className="font-mono">{item.codtip}</td>
                  <td>{item.destip.trim()}</td>
                  <td>{item.abrtip.trim()}</td>
                  <td>{item.cuecon.trim()}</td>
                  <td>{item.nulo === 0 ? "Activo" : "Inactivo"}</td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <Access code={401} capability="modify">
                        <button
                          type="button"
                          className="btn-icon"
                          title="Editar"
                          onClick={() => {
                            setEditing(item);
                            setShowForm(true);
                          }}
                        >
                          <FiEdit2 aria-hidden="true" />
                        </button>
                      </Access>
                      <Access code={401} capability="cancel">
                        <button
                          type="button"
                          className="btn-icon is-danger"
                          title="Desactivar"
                          onClick={() => void remove(item)}
                        >
                          <FiTrash2 aria-hidden="true" />
                        </button>
                      </Access>
                    </div>
                  </td>
                </tr>
              ))
            )}
            {!loading && items.length === 0 && (
              <tr>
                <td
                  colSpan={6}
                  className="p-8 text-center text-muted-foreground"
                >
                  No hay tipos para mostrar.
                </td>
              </tr>
            )}
          </tbody>
        </ResponsiveTable>
        <Pagination
          page={page}
          totalPages={Math.max(totalPages, 1)}
          totalItems={totalItems}
          currentItems={items.length}
          cargando={loading}
          onPageChange={setPage}
          countLabel="tipos"
        />
      </div>
      {showForm && (
        <AccountTypeDialog
          item={editing}
          onClose={() => {
            setShowForm(false);
            setEditing(null);
          }}
          onSaved={refresh}
        />
      )}
    </section>
  );
}
