import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { FiX } from "react-icons/fi";
import { getCustomerCatalogs, type CreateCustomer } from "@/api/Customer";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { useCompactViewport } from "@/components/ui/useCompactViewport";
import { Field, isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import { useRncLookup } from "./useRncLookup";
export default function CustomerCreationDialog({ suggestion, initialRnc = "", sourceLabel = "Propietarios", selectionLabel = "propietario", onCancel, onCreate }: { suggestion: string; initialRnc?: string; sourceLabel?: string; selectionLabel?: string; onCancel: () => void; onCreate: (customer: CreateCustomer) => Promise<void> }) {
  const submittingRef = useRef(false);
  const compactViewport = useCompactViewport({ includeTouch: true });
  const [form, setForm] = useState<CreateCustomer>({ nomcli: suggestion.trim(), dircli: "", telcli: "", celcli: "", emacli: "", rnccli: initialRnc, codciu: 0, codtip: 0, codcon: 0, limcre: 0, discounts: [] });
  const [conditions, setConditions] = useState<SearchableSelectOption[]>([]);
  const [customerTypes, setCustomerTypes] = useState<SearchableSelectOption[]>([]);
  const [cities, setCities] = useState<SearchableSelectOption[]>([]);
  const [departments, setDepartments] = useState<SearchableSelectOption[]>([]);
  const [tab, setTab] = useState<"general" | "discounts">("general");
  const [loadingCatalogs, setLoadingCatalogs] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { estado: rncEstado, mensaje: rncMensaje, tipoMensaje: rncTipoMensaje, resultado: rncResultado, validar: validarRnc, reiniciar: reiniciarRnc, sugerirNombre } = useRncLookup();
  const setCustomerField = <K extends keyof CreateCustomer>(key: K, value: CreateCustomer[K]) => setForm((current) => ({ ...current, [key]: value }));

  useEffect(() => {
    const nombreSugerido = sugerirNombre();
    if (!nombreSugerido) return;
    setForm((current) => (current.nomcli.trim() ? current : { ...current, nomcli: nombreSugerido }));
  }, [rncResultado, sugerirNombre]);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    void getCustomerCatalogs(controller.signal)
      .then((catalogs) => {
        if (!active) return;
        const toOptions = (items: { code: number; description: string }[]) => items.map((item) => ({ value: String(item.code), text: item.description.trim() }));
        setConditions(toOptions(catalogs.conditions));
        setCustomerTypes(toOptions(catalogs.customerTypes));
        setCities(toOptions(catalogs.cities));
        setDepartments(toOptions(catalogs.departments));
        setForm((current) => ({
          ...current,
          codcon: catalogs.conditions.find((item) => item.description.trim().toUpperCase() === "CONTADO")?.code ?? catalogs.conditions[0]?.code ?? 0,
          codtip: catalogs.customerTypes.find((item) => item.description.toUpperCase().includes("PERSONALES"))?.code ?? catalogs.customerTypes[0]?.code ?? 0,
          codciu: catalogs.cities.find((item) => item.description.trim().toUpperCase() === "SANTIAGO")?.code ?? catalogs.cities[0]?.code ?? 0,
        }));
      })
      .catch((reason: unknown) => {
        if (active && !isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los catálogos del cliente."));
      })
      .finally(() => {
        if (active) setLoadingCatalogs(false);
      });
    return () => {
      active = false;
      controller.abort();
    };
  }, []);

  const discountByDepartment = new Map(form.discounts.map((item) => [item.departmentId, item.discountPercent]));
  const setDiscount = (departmentId: number, discountPercent: number) => {
    setForm((current) => ({
      ...current,
      discounts: discountPercent > 0
        ? [...current.discounts.filter((item) => item.departmentId !== departmentId), { departmentId, discountPercent }]
        : current.discounts.filter((item) => item.departmentId !== departmentId),
    }));
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (submittingRef.current) return;
    if (!form.nomcli.trim() || !form.codcon || !form.codtip || !form.codciu) {
      setError("Completa nombre, condición, tipo de cliente y ciudad.");
      setTab("general");
      return;
    }
    submittingRef.current = true;
    setSaving(true);
    setError(null);
    try {
      await onCreate({ ...form, nomcli: form.nomcli.trim(), dircli: form.dircli.trim(), telcli: form.telcli.trim(), celcli: form.celcli.trim(), emacli: form.emacli.trim(), rnccli: form.rnccli.trim() });
    } catch (reason) {
      setError(message(reason, "No se pudo crear el cliente."));
      setSaving(false);
    } finally {
      submittingRef.current = false;
    }
  };

  return (
    <div className={`fixed inset-0 z-[70] grid ${compactViewport ? "place-items-stretch overflow-hidden bg-background" : "place-items-center bg-slate-950/55 p-4 backdrop-blur-[2px]"}`}>
      <form onSubmit={submit} className={`${compactViewport ? "h-dvh max-h-dvh max-w-none rounded-none border-0" : "max-h-[92vh] max-w-3xl rounded-2xl border border-border"} flex w-full flex-col overflow-hidden bg-card shadow-2xl`} role="dialog" aria-modal="true" aria-labelledby="customer-creation-title">
        <div className={`flex shrink-0 items-start justify-between gap-4 border-b border-border ${compactViewport ? "px-4 pb-4 pt-[max(1rem,env(safe-area-inset-top))]" : "px-6 py-5"}`}>
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">{sourceLabel}</p>
            <h3 id="customer-creation-title" className="mt-1 text-xl font-bold">Crear cliente</h3>
            <p className="mt-1 text-sm text-muted-foreground">Se guardará y quedará seleccionado como {selectionLabel}.</p>
          </div>
          <button type="button" onClick={onCancel} disabled={saving} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>
        <div className={`flex shrink-0 overflow-x-auto border-b border-border ${compactViewport ? "px-2" : "px-6"}`} role="tablist" aria-label="Datos del cliente">
          <button type="button" role="tab" aria-selected={tab === "general"} onClick={() => setTab("general")} className={`shrink-0 border-b-2 px-4 py-3 text-sm font-semibold ${tab === "general" ? "border-primary text-primary" : "border-transparent text-muted-foreground hover:text-foreground"}`}>Generales</button>
          <button type="button" role="tab" aria-selected={tab === "discounts"} onClick={() => setTab("discounts")} className={`shrink-0 border-b-2 px-4 py-3 text-sm font-semibold ${tab === "discounts" ? "border-primary text-primary" : "border-transparent text-muted-foreground hover:text-foreground"}`}>Descuentos por departamento</button>
        </div>
        <div className={`min-h-0 flex-1 overflow-y-auto px-4 py-5 sm:px-6 ${compactViewport ? "overscroll-contain" : ""}`}>
          {tab === "general" ? (
            <div className="grid gap-4 sm:grid-cols-2">
              <div className="sm:col-span-2"><Field label="Nombre"><input autoFocus={!compactViewport} required maxLength={100} value={form.nomcli} onChange={(event) => setCustomerField("nomcli", event.target.value)} /></Field></div>
              <Field label="RNC / Cédula">
                <input
                  maxLength={20}
                  value={form.rnccli}
                  onChange={(event) => { setCustomerField("rnccli", event.target.value); reiniciarRnc(); }}
                  onKeyDown={(event) => { if (event.key === "Enter") { event.preventDefault(); validarRnc(event.currentTarget.value); } }}
                  onBlur={(event) => validarRnc(event.target.value)}
                />
                {rncEstado === "buscando" ? <p className="mt-1 text-xs text-muted-foreground">Validando RNC...</p> : null}
                {rncMensaje ? (
                  <p className={`mt-1 text-xs ${rncTipoMensaje === "duplicado" ? "text-destructive" : rncTipoMensaje === "advertencia" ? "text-amber-600" : "text-muted-foreground"}`}>
                    {rncMensaje}
                  </p>
                ) : null}
              </Field>
              <Field label="Condición"><SearchableSelect label="Condición" value={form.codcon ? String(form.codcon) : ""} options={conditions} placeholder={loadingCatalogs ? "Cargando condiciones..." : "Seleccionar condición"} disabled={loadingCatalogs} sheet={{ title: "Seleccionar condición", searchPlaceholder: "Buscar condición", touch: true }} onChange={(value) => setCustomerField("codcon", Number(value))} /></Field>
              <Field label="Tipo de cliente"><SearchableSelect label="Tipo de cliente" value={form.codtip ? String(form.codtip) : ""} options={customerTypes} placeholder={loadingCatalogs ? "Cargando tipos..." : "Seleccionar tipo"} disabled={loadingCatalogs} sheet={{ title: "Seleccionar tipo de cliente", searchPlaceholder: "Buscar tipo", touch: true }} onChange={(value) => setCustomerField("codtip", Number(value))} /></Field>
              <Field label="Límite de crédito"><input type="number" min={0} step="0.01" value={form.limcre} onChange={(event) => setCustomerField("limcre", Number(event.target.value))} /></Field>
              <Field label="Ciudad"><SearchableSelect label="Ciudad" value={form.codciu ? String(form.codciu) : ""} options={cities} placeholder={loadingCatalogs ? "Cargando ciudades..." : "Seleccionar ciudad"} disabled={loadingCatalogs} sheet={{ title: "Seleccionar ciudad", searchPlaceholder: "Buscar ciudad", touch: true }} onChange={(value) => setCustomerField("codciu", Number(value))} /></Field>
              <div className="sm:col-span-2"><Field label="Dirección"><input maxLength={200} value={form.dircli} onChange={(event) => setCustomerField("dircli", event.target.value)} /></Field></div>
              <Field label="Teléfono"><input maxLength={50} value={form.telcli} onChange={(event) => setCustomerField("telcli", event.target.value)} /></Field>
              <Field label="Celular"><input maxLength={20} value={form.celcli} onChange={(event) => setCustomerField("celcli", event.target.value)} /></Field>
              <div className="sm:col-span-2"><Field label="Correo"><input type="email" maxLength={150} value={form.emacli} onChange={(event) => setCustomerField("emacli", event.target.value)} /></Field></div>
            </div>
          ) : (
            <div>
              <div className="mb-4">
                <h4 className="font-semibold">Descuentos por departamento</h4>
                <p className="mt-1 text-xs text-muted-foreground">Define el porcentaje que recibirá este cliente en los productos de cada departamento.</p>
              </div>
              <div className="overflow-hidden rounded-xl border border-border">
                <table className="w-full text-sm">
                  <thead><tr><th>Departamento</th><th className="w-40">Descuento %</th></tr></thead>
                  <tbody>{departments.map((department) => (
                    <tr key={department.value}>
                      <td className="font-medium">{department.text}</td>
                      <td><input aria-label={`Descuento para ${department.text}`} type="number" min={0} max={100} step="0.01" value={discountByDepartment.get(Number(department.value)) ?? 0} onChange={(event) => setDiscount(Number(department.value), Number(event.target.value))} className="w-full" /></td>
                    </tr>
                  ))}</tbody>
                </table>
              </div>
            </div>
          )}
          {error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        </div>
        <div className={`flex shrink-0 justify-end gap-3 border-t border-border bg-muted/30 px-4 pt-3 sm:px-6 ${compactViewport ? "pb-[max(1rem,env(safe-area-inset-bottom))]" : "py-4"}`}>
          <button type="button" onClick={onCancel} disabled={saving} className="min-h-11 rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Cancelar</button>
          <Access code={39} capability="create"><button type="submit" disabled={saving || loadingCatalogs || !form.nomcli.trim() || !form.codcon || !form.codtip || !form.codciu} className="min-h-11 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-50">{saving ? "Guardando..." : "Crear y seleccionar"}</button></Access>
        </div>
      </form>
    </div>
  );
}
