import { useEffect, useMemo, useRef, useState } from "react";
import { FiCheckCircle, FiFileText, FiPlus, FiPrinter, FiSave } from "react-icons/fi";
import { useNavigate, useSearchParams } from "react-router-dom";
import { InsertarCliente, findCustomerById, obtenerCustomer, type CreateCustomer, type Customer } from "@/api/Customer";
import { convertToInvoice, getEditableInvoice, getInvoiceSource, modifyInvoice } from "@/modules/facturacion/facturacionApi";
import { documentLinesToDraft, invoicePageMode, receiptFromNcfType } from "@/modules/facturacion/facturacionLogic";
import { obtenerInventory, obtenerInventoryById, type Inventory } from "@/api/Inventory";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar, KbdHint } from "@/components/ui/ActionBar";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { getPreInvoiceEmployees, type PreInvoiceEmployee } from "@/modules/preInvoices/preInvoiceApi";
import CustomerCreationDialog from "@/Views/clientes/CustomerCreationDialog";
import {
  Field, LineTable, PaymentMethodFields, QuickAddLine, TotalRow,
  isRequestCanceled, loadAllPages, message, money, toProductOption, type DraftLine,
} from "@/Views/facturas/components/facturacionShared";
import { createGeneralInvoice, NCF_TYPE_OPTIONS, type InvoiceCreated, type InvoicePaymentInput } from "./invoiceApi";
import { calculateGeneralLine, calculateGeneralPayments, calculateGeneralTotals, roundMoney } from "./generalInvoiceCalculations";

const RECEIPTS = [{ value: "none", text: "Sin NCF · Venta sin comprobante" }, ...NCF_TYPE_OPTIONS];
const customerOption = (customer: Customer): SearchableSelectOption => ({
  value: String(customer.codcli), text: `${customer.codcli} · ${customer.nomcli.trim()}${customer.rnccli.trim() ? ` · ${customer.rnccli.trim()}` : ""}`,
});

export default function GeneralInvoicePage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const mode = useMemo(() => invoicePageMode(searchParams), [searchParams]);
  const modeKey = mode.kind === "create" ? "create" : mode.kind === "convert" ? `convert:${mode.type}:${mode.number}` : `modify:${mode.number}`;
  const canIssue = useAccess(7, "create");
  const canModify = useAccess(7, "modify");
  const canCreate = mode.kind === "modify" ? canModify : canIssue;
  const canPrint = useAccess(100, "print");
  const canCreateCustomer = useAccess(39, "create");
  const canConsultInvoices = useAccess(100);
  const customers = useRef(new Map<number, Customer>());
  const products = useRef(new Map<number, Inventory>());
  const submitting = useRef(false);
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [customerOptions, setCustomerOptions] = useState<SearchableSelectOption[]>([]);
  const [productOptions, setProductOptions] = useState<SearchableSelectOption[]>([]);
  const [employees, setEmployees] = useState<PreInvoiceEmployee[]>([]);
  const [salespersonId, setSalespersonId] = useState("");
  const [receipt, setReceipt] = useState("32");
  const [rnc, setRnc] = useState("");
  const [kind, setKind] = useState(0);
  const [dueDate, setDueDate] = useState("");
  const [lines, setLines] = useState<DraftLine[]>([]);
  const [lineKey, setLineKey] = useState(0);
  const [comment, setComment] = useState("");
  const [cashInput, setCashInput] = useState<number | null>(null);
  const [card, setCard] = useState(0);
  const [check, setCheck] = useState(0);
  const [creation, setCreation] = useState<{ suggestion: string } | null>(null);
  const [saving, setSaving] = useState(false);
  const [created, setCreated] = useState<InvoiceCreated | null>(null);
  const [error, setError] = useState<string | null>(null);
  // Documento cargado: cotización/pedido a facturar o factura a modificar (pa_inv_factura MODIFICAR).
  const [loaded, setLoaded] = useState<{ ready: boolean; blocked: string[]; originalTotal: number; modifyCredit: number | null }>({
    ready: mode.kind === "create", blocked: [], originalTotal: 0, modifyCredit: null,
  });
  const [sourceKind, setSourceKind] = useState("cotizacion");
  const [sourceNumber, setSourceNumber] = useState("");
  const ncfType = receipt === "none" ? "" : receipt;
  const exemptCustomer = customer?.noitbi === 1;
  const totals = useMemo(() => calculateGeneralTotals(lines, ncfType, exemptCustomer), [lines, ncfType, exemptCustomer]);
  const availableCredit = loaded.modifyCredit ?? Math.max(0, roundMoney((customer?.limcre ?? 0) - (customer?.balcli ?? 0)));
  const cash = cashInput ?? Math.max(0, roundMoney(totals.total - card - check));
  const payment = calculateGeneralPayments(totals.total, cash, card, check);
  const readOnly = !canCreate || saving || created !== null || !loaded.ready || loaded.blocked.length > 0;
  const headerLocked = mode.kind !== "create";
  const fiscalLocked = mode.kind === "modify";

  useEffect(() => {
    if (mode.kind === "create") { setLoaded({ ready: true, blocked: [], originalTotal: 0, modifyCredit: null }); return; }
    if (!canCreate) return;
    const controller = new AbortController();
    let active = true;
    setLoaded({ ready: false, blocked: [], originalTotal: 0, modifyCredit: null });
    setCreated(null);
    setError(null);
    const load = async () => {
      if (mode.kind === "convert") {
        const source = await getInvoiceSource(mode.type, mode.number, controller.signal);
        const owner = await findCustomerById(source.customerId);
        if (!active) return;
        customers.current.set(owner.codcli, owner);
        setCustomer(owner);
        setRnc(owner.rnccli.trim());
        setSalespersonId(source.salespersonId > 0 ? String(source.salespersonId) : "");
        setKind(source.invoiceKind);
        setComment(source.comment.slice(0, 200));
        setLines(documentLinesToDraft(source.lines));
        setLoaded({ ready: true, blocked: source.isInvoiceable ? [] : [source.reason ?? "El documento no se puede facturar."], originalTotal: 0, modifyCredit: null });
        return;
      }
      const invoice = await getEditableInvoice(mode.number, controller.signal);
      const owner = await findCustomerById(invoice.customerId);
      if (!active) return;
      customers.current.set(owner.codcli, owner);
      setCustomer(owner);
      setRnc(invoice.rnc);
      setReceipt(receiptFromNcfType(invoice.ncfType));
      setKind(invoice.invoiceKind);
      setDueDate(invoice.dueDate ? invoice.dueDate.slice(0, 10) : "");
      setSalespersonId(String(invoice.salespersonId));
      setComment(invoice.comment);
      setLines(documentLinesToDraft(invoice.lines));
      setLoaded({ ready: true, blocked: invoice.reasons, originalTotal: invoice.total, modifyCredit: invoice.availableCredit });
    };
    void load().catch(reason => {
      if (active && !isRequestCanceled(reason)) { setError(message(reason, "No se pudo cargar el documento.")); setLoaded(current => ({ ...current, ready: true, blocked: ["No se pudo cargar el documento."] })); }
    });
    return () => { active = false; controller.abort(); };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- se recarga solo al cambiar el documento pedido en la URL.
  }, [modeKey, canCreate]);

  useEffect(() => {
    if (!canCreate) return;
    const controller = new AbortController();
    let active = true;
    const report = (reason: unknown) => { if (active && !isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los datos de facturación.")); };
    void obtenerCustomer("", 1, 20, controller.signal).then(response => {
      if (!active) return;
      const valid = response.items.filter(item => item.nulo === 0);
      valid.forEach(item => customers.current.set(item.codcli, item));
      setCustomerOptions(valid.map(customerOption));
    }).catch(report);
    void obtenerInventory("", 1, 20, controller.signal).then(response => {
      if (!active) return;
      const valid = response.items.filter(item => item.nulo === 0);
      valid.forEach(item => products.current.set(item.codPro, item));
      setProductOptions(valid.map(toProductOption));
    }).catch(report);
    void loadAllPages(page => getPreInvoiceEmployees(page, controller.signal)).then(response => { if (active) setEmployees(response); }).catch(report);
    return () => { active = false; controller.abort(); };
  }, [canCreate]);

  const searchCustomers = async (search: string, signal?: AbortSignal) => {
    const response = await obtenerCustomer(search.trim(), 1, 30, signal);
    const valid = response.items.filter(item => item.nulo === 0);
    valid.forEach(item => customers.current.set(item.codcli, item));
    return valid.map(customerOption);
  };
  const chooseCustomer = (selected: Customer | null) => {
    setCustomer(selected);
    setRnc(selected?.rnccli.trim() ?? "");
    setSalespersonId(selected && employees.some(employee => employee.code === selected.codven) ? String(selected.codven) : "");
    setError(null);
  };
  const createCustomer = async (input: CreateCustomer) => {
    const saved = await InsertarCliente(input);
    customers.current.set(saved.codcli, saved);
    setCustomerOptions(current => [customerOption(saved), ...current.filter(option => option.value !== String(saved.codcli))]);
    chooseCustomer(saved);
    setCreation(null);
  };
  const searchProducts = async (search: string) => {
    const response = await obtenerInventory(search.trim(), 1, 30);
    const valid = response.items.filter(item => item.nulo === 0);
    valid.forEach(item => products.current.set(item.codPro, item));
    return valid.map(toProductOption);
  };
  const resolveProduct = async (code: number) => {
    const found = products.current.get(code) ?? await obtenerInventoryById(code);
    if (found.nulo !== 0) return null;
    products.current.set(found.codPro, found);
    return found;
  };
  const addProduct = (product: Inventory, quantity: number, price: number) => {
    if (readOnly) return;
    const existing = lines.find(line => line.productId === product.codPro);
    if (quantity + (existing?.quantity ?? 0) > product.exiPro) return "La cantidad supera la existencia disponible.";
    setLines(current => {
      const match = current.find(line => line.productId === product.codPro);
      return match
        ? current.map(line => line.productId === product.codPro ? { ...line, quantity: line.quantity + quantity } : line)
        : [...current, { productId: product.codPro, description: product.desPro.trim(), unit: product.abrUni.trim(),
          stock: product.exiPro, taxable: product.itbPro === 1, quantity, unitPrice: price, discountPercent: 0 }];
    });
    setLineKey(current => current + 1);
    setError(null);
  };

  const issue = async (print = false) => {
    if (submitting.current || created || !canCreate) return;
    if (!customer) { setError("Selecciona el cliente que se va a facturar."); return; }
    if (!salespersonId) { setError("Selecciona el vendedor."); return; }
    if (!receipt) { setError("Elige un comprobante o selecciona Sin NCF."); return; }
    if (lines.length === 0 || totals.total <= 0) { setError("Agrega productos con un total mayor que cero."); return; }
    if (lines.some(line => line.quantity <= 0 || line.quantity > line.stock || line.unitPrice < 0 || line.discountPercent < 0 || line.discountPercent > 100)) {
      setError("Revisa cantidades, existencias, precios y descuentos."); return;
    }
    if (kind === 0 && !payment.valid) { setError("Los pagos deben cubrir el total; tarjeta y cheque no pueden excederlo."); return; }
    if (kind === 1 && (!dueDate || availableCredit < totals.total)) { setError("Revisa el vencimiento y el crédito disponible del cliente."); return; }
    const payments: InvoicePaymentInput[] = kind === 1 ? [] : [
      { method: "Efectivo", amount: payment.appliedCash }, { method: "Tarjeta", amount: card }, { method: "Cheque", amount: check },
    ];
    submitting.current = true;
    setSaving(true);
    setError(null);
    try {
      const invoiceLines = lines.map(line => ({ productId: line.productId, quantity: line.quantity,
        unitPrice: line.unitPrice, discountPercent: line.discountPercent }));
      const invoice = { customerId: customer.codcli, ncfType, invoiceKind: kind, salespersonId: Number(salespersonId),
        rnc: rnc.trim(), dueDate: kind === 1 ? dueDate : null, comment, payments, lines: invoiceLines };
      const result = mode.kind === "modify"
        ? await modifyInvoice(mode.number, { originalTotal: loaded.originalTotal, salespersonId: Number(salespersonId),
          dueDate: kind === 1 ? dueDate : null, comment, payments, lines: invoiceLines })
        : mode.kind === "convert"
          ? await convertToInvoice(mode.type, mode.number, invoice)
          : await createGeneralInvoice(invoice);
      setCreated(result);
      if (print && canPrint && !result.detailsPending) navigate(`/inventario/factura/${encodeURIComponent(result.number)}/imprimir`, { state: { autoPrint: true } });
    } catch (reason) {
      setError(message(reason, "No se pudo confirmar el resultado. Revisa Facturas emitidas antes de volver a emitir."));
    } finally {
      submitting.current = false;
      setSaving(false);
    }
  };
  const reset = () => {
    if (mode.kind !== "create") { navigate("/inventario/factura-general"); return; }
    chooseCustomer(null); setLines([]); setCreated(null); setComment(""); setReceipt("32"); setKind(0);
    setDueDate(""); setCashInput(null); setCard(0); setCheck(0); setLineKey(key => key + 1);
  };
  const chosenOptions = customer && !customerOptions.some(option => option.value === String(customer.codcli))
    ? [customerOption(customer), ...customerOptions] : customerOptions;

  return (
    <section className="flex min-h-0 flex-col gap-3 text-[13px] xl:h-full" aria-labelledby="general-invoice-title"
      onKeyDown={event => { if (event.key === "F10") { event.preventDefault(); void issue(); } }}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <PageHeader id="general-invoice-title" context="Inventario · Ventas"
          title={mode.kind === "modify" ? `Modificar factura ${mode.number}` : mode.kind === "convert" ? `Facturar ${mode.type === "cotizacion" ? "cotización" : "pedido"} ${mode.number}` : "Facturación general"}
          description={mode.kind === "modify" ? "Cambia productos, vendedor, comentario y cobro. Cliente, comprobante, condición y fecha se conservan."
            : mode.kind === "convert" ? "Revisa los productos cargados del documento; al emitir, el documento queda marcado como facturado."
              : "Venta por cliente y productos, con comprobante electrónico o sin NCF."} />
        {canConsultInvoices ? <button type="button" onClick={() => navigate("/inventario/facturas")} className="inline-flex min-h-10 pointer-coarse:min-h-11 items-center gap-2 rounded-xl border border-border bg-card px-3 font-semibold hover:bg-muted active:bg-muted"><FiFileText />Facturas emitidas</button> : null}
      </div>
      {mode.kind === "create" && canIssue && !created ? <form className="flex flex-wrap items-end gap-2 rounded-2xl border border-border bg-card p-3"
        onSubmit={event => { event.preventDefault(); const value = sourceNumber.trim(); if (/^[A-Za-z0-9]{1,10}$/.test(value)) navigate(`/inventario/factura-general?origen=${sourceKind}&numero=${encodeURIComponent(value)}`); else setError("Escribe un número de documento válido."); }}>
        <Field label="Facturar documento"><SearchableSelect label="Tipo de documento a facturar" value={sourceKind} placeholder="Tipo"
          options={[{ value: "cotizacion", text: "Cotización" }, { value: "pedido", text: "Pedido" }]} onChange={setSourceKind} /></Field>
        <Field label="Número"><input value={sourceNumber} maxLength={10} onChange={event => setSourceNumber(event.target.value)} placeholder="Ej. C000000123" /></Field>
        <button type="submit" className="inline-flex min-h-11 items-center gap-2 rounded-xl border border-primary/30 px-4 font-semibold text-primary"><FiFileText />Cargar</button>
      </form> : null}
      {!loaded.ready ? <p role="status" className="rounded-xl border border-border bg-card p-3 text-muted-foreground">Cargando documento…</p> : null}
      {loaded.blocked.length > 0 ? <div role="alert" className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-amber-900">
        <p className="font-semibold">{mode.kind === "modify" ? "Esta factura no se puede modificar:" : "Este documento no se puede facturar:"}</p>
        <ul className="ml-4 list-disc">{loaded.blocked.map(reason => <li key={reason}>{reason}</li>)}</ul></div> : null}
      {mode.kind === "modify" && loaded.ready && loaded.blocked.length === 0 && !created ? <p role="note" className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900">
        Se usa el procedimiento de modificación del sistema anterior tal cual: no regenera el comprobante y su reverso de inventario devuelve una unidad por línea. Revisa la existencia después de modificar.</p> : null}
      {error ? <p role="alert" className="rounded-xl border border-destructive/20 bg-destructive/5 p-3 text-destructive">{error}</p> : null}
      {created ? <div role="status" className="flex flex-wrap items-center gap-3 rounded-xl border border-emerald-200 bg-emerald-50 p-4 text-emerald-900">
        <FiCheckCircle className="size-5" /><div className="flex-1"><p className="font-semibold">Factura {created.number} {mode.kind === "modify" ? "modificada" : "registrada"} · {money.format(created.total)}</p>
          <p className="text-xs">{created.detailsPending ? "El registro está confirmado. Recupera el comprobante desde Facturas emitidas; no vuelvas a emitir esta venta." : created.ncf ? `NCF: ${created.ncf}` : "Sin comprobante fiscal"}</p></div>
        {canConsultInvoices ? <button type="button" onClick={() => navigate(`/inventario/factura/${encodeURIComponent(created.number)}`)} className="inline-flex items-center gap-2 rounded-lg border border-emerald-300 px-3 py-2 font-semibold"><FiFileText />Ver factura</button> : null}
        <button type="button" onClick={reset} className="inline-flex items-center gap-2 rounded-lg bg-emerald-700 px-3 py-2 font-semibold text-white"><FiPlus />{mode.kind === "create" ? "Nueva factura" : "Ir a facturación general"}</button>
      </div> : null}
      <form className="flex min-h-0 flex-1 flex-col gap-3" onSubmit={event => { event.preventDefault(); void issue(); }}>
        <fieldset disabled={readOnly} className="grid min-h-0 flex-1 gap-3 xl:grid-cols-[minmax(0,1fr)_340px]">
          <div className="flex min-h-0 flex-col gap-3">
            <div className="grid gap-3 rounded-2xl border border-border bg-card p-4 shadow-sm md:grid-cols-2">
              <Field label="Cliente" wide><SearchableSelect label="Cliente a facturar" value={customer ? String(customer.codcli) : ""} disabled={readOnly || headerLocked}
                options={chosenOptions} placeholder="Buscar por código, nombre o RNC" searchOptions={searchCustomers}
                onChange={value => chooseCustomer(customers.current.get(Number(value)) ?? null)}
                createActionLabel={canCreateCustomer && !headerLocked ? "Crear cliente y usarlo en esta factura" : undefined}
                onCreateAction={canCreateCustomer && !headerLocked ? suggestion => setCreation({ suggestion }) : undefined} /></Field>
              <Field label="RNC / Cédula"><input value={rnc} maxLength={15} disabled={fiscalLocked} onChange={event => setRnc(event.target.value)} placeholder="Según el comprobante" /></Field>
              <Field label="Vendedor"><SearchableSelect label="Vendedor" disabled={readOnly} value={salespersonId}
                options={employees.map(employee => ({ value: String(employee.code), text: employee.name }))} placeholder="Seleccionar vendedor" onChange={setSalespersonId} /></Field>
              {customer ? <p className="text-xs text-muted-foreground md:col-span-2">{[customer.dircli.trim(), customer.telcli.trim(), exemptCustomer ? "Cliente sin ITBIS" : ""].filter(Boolean).join(" · ")}</p> : null}
            </div>
            <div className="flex min-h-60 flex-1 flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
              <div className="flex items-center justify-between border-b border-border px-4 py-3"><h2 className="font-semibold">Productos</h2><span className="text-xs text-muted-foreground">{lines.length} líneas · precios con ITBIS incluido</span></div>
              {!readOnly ? <QuickAddLine key={lineKey} layout="container" productOptions={productOptions} searchProducts={searchProducts} resolveProduct={resolveProduct} onAdd={addProduct} onError={setError} /> : null}
              <div className="min-h-0 flex-1 overflow-y-auto"><LineTable lines={lines} readOnly={readOnly}
                updateLine={(id, changes) => setLines(current => current.map(line => line.productId === id ? { ...line, ...changes } : line))}
                removeLine={id => setLines(current => current.filter(line => line.productId !== id))}
                calculateTotals={line => calculateGeneralLine(line, ncfType, exemptCustomer)} />
                {lines.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">Busca un producto para comenzar la factura.</p> : null}</div>
            </div>
            <Field label="Comentario"><textarea value={comment} maxLength={200} rows={2} onChange={event => setComment(event.target.value)} placeholder="Observaciones de la venta" className="w-full resize-none" /></Field>
          </div>
          <aside className="flex flex-col gap-4 rounded-2xl border border-primary/20 bg-card p-4 shadow-sm">
            <h2 className="border-b border-border pb-3 text-sm font-semibold">Comprobante y cobro</h2>
            <Field label="Comprobante"><SearchableSelect label="Comprobante fiscal" disabled={readOnly || fiscalLocked} value={receipt} options={RECEIPTS}
              placeholder="Elegir comprobante" onChange={value => { setReceipt(value); if (value === "45") setKind(1); }} /></Field>
            <Field label="Condición"><SearchableSelect label="Condición de factura" disabled={readOnly || fiscalLocked || ncfType === "45"} value={String(kind)}
              options={[{ value: "0", text: "Contado" }, { value: "1", text: "Crédito" }]} placeholder="Condición" onChange={value => setKind(Number(value))} /></Field>
            {kind === 1 ? <>
              <Field label="Vencimiento"><input type="date" required value={dueDate} onChange={event => setDueDate(event.target.value)} /></Field>
              <div className="rounded-xl border border-border bg-muted/30 p-3 text-xs"><p>Crédito disponible: <strong>{money.format(availableCredit)}</strong></p><p className="mt-2 text-muted-foreground">El total se registrará pendiente de cobro en la cuenta del cliente.</p></div>
            </> : <div><PaymentMethodFields cashAmount={cash} cardAmount={card} checkAmount={check} onCashChange={setCashInput} onCardChange={setCard} onCheckChange={setCheck} />
              <p className="mt-2 flex justify-between text-xs"><span>Vuelto</span><strong className="tabular-nums">{money.format(payment.change)}</strong></p></div>}
            <div className="mt-auto space-y-2 border-t border-border pt-4"><TotalRow label="Subtotal" value={totals.subtotal} /><TotalRow label="Descuento" value={-totals.discount} /><TotalRow label="ITBIS" value={totals.tax} />
              <p className="flex items-center justify-between border-t border-border pt-3"><span className="font-semibold">Total</span><strong className="text-2xl tabular-nums text-primary">{money.format(totals.total)}</strong></p></div>
          </aside>
        </fieldset>
        {/* Total y Emitir fijos al pie en móvil y tablet (QA-UI-010); en escritorio alto, pie normal a la derecha. */}
        {!created && canCreate && loaded.ready && loaded.blocked.length === 0 ? <ActionBar label={`Total · ${lines.length} ${lines.length === 1 ? "línea" : "líneas"}`} value={money.format(totals.total)} desktop="actions-only" aria-label="Emitir factura">
          {canPrint ? <button type="button" disabled={saving} onClick={() => void issue(true)} aria-label="Emitir e imprimir" className="inline-flex min-h-11 items-center gap-2 rounded-xl border border-primary/30 bg-card px-4 font-semibold text-primary disabled:opacity-50"><FiPrinter /><span className="action-bar-secondary-label">Emitir e imprimir</span></button> : null}
          <button type="submit" disabled={saving} className="action-bar-primary inline-flex min-h-11 items-center gap-2 whitespace-nowrap rounded-2xl bg-primary px-5 text-base font-semibold text-primary-foreground disabled:opacity-50 desktop-fit:rounded-xl desktop-fit:text-sm"><FiSave />{saving ? (mode.kind === "modify" ? "Guardando..." : "Emitiendo...") : mode.kind === "modify" ? <><KbdHint>F10 · </KbdHint>Guardar <span className="hidden sm:inline">modificación</span></> : <><KbdHint>F10 · </KbdHint>Emitir <span className="hidden sm:inline">factura</span></>}</button>
        </ActionBar> : null}
      </form>
      {creation ? <CustomerCreationDialog suggestion={creation.suggestion} sourceLabel="Facturación general" selectionLabel="cliente" onCancel={() => setCreation(null)} onCreate={createCustomer} /> : null}
    </section>
  );
}
