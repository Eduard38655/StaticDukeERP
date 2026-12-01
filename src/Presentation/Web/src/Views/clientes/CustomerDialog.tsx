import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type RefObject } from "react";
import { FiSave, FiX } from "react-icons/fi";
import { useClientStore } from "@/store/useClientStore";
import type { UpdateCustomer } from "@/api/Customer";
import { useRncLookup } from "@/Views/clientes/useRncLookup";

interface CustomerDialogProps {
  customerId: number | null;
  dialogRef: RefObject<HTMLDialogElement | null>;
  onClose: () => void;
}

const emptyForm: UpdateCustomer = {
  nomcli: "",
  dircli: "",
  telcli: "",
  celcli: "",
  faxcli: "",
  emacli: "",
  rnccli: "",
  fecing: "",
  codciu: 0,
  limcre: 0,
};

export default function CustomerDialog({
  customerId,
  dialogRef,
  onClose,
}: CustomerDialogProps) {
  const selected = useClientStore((state) => state.clienteSeleccionado);
  const loading = useClientStore((state) => state.buscandoCliente);
  const saving = useClientStore((state) => state.actualizandoCliente);
  const error = useClientStore((state) => state.error);
  const buscarPorId = useClientStore((state) => state.buscarPorId);
  const actualizarCliente = useClientStore((state) => state.actualizarCliente);
  const crearCliente = useClientStore((state) => state.crearCliente);
  const [form, setForm] = useState<UpdateCustomer>(emptyForm);
  const { estado: rncEstado, mensaje: rncMensaje, tipoMensaje: rncTipoMensaje, resultado: rncResultado, validar: validarRnc, reiniciar: reiniciarRnc, sugerirNombre } = useRncLookup();

  useEffect(() => {
    if (customerId !== null) void buscarPorId(customerId);
    else setForm(emptyForm);
    reiniciarRnc();
  }, [customerId, buscarPorId, reiniciarRnc]);

  useEffect(() => {
    if (!selected || selected.codcli !== customerId) return;

    setForm({
      nomcli: selected.nomcli,
      dircli: selected.dircli,
      telcli: selected.telcli,
      celcli: selected.celcli,
      faxcli: selected.faxcli,
      emacli: selected.emacli,
      rnccli: selected.rnccli,
      fecing: selected.fecing,
      codciu: selected.codciu,
      limcre: selected.limcre,
    });
  }, [customerId, selected]);

  const updateField = (field: keyof UpdateCustomer, value: string | number) => {
    setForm((current) => ({ ...current, [field]: value }));
  };

  useEffect(() => {
    const nombreSugerido = sugerirNombre();
    if (!nombreSugerido) return;
    setForm((current) => (current.nomcli.trim() ? current : { ...current, nomcli: nombreSugerido }));
  }, [rncResultado, sugerirNombre]);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!form.nomcli.trim() || !Number.isFinite(form.limcre) || form.limcre < 0) return;

    const payload = { ...form, nomcli: form.nomcli.trim() };
    const success = customerId === null
      ? await crearCliente(payload)
      : await actualizarCliente(customerId, payload);

    if (success) onClose();
  };

  // Móvil: hoja inferior a todo el ancho con pie fijo y safe-area, como CustomerCreationDialog y PickerSheet
  // (QA-UI-016). Desde sm vuelve a ser el diálogo centrado de siempre.
  return (
    <dialog ref={dialogRef} className="w-[min(100%-2rem,34rem)] overflow-hidden rounded-2xl border border-border bg-card p-0 text-foreground shadow-2xl backdrop:bg-slate-950/45 max-sm:mb-0 max-sm:mt-auto max-sm:max-h-[92dvh] max-sm:w-full max-sm:max-w-none max-sm:rounded-b-none max-sm:border-x-0 max-sm:border-b-0 open:flex open:flex-col">
      <form onSubmit={submit} className="flex min-h-0 flex-1 flex-col" aria-labelledby="customer-dialog-title">
        <div className="flex shrink-0 items-start justify-between gap-4 border-b border-border px-4 pb-4 pt-5 sm:border-b-0 sm:px-6 sm:pb-0 sm:pt-6">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Comercial</p>
            <h2 id="customer-dialog-title" className="mt-1 text-xl font-bold">
              {customerId === null ? "Nuevo cliente" : "Editar cliente"}
            </h2>
          </div>
          <button type="button" className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground transition hover:bg-muted active:bg-muted pointer-coarse:size-11" onClick={onClose} aria-label="Cerrar">
            <FiX aria-hidden="true" />
          </button>
        </div>

        <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-4 pb-2 sm:px-6">
          {loading ? <p className="mt-6 text-sm text-muted-foreground" role="status">Cargando cliente...</p> : (
            <div className="mt-5 grid gap-4 sm:mt-6 sm:grid-cols-2">
              <label className="sm:col-span-2"><span className="mb-1.5 block text-sm font-medium">Nombre</span><input autoFocus value={form.nomcli} onChange={(event) => updateField("nomcli", event.target.value)} required autoComplete="off" className="w-full" /></label>
              <label className="sm:col-span-2"><span className="mb-1.5 block text-sm font-medium">Dirección</span><input value={form.dircli} onChange={(event) => updateField("dircli", event.target.value)} autoComplete="off" className="w-full" /></label>
              <label><span className="mb-1.5 block text-sm font-medium">Teléfono</span><input type="tel" inputMode="tel" autoComplete="off" value={form.telcli} onChange={(event) => updateField("telcli", event.target.value)} className="w-full" /></label>
              <label>
                <span className="mb-1.5 block text-sm font-medium">RNC / Cédula</span>
                <input
                  value={form.rnccli}
                  maxLength={20}
                  inputMode="numeric"
                  autoComplete="off"
                  onChange={(event) => { updateField("rnccli", event.target.value); reiniciarRnc(); }}
                  onKeyDown={(event) => { if (event.key === "Enter") { event.preventDefault(); validarRnc(event.currentTarget.value, customerId ?? undefined); } }}
                  onBlur={(event) => validarRnc(event.target.value, customerId ?? undefined)}
                  className="w-full"
                />
                {rncEstado === "buscando" ? <p className="mt-1 text-xs text-muted-foreground">Validando RNC...</p> : null}
                {rncMensaje ? (
                  <p className={`mt-1 text-xs ${rncTipoMensaje === "duplicado" ? "text-destructive" : rncTipoMensaje === "advertencia" ? "text-amber-600" : "text-muted-foreground"}`}>
                    {rncMensaje}
                  </p>
                ) : null}
              </label>
              <label><span className="mb-1.5 block text-sm font-medium">Límite de crédito</span><input type="number" inputMode="decimal" min={0} step="0.01" value={form.limcre} onChange={(event) => updateField("limcre", Number(event.target.value))} className="w-full" /><span className="mt-1 block text-xs text-muted-foreground">0 indica sin crédito.</span></label>
            </div>
          )}

          {error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        </div>

        <div className="flex shrink-0 justify-end gap-3 border-t border-border px-4 pb-[max(1rem,env(safe-area-inset-bottom))] pt-3 max-sm:bg-muted/30 sm:mt-4 sm:border-t-0 sm:px-6 sm:pb-6 sm:pt-2">
          <button type="button" className="min-h-11 rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted active:bg-muted max-sm:flex-1" onClick={onClose} disabled={saving}>Cancelar</button>
          <Access code={39} capability={["create", "modify"]}><button type="submit" className="inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground active:opacity-80 disabled:cursor-not-allowed disabled:opacity-60 max-sm:flex-1" disabled={saving || loading}>
            <FiSave aria-hidden="true" />{saving ? "Guardando..." : "Guardar cliente"}
          </button></Access>
        </div>
      </form>
    </dialog>
  );
}
