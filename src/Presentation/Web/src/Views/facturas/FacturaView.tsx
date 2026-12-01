import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiCheck, FiFileText, FiHash, FiPrinter, FiSave, FiTool, FiTruck, FiUser, FiX } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { findCustomerById, InsertarCliente, obtenerCustomer, type CreateCustomer, type Customer } from "@/api/Customer";
import { obtenerInventory, obtenerInventoryById, type Inventory } from "@/api/Inventory";
import { getVehiculo, getVehiculos } from "@/api/Vehiculos";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar, KbdHint } from "@/components/ui/ActionBar";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import {
  createInvoice,
  createInvoiceFromPreInvoice,
  NCF_TYPE_OPTIONS,
  type CreateInvoiceDirectInput,
  type InvoicePaymentInput,
} from "@/modules/invoices/invoiceApi";
import { getPreInvoice, getPreInvoiceEmployees, getPreInvoices, PRE_INVOICE_STATUS_LABELS, type PreInvoice, type PreInvoiceEmployee, type PreInvoiceSummary } from "@/modules/preInvoices/preInvoiceApi";
import { calculateCreditSplit, calculateInvoiceTotals, TAX_EXEMPT_NCF_TYPES } from "@/modules/invoices/invoiceCalculations";
import { DEFAULT_CHANGE_CODE } from "@/modules/vehicles/oilChangeSchedule";
import type { Vehiculo } from "@/Types/vehiculo";
import Pagination from "../clientes/Pagination";
import CustomerCreationDialog from "../clientes/CustomerCreationDialog";
import { useRncLookup } from "../clientes/useRncLookup";
import {
  Field, FieldLabel, LineTable, PaymentMethodFields, QuickAddLine, Stat, TotalRow,
  ChangeScheduleFields, isRequestCanceled, loadAllPages, message, money, toProductOption, toVehicleOption, vehicleChangeCodes,
  type DraftLine,
} from "./components/facturacionShared";

interface ConvertedInvoice {
  number: string;
  ncf: string;
  total: number;
  creditAmount: number;
  paidAmount: number;
  ownerAssignmentPending?: boolean;
}

export default function FacturaView() {
  const navigate = useNavigate();
  const vehicleCache = useRef(new Map<number, Vehiculo>());
  const productCache = useRef(new Map<number, Inventory>());
  // true en cuanto el usuario edita "Efectivo" a mano; mientras sea false, Efectivo se
  // auto-ajusta al resto del total (total - tarjeta - cheque) para cubrir sin fricción el
  // caso más común (pagar todo en efectivo).
  const cashTouchedRef = useRef(false);

  const [vehicle, setVehicle] = useState<Vehiculo | null>(null);
  const [vehicleOptions, setVehicleOptions] = useState<SearchableSelectOption[]>([]);
  const [vehicleSelectKey, setVehicleSelectKey] = useState(0);
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [invoiceCustomer, setInvoiceCustomer] = useState<Customer | null>(null);
  const [invoiceCustomerOptions, setInvoiceCustomerOptions] = useState<SearchableSelectOption[]>([]);
  const [invoiceCustomerSelectKey, setInvoiceCustomerSelectKey] = useState(0);
  const [customerCreationOpen, setCustomerCreationOpen] = useState(false);
  const [rnc, setRnc] = useState("");
  const { estado: rncEstado, mensaje: rncMensaje, tipoMensaje: rncTipoMensaje, resultado: rncResultado, validar: validarRnc, reiniciar: reiniciarRnc } = useRncLookup();

  const [productOptions, setProductOptions] = useState<SearchableSelectOption[]>([]);
  const [productSelectKey, setProductSelectKey] = useState(0);
  const [lines, setLines] = useState<DraftLine[]>([]);

  const [employees, setEmployees] = useState<PreInvoiceEmployee[]>([]);
  const [employeeIds, setEmployeeIds] = useState<string[]>([]);
  const [salespersonId, setSalespersonId] = useState("");

  // "32" (Factura de Consumo Electrónica) es el e-NCF más usado en el taller; se deja
  // preseleccionado pero el usuario puede cambiarlo libremente.
  const [ncfType, setNcfType] = useState("32");
  const [invoiceKind, setInvoiceKind] = useState<0 | 1>(0);
  const [dueDate, setDueDate] = useState("");
  const [cashAmount, setCashAmount] = useState(0);
  const [cardAmount, setCardAmount] = useState(0);
  const [checkAmount, setCheckAmount] = useState(0);

  const [currentMileage, setCurrentMileage] = useState(0);
  // Km del próximo cambio (kmscam). Se sugiere con el intervalo del vehículo mientras el usuario no lo escriba.
  const [changeIntervalCode, setChangeIntervalCode] = useState(DEFAULT_CHANGE_CODE);
  const [changeTimeCode, setChangeTimeCode] = useState(DEFAULT_CHANGE_CODE);
  const [comment, setComment] = useState("");

  const [preInvoiceNumber, setPreInvoiceNumber] = useState(0);
  const [preInvoiceClosed, setPreInvoiceClosed] = useState(false);
  const [storedPreInvoice, setStoredPreInvoice] = useState<PreInvoice | null>(null);
  const isConsultation = storedPreInvoice?.status === "invoiced";
  const [preInvoiceModalOpen, setPreInvoiceModalOpen] = useState(false);
  const [loadingPreInvoice, setLoadingPreInvoice] = useState(false);

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<ConvertedInvoice | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void loadAllPages((page) => getPreInvoiceEmployees(page, controller.signal))
      .then(setEmployees)
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los empleados."));
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const customerId = rncResultado?.clienteExistente?.codcli;
    if (preInvoiceClosed || !customerId || customerId === invoiceCustomer?.codcli) return;

    let active = true;
    void findCustomerById(customerId)
      .then((found) => { if (active) setInvoiceCustomer(found); })
      .catch(() => undefined);
    return () => { active = false; };
  }, [invoiceCustomer?.codcli, rncResultado?.clienteExistente?.codcli, preInvoiceClosed]);

  useEffect(() => {
    const controller = new AbortController();
    void getVehiculos("", 1, 20, controller.signal)
      .then((response) => {
        response.items.forEach((item) => vehicleCache.current.set(item.codVeh, item));
        setVehicleOptions(response.items.map(toVehicleOption));
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los vehículos."));
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void obtenerInventory("", 1, 20, controller.signal)
      .then((response) => {
        const products = response.items.filter((item) => item.nulo === 0);
        products.forEach((item) => productCache.current.set(item.codPro, item));
        setProductOptions(products.map(toProductOption));
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los productos."));
      });
    return () => controller.abort();
  }, []);

  const totals = useMemo(() => {
    if (!preInvoiceClosed || !storedPreInvoice) return calculateInvoiceTotals(lines, ncfType);
    if (isConsultation) return { subtotal: storedPreInvoice.subtotal, discount: storedPreInvoice.discount, tax: storedPreInvoice.tax, total: storedPreInvoice.total };
    return {
      subtotal: storedPreInvoice.subtotal, discount: storedPreInvoice.discount,
      tax: TAX_EXEMPT_NCF_TYPES.has(ncfType) ? 0 : storedPreInvoice.tax,
      total: TAX_EXEMPT_NCF_TYPES.has(ncfType) ? storedPreInvoice.subtotal : storedPreInvoice.total,
    };
  }, [lines, ncfType, preInvoiceClosed, storedPreInvoice, isConsultation]);
  const creditSplit = calculateCreditSplit(totals.total, invoiceCustomer?.limcre ?? 0, invoiceCustomer?.balcli ?? 0);
  const amountToCollect = invoiceKind === 1 ? creditSplit.paymentDue : totals.total;
  const paymentsTotal = cashAmount + cardAmount + checkAmount;
  // El efectivo tecleado puede ser mayor a lo que hace falta cobrar (p. ej. pagan con 1000 una
  // factura de 915): requiredCash es lo que realmente falta cubrir en efectivo, changeDue es el
  // vuelto a devolver, y appliedCash es lo que efectivamente se aplica a la venta (lo que se
  // manda a facturar). Solo el efectivo admite sobrepago; tarjeta/cheque se tratan como montos
  // exactos, igual que antes.
  const requiredCash = Math.max(0, Math.round((amountToCollect - cardAmount - checkAmount + Number.EPSILON) * 100) / 100);
  const changeDue = Math.max(0, Math.round((cashAmount - requiredCash + Number.EPSILON) * 100) / 100);
  const appliedCash = Math.round((cashAmount - changeDue + Number.EPSILON) * 100) / 100;
  const paymentsInsufficient = lines.length > 0 ? paymentsTotal - changeDue < amountToCollect - 0.01 : false;

  // Efectivo actúa como "resto" del total mientras el usuario no lo edite a mano: cubre sin
  // fricción el caso de pagar todo en efectivo, y si se llena Tarjeta/Cheque, Efectivo absorbe
  // la diferencia automáticamente.
  useEffect(() => {
    if (isConsultation || cashTouchedRef.current) return;
    const remainder = Math.max(0, Math.round((amountToCollect - cardAmount - checkAmount + Number.EPSILON) * 100) / 100);
    setCashAmount(remainder);
  }, [amountToCollect, cardAmount, checkAmount, isConsultation]);

  const searchVehicles = async (search: string): Promise<SearchableSelectOption[]> => {
    const response = await getVehiculos(search.trim(), 1, 20);
    response.items.forEach((item) => vehicleCache.current.set(item.codVeh, item));
    const options = response.items.map(toVehicleOption);
    setVehicleOptions(options);
    return options;
  };

  const searchInvoiceCustomers = async (search: string): Promise<SearchableSelectOption[]> => {
    const response = await obtenerCustomer(search.trim(), 1, 25);
    const options = response.items.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() }));
    setInvoiceCustomerOptions(options);
    return options;
  };

  const chooseInvoiceCustomer = async (value: string) => {
    const selected = await findCustomerById(Number(value));
    setInvoiceCustomer(selected);
    setInvoiceCustomerOptions((current) => [{ value: String(selected.codcli), text: selected.nomcli.trim() }, ...current.filter((option) => option.value !== value)]);
    setInvoiceCustomerSelectKey((current) => current + 1);
    setRnc(selected.rnccli.trim());
    validarRnc(selected.rnccli, selected.codcli);
  };

  const searchProducts = async (search: string): Promise<SearchableSelectOption[]> => {
    const response = await obtenerInventory(search.trim(), 1, 20);
    // Solo productos activos (nulo=0) son elegibles: el backend exige nulo=0 al facturar.
    const products = response.items.filter((item) => item.nulo === 0);
    products.forEach((item) => productCache.current.set(item.codPro, item));
    const options = products.map(toProductOption);
    setProductOptions(options);
    return options;
  };

  const resolveProductByCode = async (code: number): Promise<Inventory | null> => {
    const cached = productCache.current.get(code);
    if (cached) return cached.nulo === 0 ? cached : null;
    try {
      const found = await obtenerInventoryById(code);
      if (found.nulo !== 0) return null;
      productCache.current.set(found.codPro, found);
      return found;
    } catch {
      return null;
    }
  };

  const addProductLine = (product: Inventory, quantity: number, unitPrice: number) => {
    if (preInvoiceClosed) return "La pre-factura est\u00e1 cerrada; sus productos no admiten cambios.";
    setResult(null);
    setLines((current) => {
      const existing = current.find((line) => line.productId === product.codPro);
      if (existing) {
        return current.map((line) =>
          line.productId === product.codPro ? { ...line, quantity: line.quantity + quantity } : line,
        );
      }
      return [
        ...current,
        {
          productId: product.codPro,
          description: product.desPro.trim(),
          unit: product.abrUni.trim(),
          stock: product.exiPro,
          taxable: product.itbPro === 1,
          quantity,
          unitPrice,
          discountPercent: 0,
        },
      ];
    });
    setProductSelectKey((current) => current + 1);
  };

  const updateLine = (productId: number, changes: Partial<DraftLine>) => {
    if (preInvoiceClosed) return;
    setResult(null);
    setLines((current) => current.map((line) => (line.productId === productId ? { ...line, ...changes } : line)));
  };

  const chooseVehicle = (value: string) => {
    if (preInvoiceClosed) return;
    const selected = vehicleCache.current.get(Number(value)) ?? null;
    setVehicle(selected);
    setCustomer(null);
    setInvoiceCustomer(null);
    setRnc("");
    reiniciarRnc();
    setResult(null);
    const codes = vehicleChangeCodes(selected);
    setChangeIntervalCode(codes.intervalCode);
    setChangeTimeCode(codes.timeCode);
    if (selected) {
      void findCustomerById(selected.codCli)
        .then((found) => {
          setCustomer(found);
          setInvoiceCustomer(found);
          setRnc(found.rnccli.trim());
          validarRnc(found.rnccli, found.codcli);
        })
        .catch(() => { setCustomer(null); setInvoiceCustomer(null); });
    }
  };

  const loadPreInvoice = async (targetNumber: number) => {
    if (loadingPreInvoice) return;
    setLoadingPreInvoice(true);
    setError(null);
    setResult(null);
    cashTouchedRef.current = false;
    try {
      const preInvoice = await getPreInvoice(targetNumber);
      if (!preInvoice.canInvoice && preInvoice.status !== "invoiced") {
        throw new Error(`La prefactura #${preInvoice.number} está anulada y no admite facturación.`);
      }
      if (preInvoice.vehicleId <= 0) {
        throw new Error("La placa de esta pre-factura ya no está asociada a un vehículo.");
      }
      const [loadedVehicle, ...products] = await Promise.all([
        getVehiculo(preInvoice.vehicleId),
        ...(preInvoice.status === "invoiced" ? [] : preInvoice.lines.map((line) => obtenerInventoryById(line.productId))),
      ]);
      vehicleCache.current.set(loadedVehicle.codVeh, loadedVehicle);
      setVehicleOptions((current) => [
        toVehicleOption(loadedVehicle),
        ...current.filter((option) => option.value !== String(loadedVehicle.codVeh)),
      ]);
      products.forEach((product) => productCache.current.set(product.codPro, product));
      setVehicle(loadedVehicle);
      setLines(
        preInvoice.lines.map((line, index) => ({
          productId: line.productId,
          description: line.description,
          unit: line.unit,
          stock: products[index]?.exiPro ?? 0,
          taxable: preInvoice.status === "invoiced" ? line.tax > 0 : (products[index]?.itbPro ?? 0) === 1,
          quantity: line.quantity,
          unitPrice: line.unitPrice,
          discountPercent: line.discountPercent,
        })),
      );
      setCurrentMileage(preInvoice.currentMileage);
      const vehicleCodes = vehicleChangeCodes(loadedVehicle);
      setChangeIntervalCode(preInvoice.changeIntervalCode || vehicleCodes.intervalCode);
      setChangeTimeCode(preInvoice.changeTimeCode || vehicleCodes.timeCode);
      setEmployeeIds(preInvoice.employeeIds.map(String));
      setComment(preInvoice.comment);
      setPreInvoiceNumber(preInvoice.number);
      setPreInvoiceClosed(!preInvoice.isEditable);
      setStoredPreInvoice(preInvoice);
      setSalespersonId("");
      setNcfType("32");
      setInvoiceKind(0);
      setDueDate("");
      setCashAmount(preInvoice.canInvoice ? preInvoice.total : 0);
      setCardAmount(0);
      setCheckAmount(0);
      setVehicleSelectKey((current) => current + 1);
      setProductSelectKey((current) => current + 1);
      try {
        const foundCustomer = await findCustomerById(preInvoice.clientId);
        setCustomer(foundCustomer);
        setInvoiceCustomer(foundCustomer);
        setInvoiceCustomerOptions([{ value: String(foundCustomer.codcli), text: foundCustomer.nomcli.trim() }]);
        setInvoiceCustomerSelectKey((current) => current + 1);
        setRnc(foundCustomer.rnccli.trim());
        validarRnc(foundCustomer.rnccli, foundCustomer.codcli);
      } catch {
        setCustomer(null);
        setInvoiceCustomer(null);
      }
    } catch (reason) {
      setError(message(reason, "No se pudo cargar la pre-factura."));
    } finally {
      setLoadingPreInvoice(false);
    }
  };

  const employeeOptions = useMemo(
    () => employees.map((employee) => ({ value: String(employee.code), text: employee.name })),
    [employees],
  );

  const clearForm = () => {
    setVehicle(null);
    setCustomer(null);
    setInvoiceCustomer(null);
    setRnc("");
    setLines([]);
    setEmployeeIds([]);
    setSalespersonId("");
    setNcfType("32");
    setInvoiceKind(0);
    setDueDate("");
    cashTouchedRef.current = false;
    setCashAmount(0);
    setCardAmount(0);
    setCheckAmount(0);
    setCurrentMileage(0);
    setChangeIntervalCode(DEFAULT_CHANGE_CODE);
    setChangeTimeCode(DEFAULT_CHANGE_CODE);
    setComment("");
    setPreInvoiceNumber(0);
    setPreInvoiceClosed(false);
    setStoredPreInvoice(null);
    setError(null);
    setVehicleSelectKey((current) => current + 1);
    setProductSelectKey((current) => current + 1);
  };

  const createInvoiceCustomer = async (customerToCreate: CreateCustomer) => {
    const created = await InsertarCliente(customerToCreate);
    setInvoiceCustomer(created);
    setInvoiceCustomerOptions((current) => [{ value: String(created.codcli), text: created.nomcli.trim() }, ...current.filter((option) => option.value !== String(created.codcli))]);
    setInvoiceCustomerSelectKey((current) => current + 1);
    setRnc(created.rnccli.trim());
    validarRnc(created.rnccli, created.codcli);
    setCustomerCreationOpen(false);
  };

  const processInvoice = async (printAfterProcessing = false) => {
    if (saving || loadingPreInvoice || isConsultation) return;
    setError(null);
    setResult(null);
    if (!vehicle) { setError("Selecciona el vehículo que se va a facturar."); return; }
    if (lines.length === 0) { setError("Agrega al menos un producto a la factura."); return; }
    if (lines.some((line) => line.quantity <= 0 || line.unitPrice < 0 || line.discountPercent < 0 || line.discountPercent > 100)) {
      setError("Revisa cantidad, precio y descuento de los productos.");
      return;
    }
    if (!ncfType) { setError("Selecciona el tipo de comprobante fiscal (e-NCF)."); return; }
    if (!salespersonId) { setError("Selecciona el vendedor."); return; }
    if (invoiceKind === 1 && invoiceCustomer?.codcli === 1) { setError("Selecciona un cliente identificado para facturar a crédito."); return; }
    if (invoiceKind === 1 && !dueDate) { setError("Especifica la fecha de vencimiento de la factura a crédito."); return; }
    if (paymentsInsufficient || Math.round((paymentsTotal - changeDue + Number.EPSILON) * 100) / 100 !== amountToCollect) { setError(`Los pagos deben cubrir ${money.format(amountToCollect)} después del credito aplicado.`); return; }

    // Se manda appliedCash (no el efectivo tecleado) para que la suma de pagos cuadre exacto con
    // el total: el vuelto es un concepto de UI, no se factura.
    const candidatePayments: InvoicePaymentInput[] = [
      { method: "Efectivo", amount: appliedCash },
      { method: "Tarjeta", amount: cardAmount },
      { method: "Cheque", amount: checkAmount },
    ];
    const payments = candidatePayments.filter((payment) => payment.amount > 0);

    const input: CreateInvoiceDirectInput = {
      vehicleId: vehicle.codVeh,
      ncfType,
      invoiceKind,
      salespersonId: Number(salespersonId),
      rnc: rnc.trim() || null,
      customerId: invoiceCustomer?.codcli ?? customer?.codcli ?? null,
      dueDate: invoiceKind === 1 ? dueDate : null,
      currentMileage,
      changeIntervalCode,
      changeTimeCode,
      employeeIds: employeeIds.map(Number),
      comment,
      preInvoiceNumber,
      payments,
      lines: lines.map((line) => ({
        productId: line.productId,
        quantity: line.quantity,
        unitPrice: line.unitPrice,
        discountPercent: line.discountPercent,
      })),
    };

    setSaving(true);
    try {
      const created = preInvoiceClosed
        ? await createInvoiceFromPreInvoice({ preInvoiceNumber, customerId: invoiceCustomer?.codcli ?? customer?.codcli ?? null, ncfType, invoiceKind, salespersonId: Number(salespersonId), dueDate: invoiceKind === 1 ? dueDate : null, payments })
        : await createInvoice(input);
      if (preInvoiceNumber > 0 && storedPreInvoice) {
        setPreInvoiceClosed(true);
        setStoredPreInvoice({ ...storedPreInvoice, status: "invoiced", isEditable: false, canInvoice: false, invoiceNumber: created.number });
        await loadPreInvoice(preInvoiceNumber);
      } else {
        clearForm();
      }
      setResult({ number: created.number, ncf: created.ncf, total: created.total, creditAmount: created.creditAmount, paidAmount: created.paidAmount, ownerAssignmentPending: created.ownerAssignmentPending });
      if (printAfterProcessing) {
        navigate(`/inventario/factura/${created.number}/imprimir`, { state: { autoPrint: true } });
      }
    } catch (reason) {
      setError(message(reason, "No se pudo generar la factura."));
    } finally {
      setSaving(false);
    }
  };

  // Atajos de teclado del sistema legacy: F9 abre la pre-factura, F10 procesa la factura y
  // Escape cierra el modal de pre-factura abierto. Se registran a nivel de window para que
  // funcionen sin importar dónde esté el foco, igual que en la pantalla original.
  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "F9") {
        event.preventDefault();
        if (!saving) setPreInvoiceModalOpen(true);
      } else if (event.key === "F10") {
        event.preventDefault();
        void processInvoice();
      } else if (event.key === "Escape") {
        setPreInvoiceModalOpen((current) => {
          if (current) event.preventDefault();
          return false;
        });
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  });

  return (
    <section className="flex min-h-0 flex-col gap-3 text-[13px] xl:h-full" aria-labelledby="invoice-title">
      <div className="shrink-0">
        <PageHeader
          id="invoice-title"
          context="Inventario · Vehículos"
          title="Facturación"
          description="Genera una factura fiscal (e-NCF) desde cero o a partir de una pre-factura del taller."
        />
      </div>
      <div className="shrink-0 rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] px-4 py-2.5 shadow-sm">
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <p className="text-[10px] font-bold uppercase tracking-[.14em] text-primary">
              {isConsultation ? `Consulta de prefactura #${preInvoiceNumber}` : preInvoiceNumber > 0 ? `Facturando pre-factura #${preInvoiceNumber}` : "Factura nueva"}
            </p>
            <p className="mt-0.5 hidden text-xs text-muted-foreground lg:block">
              Carga una pre-factura del taller para traer sus productos, o factura directamente.
            </p>
          </div>
          <button
            type="button"
            onClick={() => setPreInvoiceModalOpen(true)}
            disabled={saving || loadingPreInvoice}
            className="inline-flex min-h-9 items-center gap-2 rounded-xl border border-primary/20 bg-card px-3 text-sm font-semibold text-primary hover:border-primary/40 hover:bg-primary/[.04] active:bg-primary/10 disabled:opacity-50 pointer-coarse:min-h-11"
          >
            <FiFileText />
            {loadingPreInvoice ? "Cargando..." : <><KbdHint>F9 · </KbdHint>Pre-Factura</>}
          </button>
        </div>
      </div>

      {isConsultation ? <p role="status" className="text-sm text-muted-foreground">Prefactura facturada: factura {storedPreInvoice?.invoiceNumber}. Solo consulta; no admite agregar, editar ni volver a facturar.</p> : preInvoiceClosed ? <p role="status" className="text-sm text-muted-foreground">Prefactura cerrada: se facturarán los datos guardados. Puedes elegir el comprobante y registrar el pago.</p> : null}
      <form onSubmit={(event) => { event.preventDefault(); void processInvoice(); }} className="flex flex-col gap-3 [&_input:not([type=checkbox])]:min-h-9 [&_input:not([type=checkbox])]:py-1.5 [&_select]:min-h-9 [&_select]:py-1.5 [&_textarea]:py-1.5 xl:min-h-0 xl:flex-1">
        <div className="grid shrink-0 gap-3 lg:grid-cols-[minmax(0,1.4fr)_minmax(320px,.6fr)]">
          <div className="overflow-visible rounded-2xl border border-border bg-card shadow-sm">
            <div className="flex items-center gap-2.5 border-b border-border px-4 py-2.5">
              <div className="grid size-8 place-items-center rounded-xl bg-primary/[.08] text-primary"><FiTruck /></div>
              <div>
                <h2 className="text-sm font-semibold">Vehículo y cliente</h2>
                <p className="text-xs text-muted-foreground">Si el vehículo no existe créalo primero desde Pre-factura o Vehículos.</p>
              </div>
            </div>
            <div className="grid gap-3 p-4 md:grid-cols-2 xl:grid-cols-3">
              <Field label="Placa o vehículo" wide>
                <SearchableSelect
                  key={vehicleSelectKey}
                  disabled={preInvoiceClosed}
                  label="Placa o vehículo"
                  value={vehicle ? String(vehicle.codVeh) : ""}
                  options={vehicle && !vehicleOptions.some((option) => option.value === String(vehicle.codVeh))
                    ? [toVehicleOption(vehicle), ...vehicleOptions]
                    : vehicleOptions}
                  placeholder="Buscar por placa, vehículo o cliente"
                  searchOptions={searchVehicles}
                  onChange={chooseVehicle}
                />
              </Field>
              {preInvoiceNumber > 0 && preInvoiceClosed && !isConsultation ? <Field label="Cliente que recibe la factura" wide>
                <SearchableSelect key={invoiceCustomerSelectKey} label="Cliente que recibe la factura" value={invoiceCustomer ? String(invoiceCustomer.codcli) : ""} options={invoiceCustomerOptions} placeholder="Buscar cliente" searchOptions={searchInvoiceCustomers} sheet={{ title: "Seleccionar cliente", searchPlaceholder: "Buscar cliente", touch: true }} createActionLabel="Crear cliente nuevo" onCreateAction={() => setCustomerCreationOpen(true)} onChange={(value) => { void chooseInvoiceCustomer(value).catch((reason) => setError(message(reason, "No se pudo cargar el cliente."))); }} />
                {invoiceCustomer?.codcli === 1 ? <span className="mt-1 block text-xs font-medium text-amber-700">El cliente provisional solo admite facturación de contado.</span> : null}
              </Field> : null}
              <Field label="RNC / Cédula">
                <input
                  disabled={preInvoiceClosed}
                  value={rnc}
                  maxLength={15}
                  onChange={(event) => { setRnc(event.target.value); reiniciarRnc(); }}
                  onKeyDown={(event) => { if (event.key === "Enter") { event.preventDefault(); validarRnc(event.currentTarget.value, invoiceCustomer?.codcli ?? customer?.codcli); } }}
                  onBlur={(event) => validarRnc(event.target.value, invoiceCustomer?.codcli ?? customer?.codcli)}
                  placeholder="Opcional según tipo de e-NCF"
                />
                {rncEstado === "buscando" ? <p className="mt-1 text-xs text-muted-foreground">Validando RNC...</p> : null}
                {rncMensaje ? (
                  <p className={`mt-1 text-xs ${rncTipoMensaje === "duplicado" ? "text-destructive" : rncTipoMensaje === "advertencia" ? "text-amber-600" : "text-muted-foreground"}`}>
                    {rncMensaje}
                  </p>
                ) : null}
                {!preInvoiceClosed && rncEstado === "listo" && !rncResultado?.clienteExistente && (rncResultado?.clientesEncontrados.length ?? 0) === 0 ? (
                  <Access code={39} capability="create"><button type="button" className="mt-1 text-xs font-semibold text-primary underline-offset-2 hover:underline" onClick={() => setCustomerCreationOpen(true)}>
                    Crear cliente y usarlo en esta factura
                  </button></Access>
                ) : null}
              </Field>
              <Field label="Crédito del cliente facturado"><input disabled={preInvoiceClosed} readOnly value={invoiceCustomer ? invoiceCustomer.limcre > 0 ? `Con credito · Límite ${money.format(invoiceCustomer.limcre)}` : "Sin credito" : "Selecciona un cliente"} className="bg-muted/40 text-muted-foreground" /></Field>
              <Field label="Teléfono"><input disabled={preInvoiceClosed} value={invoiceCustomer?.telcli.trim() ?? ""} readOnly placeholder="—" className="bg-muted/40 text-muted-foreground" /></Field>
              <ChangeScheduleFields
                disabled={preInvoiceClosed}
                currentMileage={currentMileage}
                intervalCode={changeIntervalCode}
                timeCode={changeTimeCode}
                onCurrentMileageChange={setCurrentMileage}
                onIntervalCodeChange={setChangeIntervalCode}
                onTimeCodeChange={setChangeTimeCode}
              />
              <Field label="Atendido por" wide><SearchableSelect disabled={preInvoiceClosed} multiple maxSelected={3} label="Empleados" value={employeeIds} options={employeeOptions} placeholder="Seleccionar hasta 3 empleados" onChange={setEmployeeIds} /></Field>
              <label className="md:col-span-2 xl:col-span-3">
                <FieldLabel>Comentario</FieldLabel>
                <textarea disabled={preInvoiceClosed} value={comment} maxLength={400} onChange={(event) => setComment(event.target.value)} rows={3} className="min-h-20 w-full resize-none" placeholder="Observaciones para el taller o la caja..." />
              </label>
            </div>
          </div>
          <aside className="overflow-hidden rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] shadow-sm">
            <div className="border-b border-[#dfe3ff] px-4 py-2.5"><p className="text-xs font-semibold uppercase tracking-[.14em] text-primary">Datos de facturación</p></div>
            <div className="grid gap-3 p-4">
              {isConsultation ? <div className="rounded-xl border border-border bg-card px-3 py-3 text-sm"><p className="font-semibold">Factura {storedPreInvoice?.invoiceNumber}</p><p className="mt-1 text-muted-foreground">Prefactura facturada. Solo consulta.</p><Access capability="print"><button type="button" onClick={() => navigate(`/inventario/factura/${storedPreInvoice?.invoiceNumber}/imprimir`)} className="mt-3 rounded-lg border border-primary/25 px-3 py-2 font-semibold text-primary">Ver factura</button></Access></div> : <>
              <Field label="Tipo de comprobante (e-NCF)"><SearchableSelect label="Tipo de comprobante" value={ncfType} options={NCF_TYPE_OPTIONS} placeholder="Seleccionar tipo de e-NCF" onChange={(value) => { setNcfType(value); if (value === "45") setInvoiceKind(1); }} /></Field>
              {ncfType !== "45" ? <div>
                <FieldLabel>Cond.</FieldLabel>
                <div className="flex gap-2">
                  <button type="button" onClick={() => setInvoiceKind(0)} className={`flex-1 rounded-xl border px-3 py-2 text-sm font-semibold pointer-coarse:min-h-11 ${invoiceKind === 0 ? "border-primary bg-primary/10 text-primary" : "border-border text-muted-foreground hover:bg-muted"}`}>Contado</button>
                  <button type="button" onClick={() => setInvoiceKind(1)} className={`flex-1 rounded-xl border px-3 py-2 text-sm font-semibold pointer-coarse:min-h-11 ${invoiceKind === 1 ? "border-primary bg-primary/10 text-primary" : "border-border text-muted-foreground hover:bg-muted"}`}>Crédito</button>
                </div>
              </div> : <p className="rounded-lg bg-primary/5 px-3 py-2 text-xs font-medium text-primary">El comprobante 45 se factura a crédito.</p>}
              {invoiceKind === 1 ? (
                <Field label="Fecha de vencimiento"><input required type="date" value={dueDate} onChange={(event) => setDueDate(event.target.value)} /></Field>
              ) : (
                <div>
                  <FieldLabel>Forma de pago</FieldLabel>
                  <PaymentMethodFields
                    cashAmount={cashAmount}
                    cardAmount={cardAmount}
                    checkAmount={checkAmount}
                    onCashChange={(value) => { cashTouchedRef.current = true; setCashAmount(value); }}
                    onCardChange={setCardAmount}
                    onCheckChange={setCheckAmount}
                  />
                  <div className="mt-2 rounded-xl border border-border/80 bg-card px-3 py-2">
                    <p className={`flex justify-between gap-3 text-xs ${paymentsInsufficient ? "font-semibold text-destructive" : "text-muted-foreground"}`}><span>Total pagado</span><span className="tabular-nums">{money.format(paymentsTotal)} / {money.format(totals.total)}</span></p>
                  {changeDue > 0 ? <p className="mt-1.5 flex justify-between gap-3 border-t border-border pt-1.5 text-xs font-semibold text-emerald-700"><span>Vuelto a devolver</span><span className="tabular-nums">{money.format(changeDue)}</span></p> : null}
                  </div>
                </div>
              )}
              {invoiceKind === 1 ? <div className="rounded-xl border border-border bg-card px-3 py-2 text-xs">
                <p className="flex justify-between"><span className="text-muted-foreground">Crédito disponible</span><strong>{money.format(creditSplit.availableCredit)}</strong></p>
                <p className="mt-1 flex justify-between"><span className="text-muted-foreground">Crédito aplicado</span><strong>{money.format(creditSplit.creditAmount)}</strong></p>
                <p className="mt-1 flex justify-between"><span className="text-muted-foreground">Pendiente de pago</span><strong>{money.format(amountToCollect)}</strong></p>
              </div> : null}
              {invoiceKind === 1 && amountToCollect > 0 ? <div>
                <FieldLabel>Forma de pago para el resto</FieldLabel>
                <PaymentMethodFields
                  cashAmount={cashAmount}
                  cardAmount={cardAmount}
                  checkAmount={checkAmount}
                  onCashChange={(value) => { cashTouchedRef.current = true; setCashAmount(value); }}
                  onCardChange={setCardAmount}
                  onCheckChange={setCheckAmount}
                />
                <p className={`mt-2 text-xs ${paymentsInsufficient ? "font-semibold text-destructive" : "text-muted-foreground"}`}>Pagos ingresados {money.format(paymentsTotal - changeDue)} / {money.format(amountToCollect)}{changeDue > 0 ? ` · Vuelto ${money.format(changeDue)}` : ""}</p>
              </div> : null}
              <Field label="Vendedor"><SearchableSelect label="Vendedor" value={salespersonId} options={employeeOptions} placeholder="Seleccionar vendedor" onChange={setSalespersonId} /></Field>
              </>}
              {invoiceCustomer ? (
                <div className="rounded-xl border border-border bg-card px-3 py-2 text-xs">
                  <Stat icon={<FiUser />} label="Cliente facturado" value={invoiceCustomer.nomcli.trim()} wide />
                  <div className="mt-2"><Stat icon={<FiHash />} label="Dirección" value={invoiceCustomer.dircli.trim() || "—"} wide /></div>
                </div>
              ) : null}
            </div>
          </aside>
        </div>

        <div className="flex flex-col overflow-visible rounded-2xl border border-border bg-card shadow-sm xl:min-h-[28rem] xl:flex-1">
          <div className="flex shrink-0 flex-col gap-0.5 border-b border-border px-4 py-2.5">
            <h2 className="text-sm font-semibold">Productos y servicios</h2>
            <p className="text-xs text-muted-foreground">El precio incluye ITBIS cuando el producto está gravado. Escribe el código y presiona Enter, o busca por descripción.</p>
          </div>
          <div className="grid xl:min-h-0 xl:flex-1 xl:grid-cols-[minmax(0,1fr)_320px]">
            <div className="flex min-w-0 flex-col xl:min-h-0">
              {!preInvoiceClosed ? <QuickAddLine key={productSelectKey} productOptions={productOptions} searchProducts={searchProducts} resolveProduct={resolveProductByCode} onAdd={addProductLine} /> : null}
              <div className="invoice-line-items min-h-48 xl:min-h-0 xl:flex-1 xl:overflow-y-auto">
                {lines.length > 0 ? <LineTable readOnly={preInvoiceClosed} lines={lines} updateLine={updateLine} removeLine={(productId) => setLines((current) => current.filter((item) => item.productId !== productId))} /> : <div className="flex h-full min-h-48 items-center justify-center gap-2 p-4 text-xs text-muted-foreground"><FiTool className="size-4 shrink-0 text-primary/40" />Busca el primer producto o servicio para comenzar.</div>}
              </div>
            </div>
            <aside className="flex flex-col justify-end border-t border-border bg-muted/20 p-4 xl:border-l xl:border-t-0 xl:pb-8" aria-label="Resumen de la factura">
              <div className="flex h-full flex-col rounded-xl border border-border bg-card p-4">
                <p className="text-[10px] font-bold uppercase tracking-[.14em] text-muted-foreground">{isConsultation ? "Resumen de prefactura" : "Resumen de factura"}</p>
                <div className="mt-auto pt-6">
                  <div className="space-y-1.5 text-sm">
                    <TotalRow label="Subtotal" value={totals.subtotal} />
                    <TotalRow label="Descuento" value={-totals.discount} />
                    <TotalRow label={!isConsultation && TAX_EXEMPT_NCF_TYPES.has(ncfType) ? "ITBIS exonerado" : "ITBIS incluido"} value={totals.tax} />
                    <div className="mt-2 flex items-end justify-between border-t border-border pt-2"><span className="font-semibold">Total</span><strong className="text-xl tracking-tight text-primary">{money.format(totals.total)}</strong></div>
                  </div>
                  <div className="mt-3 grid grid-cols-2 gap-2 border-t border-border pt-3 xl:grid-cols-1">
                    <button type="button" onClick={() => { clearForm(); setResult(null); }} disabled={saving || loadingPreInvoice} className="rounded-xl border border-border px-4 py-2 text-sm font-medium hover:bg-muted active:bg-muted disabled:opacity-50 pointer-coarse:min-h-11">Blanquear</button>
                    {/* En escritorio alto con ratón Procesar va aquí; en móvil, tablet y escritorio bajo, en la barra fija del pie. */}
                    <Access capability={["create", "modify"]}><button type="submit" disabled={isConsultation || saving || loadingPreInvoice || lines.length === 0 || !vehicle} className="hidden items-center justify-center gap-2 whitespace-nowrap rounded-xl border border-primary/25 bg-card px-4 py-2 text-sm font-semibold text-primary hover:bg-primary/[.06] disabled:opacity-50 desktop-fit:inline-flex">
                      <FiSave />
                      {saving ? "Procesando..." : "Procesar"}
                    </button></Access>
                    <Access capability="print"><button type="button" onClick={() => void processInvoice(true)} disabled={isConsultation || saving || loadingPreInvoice || lines.length === 0 || !vehicle} className="col-span-2 hidden items-center justify-center gap-2 whitespace-nowrap rounded-xl bg-primary px-5 py-2 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50 desktop-fit:inline-flex xl:col-span-1">
                      <FiPrinter />
                      {saving ? "Procesando..." : "Procesar e imprimir"}
                    </button></Access>
                  </div>
                </div>
              </div>
            </aside>
          </div>
        </div>

        {error ? <p className="shrink-0 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        {result ? (
          <div className="shrink-0">
            <div className="flex items-center gap-3 rounded-xl border border-primary/25 bg-primary/[.06] px-4 py-2.5 text-sm text-primary" role="status">
              <span className="grid size-8 shrink-0 place-items-center rounded-full bg-primary text-primary-foreground"><FiCheck /></span>
              <span className="flex-1"><strong className="block">Factura {result.number} generada</strong>NCF {result.ncf}<span className="mt-1 block text-xs">Total {money.format(result.total)} · Crédito {money.format(result.creditAmount)} · Pagado {money.format(result.paidAmount)}{result.ownerAssignmentPending ? <span className="mt-1 block text-xs font-semibold text-amber-700">La factura se generó, pero no se actualizó el propietario del vehículo. Corrígelo desde Vehículos.</span> : null}</span></span>
              <Access capability="print"><button type="button" onClick={() => navigate(`/inventario/factura/${result.number}/imprimir`)} className="shrink-0 inline-flex items-center gap-1.5 rounded-lg border border-primary/30 bg-card px-3 py-1.5 text-xs font-semibold text-primary hover:bg-primary/10">
                <FiPrinter />Imprimir
              </button></Access>
            </div>
          </div>
        ) : null}

        {/* Móvil, tablet y escritorio bajo: total y Procesar fijos al pie (QA-UI-010), como en la pre-factura. */}
        <ActionBar className="desktop-fit:hidden!" label={`Total${lines.length > 0 ? ` · ${lines.length} ${lines.length === 1 ? "producto" : "productos"}` : ""}`} value={money.format(totals.total)} aria-label="Procesar factura">
          <Access capability={["create", "modify"]}><button type="submit" disabled={isConsultation || saving || loadingPreInvoice || lines.length === 0 || !vehicle} aria-label="Procesar" className="inline-flex min-h-12 shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-2xl border border-primary/25 bg-card px-4 text-sm font-semibold text-primary hover:bg-primary/[.06] disabled:opacity-50">
            <FiSave className="size-5" /><span className="action-bar-secondary-label">{saving ? "Procesando..." : "Procesar"}</span>
          </button></Access>
          <Access capability="print"><button type="button" onClick={() => void processInvoice(true)} disabled={isConsultation || saving || loadingPreInvoice || lines.length === 0 || !vehicle} className="action-bar-primary inline-flex shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-2xl bg-primary px-5 text-base font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50">
            <FiPrinter className="size-5" />{saving ? "Procesando..." : <>Procesar <span className="hidden min-[400px]:inline">e imprimir</span></>}
          </button></Access>
        </ActionBar>
      </form>

      {preInvoiceModalOpen ? (
        <OpenPreInvoiceModal
          onCancel={() => setPreInvoiceModalOpen(false)}
          onSelect={(selectedNumber) => {
            setPreInvoiceModalOpen(false);
            void loadPreInvoice(selectedNumber);
          }}
        />
      ) : null}
      {customerCreationOpen ? (
        <CustomerCreationDialog
          suggestion={rncResultado?.dgii?.nombreEmpresa ?? ""}
          initialRnc={rnc}
          sourceLabel="Facturación"
          selectionLabel="destinatario de esta factura"
          onCancel={() => setCustomerCreationOpen(false)}
          onCreate={createInvoiceCustomer}
        />
      ) : null}
    </section>
  );
}

const PRE_INVOICE_LIST_PAGE_SIZE = 20;

function OpenPreInvoiceModal({ onCancel, onSelect }: { onCancel: () => void; onSelect: (number: number) => void }) {
  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<PreInvoiceSummary[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void getPreInvoices(activeSearch, page, PRE_INVOICE_LIST_PAGE_SIZE, controller.signal)
      .then((response) => {
        setItems(response.items);
        setTotalItems(response.totalItems);
        setTotalPages(response.totalPages || 1);
        setError(null);
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar las pre-facturas."));
      })
      .finally(() => setLoading(false));
    return () => controller.abort();
  }, [activeSearch, page]);

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
  };

  return (
    <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/50 p-4 backdrop-blur-[2px]" onMouseDown={(event) => { if (event.target === event.currentTarget) onCancel(); }}>
      <div className="my-auto flex max-h-[85vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="open-pre-invoice-for-invoice-title">
        <div className="flex items-start justify-between gap-4 border-b border-border px-6 py-4">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Pre-facturas</p>
            <h2 id="open-pre-invoice-for-invoice-title" className="mt-1 text-xl font-bold">Facturar una pre-factura</h2>
            <p className="mt-1 text-sm text-muted-foreground">Las activas permiten facturar. Las facturadas se abren solo para consultar.</p>
          </div>
          <button type="button" onClick={onCancel} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>
        <form onSubmit={submitSearch} className="flex gap-2 border-b border-border px-6 py-3">
          <input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por número, placa o cliente" className="flex-1 rounded-xl border border-border px-3 py-2 text-sm" />
          <button type="submit" className="rounded-xl border border-border bg-card px-4 py-2 text-sm font-semibold hover:bg-muted">Buscar</button>
        </form>
        <div className="min-h-0 flex-1 overflow-y-auto">
          {error ? <p className="m-4 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
          {!error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron pre-facturas.</p> : null}
          {items.length > 0 ? (
            <table className="w-full text-left text-[13px]">
              <thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr><th className="px-4 py-2">Número</th><th className="px-4 py-2">Placa</th><th className="px-4 py-2">Cliente</th><th className="px-4 py-2 text-right">Total</th><th className="px-4 py-2">Estado</th></tr></thead>
              <tbody className="divide-y divide-border">
                {items.map((item) => (
                  <tr key={item.number} aria-disabled={!item.canInvoice && item.status !== "invoiced"} onClick={() => { if (item.canInvoice || item.status === "invoiced") onSelect(item.number); }} className={item.canInvoice || item.status === "invoiced" ? "cursor-pointer hover:bg-muted/30" : "bg-muted/20 text-muted-foreground"}>
                    <td className="px-4 py-2 font-mono"><button type="button" disabled={!item.canInvoice && item.status !== "invoiced"} className="block text-left disabled:cursor-not-allowed">#{item.number}</button><span className="block text-xs font-sans font-normal text-muted-foreground">{new Date(item.date).toLocaleDateString("es-DO")}</span></td>
                    <td className="px-4 py-2 font-mono">{item.plate}</td>
                    <td className="px-4 py-2">{item.clientName}</td>
                    <td className="px-4 py-2 text-right tabular-nums">{money.format(item.total)}</td>
                    <td className="px-4 py-2">{item.canInvoice ? <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-semibold text-emerald-700">Activa para facturar</span> : <span className="rounded-full bg-muted px-2 py-0.5 text-xs font-semibold text-muted-foreground">{item.status === "invoiced" ? "Facturada · Solo consulta" : PRE_INVOICE_STATUS_LABELS[item.status]}</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : null}
        </div>
        <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="pre-facturas" />
      </div>
    </div>
  );
}
