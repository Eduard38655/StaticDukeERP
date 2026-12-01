import { Access } from "@/modules/security/PermissionAccess";
import CustomerCreationDialog from "./clientes/CustomerCreationDialog";
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiCheck, FiClock, FiFileText, FiHash, FiList, FiSave, FiSearch, FiTool, FiTruck, FiUser, FiX } from "react-icons/fi";
import { CreateColor, GetAllColores } from "@/api/Color";
import { findCustomerById, InsertarCliente, obtenerCustomer, type CreateCustomer, type Customer } from "@/api/Customer";
import { obtenerInventory, obtenerInventoryById, type Inventory } from "@/api/Inventory";
import { CreateMarcaVehiculo, GetAllMarcasVehiculo } from "@/api/MarcaVehiculo";
import { CreateModelo, GetAllModelos } from "@/api/Modelo";
import { createVehiculo, getVehiculo, getVehiculos, type VehiculoInput } from "@/api/Vehiculos";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar, KbdHint } from "@/components/ui/ActionBar";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { useCompactViewport } from "@/components/ui/useCompactViewport";
import { PlateInput, PlateSearchInput } from "@/modules/vehicles/components/PlateInput";
import { createInvoiceFromPreInvoice, NCF_TYPE_OPTIONS, type InvoicePaymentInput } from "@/modules/invoices/invoiceApi";
import { calculateCreditSplit, TAX_EXEMPT_NCF_TYPES } from "@/modules/invoices/invoiceCalculations";
import { closePreInvoice, PRE_INVOICE_STATUS_LABELS, createPreInvoice, getPreInvoice, getPreInvoiceEmployees, getPreInvoices, updatePreInvoice, type PreInvoice, type PreInvoiceEmployee, type PreInvoiceHistory, type PreInvoiceSummary } from "@/modules/preInvoices/preInvoiceApi";
import { calculatePreInvoice } from "@/modules/preInvoices/preInvoiceCalculations";
import { CHANGE_INTERVAL_OPTIONS, CHANGE_TIME_OPTIONS, DEFAULT_CHANGE_CODE, intervalCodeFromVehicle, intervalKm, intervalLabel, nextChangeDate, timeCodeFromVehicle, timeLabel } from "@/modules/vehicles/oilChangeSchedule";
import type { Vehiculo } from "@/Types/vehiculo";
import {
  Field, FieldLabel, PaymentMethodFields, QuickAddLine, Stat, TotalRow,
  ChangeScheduleFields, defaultPrice, isRequestCanceled, loadAllPages, message, money, number, sortOptions, toPreInvoiceProductOption, toVehicleOptionModelFirst, vehicleTitle, vehicleChangeCodes,
  type DraftLine,
} from "./facturas/components/facturacionShared";
import Pagination from "./clientes/Pagination";
import { PreFacturaHistoryModal } from "./prefactura/PreFacturaHistoryModal";
import { moveItem } from "./prefactura/reorder";
import { PreFacturaLineTable } from "./prefactura/PreFacturaLineTable";
import { sileo } from "sileo";

interface CatalogOption extends SearchableSelectOption {
  parentId?: number;
}

export default function PreFacturaView() {
  const vehicleCache = useRef(new Map<number, Vehiculo>());
  const productCache = useRef(new Map<number, Inventory>());
  const [vehicle, setVehicle] = useState<Vehiculo | null>(null);
  const [vehicleOptions, setVehicleOptions] = useState<SearchableSelectOption[]>([]);
  const [vehicleSelectKey, setVehicleSelectKey] = useState(0);
  const [productOptions, setProductOptions] = useState<SearchableSelectOption[]>([]);
  const [employees, setEmployees] = useState<PreInvoiceEmployee[]>([]);
  const [employeeIds, setEmployeeIds] = useState<string[]>([]);
  const [lines, setLines] = useState<DraftLine[]>([]);
  const [productSelectKey, setProductSelectKey] = useState(0);
  // Como el legacy: KMS / MILLAS + «Cambios cada» + «Tiempo»; Próx. Cambio y su fecha los calcula el backend.
  const [currentMileage, setCurrentMileage] = useState(0);
  const [changeIntervalCode, setChangeIntervalCode] = useState(DEFAULT_CHANGE_CODE);
  const [changeTimeCode, setChangeTimeCode] = useState(DEFAULT_CHANGE_CODE);
  const [nextChangeDateOverride, setNextChangeDateOverride] = useState<string | null>(null);
  const [serviceBay, setServiceBay] = useState("");
  const [comment, setComment] = useState("");
  const [vehicleModalOpen, setVehicleModalOpen] = useState(false);
  const [suggestedPlate, setSuggestedPlate] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [draftNumber, setDraftNumber] = useState("");
  const [editingNumber, setEditingNumber] = useState<number | null>(null);
  const [isEditable, setIsEditable] = useState(true);
  const [loadedDraft, setLoadedDraft] = useState<PreInvoice | null>(null);
  const [closing, setClosing] = useState(false);
  const [closeTarget, setCloseTarget] = useState<number | null>(null);
  const [loadingDraft, setLoadingDraft] = useState(false);
  const [saved, setSaved] = useState<PreInvoice | null>(null);
  const [openListModal, setOpenListModal] = useState(false);
  const [convertingPreInvoiceNumber, setConvertingPreInvoiceNumber] = useState<number | null>(null);
  const [historyOpen, setHistoryOpen] = useState(false);
  const [lastMileage, setLastMileage] = useState(0);
  const suggestedPreInvoiceNextDate = nextChangeDate(new Date(), changeTimeCode) ?? "";
  const scrollToCaptureTop = () => {
    const main = document.querySelector<HTMLElement>("main");
    if (!main) return;
    const reduceMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;
    main.scrollTo({ top: 0, behavior: reduceMotion ? "auto" : "smooth" });
  };

  // En móvil/tablet los avisos quedan al final de la página (bajo el resumen) y fuera de vista.
  useEffect(() => {
    if (error) sileo.error({ title: "No se pudo completar", description: error });
  }, [error]);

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
    const controller = new AbortController();
    void getVehiculos("", 1, 20, controller.signal)
      .then((response) => {
        response.items.forEach((item) => vehicleCache.current.set(item.codVeh, item));
        setVehicleOptions(response.items.map(toVehicleOptionModelFirst));
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) {
          setError(message(reason, "No se pudieron cargar los vehículos."));
        }
      });
    return () => controller.abort();
  }, []);

  // Trae todas las páginas del catálogo (no solo las primeras 20) para que el buscador por
  // descripción muestre cada producto disponible, ordenados alfabéticamente.
  // Solo productos nulo=0 (activos) son elegibles para una pre-factura: el backend
  // (PreInvoiceService) exige nulo=0 al guardar, así que ni el buscador ni la fila
  // rápida deben ofrecer productos nulo=1 (inactivos/descontinuados) — evita que el
  // guardado falle después con "producto ya no disponible".
  const loadProducts = async (search: string, signal?: AbortSignal): Promise<SearchableSelectOption[]> => {
    const items = await loadAllPages((page) => obtenerInventory(search, page, PRODUCT_PAGE_SIZE, signal));
    const products = items
      .filter((item) => item.nulo === 0)
      .sort((left, right) => left.desPro.trim().localeCompare(right.desPro.trim(), "es", { sensitivity: "base" }));
    products.forEach((item) => productCache.current.set(item.codPro, item));
    return products.map(toPreInvoiceProductOption);
  };

  // QA-UI-038: el catálogo completo (8 páginas de 500, ~5 s) ya no compite al abrir la pantalla con el
  // vehículo, los empleados y el borrador: se pide cuando el navegador queda ocioso (o a los 2 s). Mientras
  // tanto, escribir en el buscador o un código + Enter consultan al servidor igual que antes, así que la
  // captura no espera. No se cambió a búsqueda pura bajo demanda porque el desplegable abierto sin escribir
  // dejaría de listar el catálogo entero en orden alfabético, que es el comportamiento visible actual.
  useEffect(() => {
    const controller = new AbortController();
    const start = () => {
      void loadProducts("", controller.signal)
        .then(setProductOptions)
        .catch((reason: unknown) => {
          if (!isRequestCanceled(reason)) {
            setError(message(reason, "No se pudieron cargar los productos."));
          }
        });
    };
    const idle = typeof window.requestIdleCallback === "function"
      ? window.requestIdleCallback(start, { timeout: 2000 })
      : null;
    const timer = idle === null ? window.setTimeout(start, 1200) : null;
    return () => {
      if (idle !== null) window.cancelIdleCallback(idle);
      if (timer !== null) window.clearTimeout(timer);
      controller.abort();
    };
  }, []);

  const totals = useMemo(() => loadedDraft && !isEditable
    ? { subtotal: loadedDraft.subtotal, discount: loadedDraft.discount, tax: loadedDraft.tax, total: loadedDraft.total }
    : calculatePreInvoice(lines), [lines, loadedDraft, isEditable]);

  const searchVehicles = useCallback(async (search: string, signal?: AbortSignal): Promise<SearchableSelectOption[]> => {
    const response = await getVehiculos(search.trim(), 1, 20, signal);
    response.items.forEach((item) => vehicleCache.current.set(item.codVeh, item));
    const options = response.items.map(toVehicleOptionModelFirst);
    setVehicleOptions(options);
    return options;
  }, []);

  const chooseVehicle = (value: string) => {
    if (!isEditable || closing) return;
    const selected = vehicleCache.current.get(Number(value)) ?? null;
    setVehicle(selected);
    setSaved(null);
    setLastMileage(0);
    const codes = vehicleChangeCodes(selected);
    setChangeIntervalCode(codes.intervalCode);
    setChangeTimeCode(codes.timeCode);
    setNextChangeDateOverride(null);
  };

  // Devuelve todas las coincidencias de la búsqueda sin reemplazar `productOptions`:
  // así, al vaciar el buscador, la lista vuelve a mostrar el catálogo completo.
  const searchProducts = (search: string, signal?: AbortSignal) => loadProducts(search.trim(), signal);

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

  // La pre-factura no descuenta existencias: se admiten productos sin existencia o con
  // cantidad mayor a la disponible; la tabla marca en rojo la existencia insuficiente.
  const addProductLine = (product: Inventory, quantity: number, unitPrice: number) => {
    if (!isEditable || closing) return "Esta pre-factura no admite cambios.";

    setSaved(null);
    setLines((current) => {
      const existing = current.find((line) => line.productId === product.codPro);
      if (existing) return current.map((line) => line.productId === product.codPro ? { ...line, quantity: line.quantity + quantity } : line);
      return [...current, { productId: product.codPro, description: product.desPro.trim(), unit: product.abrUni.trim(), stock: product.exiPro, taxable: product.itbPro === 1, quantity, unitPrice, discountPercent: 0 }];
    });
    setProductSelectKey((current) => current + 1);
    return null;
  };

  const loadDraft = async (numberOverride?: number) => {
    if (saving || closing || loadingDraft) return;
    const requestedNumber = numberOverride ?? Number(draftNumber);
    if (!Number.isInteger(requestedNumber) || requestedNumber <= 0) {
      setError("Escribe un n\u00famero de pre-factura v\u00e1lido.");
      return;
    }

    setLoadingDraft(true);
    setError(null);
    setSaved(null);
    try {
      const response = await getPreInvoice(requestedNumber);
      if (!response.isEditable) {
        throw new Error(response.status === "closed"
          ? `La prefactura #${response.number} está cerrada y no se puede seleccionar en Prefactura. Puedes facturarla desde Factura.`
          : `La prefactura #${response.number} está ${PRE_INVOICE_STATUS_LABELS[response.status].toLowerCase()} y no se puede seleccionar en Prefactura.`);
      }
      if (response.vehicleId <= 0) throw new Error("La placa de esta pre-factura ya no est\u00e1 asociada a un veh\u00edculo.");
      const [loadedVehicle, ...products] = await Promise.all([
        getVehiculo(response.vehicleId),
        ...response.lines.map((line) => obtenerInventoryById(line.productId)),
      ]);
      vehicleCache.current.set(loadedVehicle.codVeh, loadedVehicle);
      setVehicleOptions((current) => [toVehicleOptionModelFirst(loadedVehicle), ...current.filter((option) => option.value !== String(loadedVehicle.codVeh))]);
      products.forEach((product) => productCache.current.set(product.codPro, product));
      setVehicle(loadedVehicle);
      setLines(response.lines.map((line, index) => ({
        productId: line.productId,
        description: line.description,
        unit: line.unit,
        stock: products[index]?.exiPro ?? 0,
        taxable: (products[index]?.itbPro ?? 0) === 1,
        quantity: line.quantity,
        unitPrice: line.unitPrice,
        discountPercent: line.discountPercent,
      })));
      setCurrentMileage(response.currentMileage);
      const vehicleCodes = vehicleChangeCodes(loadedVehicle);
      setChangeIntervalCode(response.changeIntervalCode || vehicleCodes.intervalCode);
      setChangeTimeCode(response.changeTimeCode || vehicleCodes.timeCode);
      setNextChangeDateOverride(response.nextChangeDate?.slice(0, 10) ?? null);
      setServiceBay(response.serviceBay);
      setEmployeeIds(response.employeeIds.map(String));
      setComment(response.comment);
      setEditingNumber(response.number);
      setDraftNumber(String(response.number));
      setIsEditable(response.isEditable);
      setLoadedDraft(response);
      setVehicleSelectKey((current) => current + 1);
      setProductSelectKey((current) => current + 1);
    } catch (reason) {
      setError(message(reason, "No se pudo recuperar la pre-factura."));
    } finally {
      setLoadingDraft(false);
    }
  };

  /**
   * Carga una factura del historial (F5): vehículo, personal y productos con su precio actual.
   * Los productos inactivos se omiten; los que no tienen existencia suficiente se cargan con la
   * cantidad original, igual que al agregarlos a mano. El kilometraje queda para capturar la lectura de hoy.
   */
  const loadFromHistory = async (invoice: PreInvoiceHistory) => {
    if (!isEditable || closing || saving || loadingDraft) throw new Error("Esta pre-factura no admite cambios.");

    const quantities = new Map<number, number>();
    invoice.lines.forEach((line) => quantities.set(line.productId, (quantities.get(line.productId) ?? 0) + line.quantity));
    const [loadedVehicle, products] = await Promise.all([
      invoice.vehicle?.isActive ? getVehiculo(invoice.vehicle.vehicleId).catch(() => null) : Promise.resolve(null),
      Promise.all([...quantities.keys()].map((productId) => obtenerInventoryById(productId).catch(() => null))),
    ]);

    const skipped: string[] = [];
    const withoutStock: string[] = [];
    const nextLines: DraftLine[] = [];
    [...quantities].forEach(([productId, quantity], index) => {
      const product = products[index];
      const description = invoice.lines.find((line) => line.productId === productId)?.description || `Producto ${productId}`;
      if (!product || product.nulo !== 0) { skipped.push(`${description} (no disponible)`); return; }
      productCache.current.set(product.codPro, product);
      if (quantity > product.exiPro) withoutStock.push(`${product.desPro.trim()} (disp. ${number.format(product.exiPro)} de ${number.format(quantity)})`);
      nextLines.push({ productId: product.codPro, description: product.desPro.trim(), unit: product.abrUni.trim(), stock: product.exiPro, taxable: product.itbPro === 1, quantity, unitPrice: defaultPrice(product), discountPercent: 0 });
    });
    if (nextLines.length === 0) throw new Error(`Ningún producto de la factura ${invoice.invoiceNumber} se puede cargar: ${skipped.join(", ")}.`);

    setError(null);
    setSaved(null);
    if (loadedVehicle) {
      vehicleCache.current.set(loadedVehicle.codVeh, loadedVehicle);
      setVehicleOptions((current) => [toVehicleOptionModelFirst(loadedVehicle), ...current.filter((option) => option.value !== String(loadedVehicle.codVeh))]);
      const vehicleChanged = vehicle?.codVeh !== loadedVehicle.codVeh;
      chooseVehicle(String(loadedVehicle.codVeh));
      // Otra placa: la lectura y el próximo cambio se capturan de nuevo.
      if (vehicleChanged) setCurrentMileage(0);
      setVehicleSelectKey((current) => current + 1);
    }
    const activeEmployeeIds = new Set(employees.map((employee) => employee.code));
    const loadedEmployeeIds = invoice.employeeIds.filter((id) => activeEmployeeIds.has(id)).slice(0, 3).map(String);
    if (loadedEmployeeIds.length > 0) setEmployeeIds(loadedEmployeeIds);
    setLines(nextLines);
    setProductSelectKey((current) => current + 1);
    setLastMileage(invoice.mileage);
    setHistoryOpen(false);
  };

  const anyModalOpen = historyOpen || openListModal || vehicleModalOpen || closeTarget !== null || convertingPreInvoiceNumber !== null;

  // F5 (atajo legacy "Historial"): se registra en window para que funcione con cualquier foco y
  // siempre se cancela la recarga del navegador, incluso con otro modal abierto.
  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "F5") return;
      event.preventDefault();
      if (!anyModalOpen) setHistoryOpen(true);
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [anyModalOpen]);

  const updateLine = (productId: number, changes: Partial<DraftLine>) => {
    if (!isEditable || closing) return;
    setError(null);
    setSaved(null);
    setLines((current) =>
      current.map((line) =>
        line.productId === productId ? { ...line, ...changes } : line,
      ),
    );
  };

  // El orden de la tabla se guarda como numord del detalle.
  const moveLine = (from: number, to: number) => {
    if (!isEditable || closing) return;
    setSaved(null);
    setLines((current) => moveItem(current, from, to));
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (saving || closing || loadingDraft) return;
    if (!isEditable) { setError("Esta pre-factura ya no admite cambios."); return; }
    setError(null);
    setSaved(null);
    if (!vehicle) {
      setError("Selecciona el vehículo que recibirá el servicio.");
      return;
    }
    if (lines.length === 0) {
      setError("Agrega al menos un producto a la pre-factura.");
      return;
    }
    if (
      lines.some(
        (line) =>
          line.quantity <= 0 ||
          line.unitPrice < 0 ||
          line.discountPercent < 0 ||
          line.discountPercent > 100,
      )
    ) {
      setError("Revisa cantidad, precio y descuento de los productos.");
      return;
    }
    setSaving(true);
    try {
      // printSticker: el backend lo conserva como campo informativo del contrato (siempre
      // devuelve false al recuperar una pre-factura), pero el frontend ya no dispara ninguna
      // impresión automática, así que se envía fijo en false.
      const input = { vehicleId: vehicle.codVeh, currentMileage, changeIntervalCode, changeTimeCode, nextChangeDate: nextChangeDateOverride, serviceBay, employeeIds: employeeIds.map(Number), comment, printSticker: false, lines: lines.map((line) => ({ productId: line.productId, quantity: line.quantity, unitPrice: line.unitPrice, discountPercent: line.discountPercent })) };
      const wasEditing = editingNumber !== null;
      const response = editingNumber ? await updatePreInvoice(editingNumber, input) : await createPreInvoice(input);
      setSaved(response);
      sileo.success({
        title: `Prefactura #${response.number} ${wasEditing ? "guardada" : "creada"}`,
        description: wasEditing ? "Los cambios se guardaron correctamente." : "No se descontaron existencias ni se generó una factura.",
      });
      // Deja la pantalla lista para otra pre-factura: se limpian los campos de captura,
      setVehicle(null);
      setLines([]);
      setCurrentMileage(0);
      setChangeIntervalCode(DEFAULT_CHANGE_CODE);
      setChangeTimeCode(DEFAULT_CHANGE_CODE);
      setNextChangeDateOverride(null);
      setServiceBay("");
      setEmployeeIds([]);
      setComment("");
      setEditingNumber(null);
      setLoadedDraft(null);
      setIsEditable(true);
      setDraftNumber("");
      setLastMileage(0);
      setVehicleSelectKey((current) => current + 1);
      setProductSelectKey((current) => current + 1);
      scrollToCaptureTop();
    } catch (reason) {
      setError(message(reason, "No se pudo guardar la pre-factura."));
    } finally {
      setSaving(false);
    }
  };

  const clear = () => {
    setVehicle(null); setLines([]); setCurrentMileage(0); setChangeIntervalCode(DEFAULT_CHANGE_CODE); setChangeTimeCode(DEFAULT_CHANGE_CODE); setNextChangeDateOverride(null); setServiceBay("");
    setEmployeeIds([]); setComment(""); setSaved(null); setError(null); setEditingNumber(null); setDraftNumber(""); setIsEditable(true); setLoadedDraft(null);
    setLastMileage(0);
    setVehicleSelectKey((current) => current + 1); setProductSelectKey((current) => current + 1);
  };

  const hasPendingChanges = () => loadedDraft !== null && JSON.stringify({
    vehicleId: vehicle?.codVeh, currentMileage, changeIntervalCode, changeTimeCode, nextChangeDateOverride, serviceBay, employeeIds, comment,
    lines: lines.map(({ productId, quantity, unitPrice, discountPercent }) => ({ productId, quantity, unitPrice, discountPercent })),
  }) !== JSON.stringify({
    vehicleId: loadedDraft.vehicleId, currentMileage: loadedDraft.currentMileage,
    changeIntervalCode: loadedDraft.changeIntervalCode || changeIntervalCode, changeTimeCode: loadedDraft.changeTimeCode || changeTimeCode,
    nextChangeDateOverride: loadedDraft.nextChangeDate?.slice(0, 10) ?? null,
    serviceBay: loadedDraft.serviceBay,
    employeeIds: loadedDraft.employeeIds.map(String), comment: loadedDraft.comment,
    lines: loadedDraft.lines.map(({ productId, quantity, unitPrice, discountPercent }) => ({ productId, quantity, unitPrice, discountPercent })),
  });

  const requestClose = (number: number) => {
    if (saving || loadingDraft || closing) return;
    if (editingNumber === number && hasPendingChanges()) {
      setError("Guarda los cambios o vuelve a abrir la pre-factura para descartarlos antes de cerrarla.");
      return;
    }
    setCloseTarget(number);
  };

  const confirmClose = async () => {
    if (closeTarget === null || closing) return;
    const target = closeTarget;
    setClosing(true);
    setError(null);
    try {
      const closed = await closePreInvoice(target);
      clear();
      setSaved(closed);
    } catch (reason) {
      if (editingNumber === target) {
        try {
          const current = await getPreInvoice(target);
          setLoadedDraft(current);
          setIsEditable(current.isEditable);
        } catch { /* Conserva el error original si tampoco se puede consultar el estado. */ }
      }
      setError(message(reason, "No se pudo cerrar la pre-factura."));
    } finally {
      setClosing(false);
      setCloseTarget(null);
    }
  };

  const handleConverted = (result: { preInvoiceNumber: number; invoiceNumber: string; ncf: string; total: number; creditAmount: number; paidAmount: number; ownerAssignmentPending?: boolean }) => {
    setConvertingPreInvoiceNumber(null);
    if (editingNumber === result.preInvoiceNumber) {
      setIsEditable(false);
      setLoadedDraft((current) => current ? { ...current, isEditable: false, canInvoice: false, status: "invoiced", invoiceNumber: result.invoiceNumber } : null);
      void getPreInvoice(result.preInvoiceNumber).then(setLoadedDraft).catch((reason) => setError(message(reason, "No se pudo actualizar el estado de la pre-factura.")));
    }
    if (saved && saved.number === result.preInvoiceNumber) {
      setSaved({ ...saved, isEditable: false, canInvoice: false, status: "invoiced", invoiceNumber: result.invoiceNumber });
      void getPreInvoice(result.preInvoiceNumber).then(setSaved).catch((reason) => setError(message(reason, "No se pudo actualizar el estado de la pre-factura.")));
    }
  };

  const employeeOptions = useMemo(
    () => sortOptions(employees.map((employee) => ({ value: String(employee.code), text: employee.name.trim() }))),
    [employees],
  );
  const employeeNames = useMemo(
    () => new Map(employees.map((employee) => [employee.code, employee.name.trim()])),
    [employees],
  );
  const availableVehicleOptions = useMemo(
    () => (vehicle && !vehicleOptions.some((option) => option.value === String(vehicle.codVeh))
      ? [toVehicleOptionModelFirst(vehicle), ...vehicleOptions]
      : vehicleOptions),
    [vehicle, vehicleOptions],
  );

  // `relative`: los elementos absolutos de la pantalla (textos sr-only, avisos aria-live) quedan dentro
  // del área con scroll; sin él se posicionan contra <body>, alargan el documento y, al enfocar un campo
  // o abrir el teclado en tablet/móvil, el navegador desplaza toda la app (barra superior fuera de vista).
  // En pantallas táctiles los campos usan 16px: con menos, Safari (iPad/iPhone) hace zoom al tocarlos y
  // la pantalla queda ampliada y descuadrada.
  return (
    <section className="relative flex min-h-0 flex-col gap-3 text-[13px] desktop-fit:h-full [@media(pointer:coarse)]:[&_input:not([type=checkbox])]:text-base [@media(pointer:coarse)]:[&_select]:text-base [@media(pointer:coarse)]:[&_textarea]:text-base [@media(pointer:coarse)]:[&_.searchable-select-trigger]:text-base" aria-labelledby="preinvoice-title">
      <div className="shrink-0"><PageHeader id="preinvoice-title" context="Inventario · Vehículos" title="Pre-factura de taller" description="Prepara productos y servicio por vehículo antes de enviarlos al proceso de facturación." /></div>
      <div className="shrink-0 rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] px-4 py-2.5 shadow-sm">
        <div className="flex flex-col gap-2 md:flex-row md:items-center md:justify-between">
          <div className="md:min-w-48 md:flex-1"><p className="text-[10px] font-bold uppercase tracking-[.14em] text-primary">{editingNumber ? `Prefactura #${editingNumber} \u00b7 ${loadedDraft ? PRE_INVOICE_STATUS_LABELS[loadedDraft.status] : "Abierta"}` : "Recuperar trabajo"}</p><p className="mt-0.5 hidden text-xs text-muted-foreground sm:block">Abre una pre-factura por su n&uacute;mero para agregar, quitar o ajustar productos.</p></div>
          <div className="flex min-w-0 flex-wrap items-end gap-2 md:justify-end"><label className="hidden"><span className="mb-1 block text-[10px] font-bold uppercase tracking-[.12em] text-muted-foreground">N&uacute;mero</span><input aria-label="Número de pre-factura" type="number" inputMode="numeric" min={1} step={1} value={draftNumber} onChange={(event) => setDraftNumber(event.target.value)} onKeyDown={(event) => { if (event.key === "Enter") { event.preventDefault(); void loadDraft(); } }} placeholder="Ej. 69597" className="w-full" /></label><button type="button" onClick={() => setOpenListModal(true)} disabled={saving || closing || loadingDraft} className="inline-flex min-h-9 pointer-coarse:min-h-11 shrink-0 items-center gap-2 whitespace-nowrap rounded-xl border border-border bg-card px-3 text-sm font-semibold text-foreground hover:bg-muted"><FiList />Ver todas</button><button type="button" onClick={() => setHistoryOpen(true)} disabled={saving || closing || loadingDraft} title="Historial de facturas (F5)" className="inline-flex min-h-9 pointer-coarse:min-h-11 shrink-0 items-center gap-2 whitespace-nowrap rounded-xl border border-primary/20 bg-card px-3 text-sm font-semibold text-primary hover:border-primary/40 hover:bg-primary/[.04] disabled:opacity-50"><FiClock /><KbdHint>F5 · </KbdHint>Historial</button>{editingNumber && isEditable && loadedDraft?.canInvoice ? <button type="button" disabled={saving || closing || loadingDraft} onClick={() => setConvertingPreInvoiceNumber(editingNumber)} className="inline-flex min-h-9 pointer-coarse:min-h-11 w-full items-center justify-center gap-2 whitespace-nowrap rounded-xl border border-emerald-200 bg-emerald-50 px-3 text-sm font-semibold text-emerald-700 hover:bg-emerald-100 sm:w-auto"><FiFileText />Convertir a factura</button> : null}{editingNumber && isEditable ? <Access capability="modify"><button type="button" disabled={saving || closing || loadingDraft} onClick={() => requestClose(editingNumber)} className="min-h-9 pointer-coarse:min-h-11 whitespace-nowrap rounded-xl border border-border bg-card px-3 text-sm font-semibold hover:bg-muted disabled:opacity-50">Cerrar prefactura</button></Access> : null}</div>
        </div>
      </div>
      {loadedDraft ? <p role="status" className="text-sm text-muted-foreground">Pre-factura #{loadedDraft.number} · {PRE_INVOICE_STATUS_LABELS[loadedDraft.status]}{loadedDraft.invoiceNumber ? ` · Factura ${loadedDraft.invoiceNumber}` : ""}{!loadedDraft.isEditable ? " · Datos bloqueados" : ""}</p> : null}
      <form onSubmit={submit} className="@container flex flex-col gap-3 [&_.searchable-select-trigger]:min-h-9 [&_.searchable-select-trigger]:text-[13px] [&_.ss-main]:min-h-9 [&_.ss-main]:text-[13px] [&_input:not([type=checkbox])]:min-h-9 [&_input:not([type=checkbox])]:py-1.5 [&_select]:min-h-9 [&_select]:py-1.5 [&_textarea]:py-1.5 desktop-fit:min-h-0 desktop-fit:flex-1">
        {/* Vehículo y Ficha lado a lado solo si el formulario mide 56rem o más (no por ancho de pantalla):
            en tablet horizontal el menú lateral fijo le quita ~250 px y los selectores quedaban cortados. */}
        <div className="grid shrink-0 grid-cols-1 gap-3 @min-[56rem]:grid-cols-[minmax(0,1.4fr)_minmax(310px,.6fr)]">
          <div className="overflow-visible rounded-2xl border border-border bg-card shadow-sm">
            <div className="flex items-center gap-2.5 border-b border-border px-4 py-2.5"><div className="grid size-8 place-items-center rounded-xl bg-primary/[.08] text-primary"><FiTruck /></div><div><h2 className="text-sm font-semibold">Vehículo y servicio</h2><p className="text-xs text-muted-foreground">Selecciona la placa; si no existe, créala desde el mismo selector.</p></div></div>
            <div className="grid grid-cols-1 gap-3 p-4 md:grid-cols-2 xl:grid-cols-3">
              <Field label="Vehículo o placa" wide><SearchableSelect disabled={!isEditable || closing} key={vehicleSelectKey} label="Vehículo o placa" value={vehicle ? String(vehicle.codVeh) : ""} options={availableVehicleOptions} placeholder="Buscar por vehículo, placa o cliente" searchOptions={searchVehicles} sheet={{ title: "Seleccionar vehículo", searchPlaceholder: "Placa, vehículo o cliente", touch: true, renderSearch: (query, onChange) => <PlateSearchInput value={query} onChange={onChange} /> }} createActionLabel="Crear vehículo nuevo" onCreateAction={(search) => { setSuggestedPlate(search.toUpperCase()); setVehicleModalOpen(true); }} onChange={chooseVehicle} /></Field>
              <div className="grid grid-cols-2 items-end gap-2.5 sm:gap-3 md:col-span-2 md:grid-cols-3 xl:contents">
                <ChangeScheduleFields
                  disabled={!isEditable || closing}
                  mileageRequired={false}
                  currentMileage={currentMileage}
                  intervalCode={changeIntervalCode}
                  timeCode={changeTimeCode}
                  nextChangeDate={nextChangeDateOverride ?? suggestedPreInvoiceNextDate}
                  mileagePlaceholder={lastMileage > 0 ? `Próx. cambio anterior: ${number.format(lastMileage)}` : undefined}
                  onCurrentMileageChange={setCurrentMileage}
                  onIntervalCodeChange={setChangeIntervalCode}
                  onTimeCodeChange={(code) => { setChangeTimeCode(code); setNextChangeDateOverride(null); }}
                  onNextChangeDateChange={(value) => setNextChangeDateOverride(value)}
                />
                <Field label="Fosa" className="max-w-24"><input disabled={!isEditable || closing} inputMode="numeric" pattern="[0-9]{0,2}" maxLength={2} value={serviceBay} onChange={(event) => setServiceBay(event.target.value.replace(/\D/g, "").slice(0, 2))} placeholder="Ej. 3" /></Field>
              </div>
              <Field label="Atendido por" className="md:col-span-2 xl:col-span-3"><SearchableSelect disabled={!isEditable || closing} multiple maxSelected={3} label="Empleados" value={employeeIds} options={employeeOptions} placeholder="Seleccionar hasta 3 empleados" sheet={{ title: "Atendido por", searchPlaceholder: "Buscar empleado", showCode: true, touch: true }} onChange={setEmployeeIds} /></Field>
            </div>
          </div>
          <aside className="overflow-hidden rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] shadow-sm"><div className="border-b border-[#dfe3ff] px-4 py-2.5"><p className="text-xs font-semibold uppercase tracking-[.14em] text-primary">Ficha de servicio</p></div>{vehicle ? <div className="p-4"><div className="flex items-start justify-between gap-3"><div><p className="text-lg font-bold leading-tight">{vehicleTitle(vehicle)}</p><p className="mt-0.5 font-mono text-base font-semibold tracking-tight text-muted-foreground">{vehicle.plaVeh.trim()}</p></div><span className="rounded-full bg-emerald-100 px-2.5 py-1 text-xs font-semibold text-emerald-700">Activo</span></div><div className="mt-3 flex flex-wrap gap-x-4 gap-y-2 text-sm"><Stat icon={<FiHash />} label="Año" value={String(vehicle.anoVeh)} /><Stat icon={<FiTool />} label="Cambio cada" value={intervalLabel(intervalCodeFromVehicle(vehicle.kmsCam)) || "No definido"} /><Stat icon={<FiClock />} label="Tiempo" value={timeLabel(timeCodeFromVehicle(vehicle.tieCam)) || "No definido"} /></div><dl className="mt-4 grid gap-y-3 text-sm"><Stat icon={<FiUser />} label="Cliente" value={vehicle.nomCli} wide /></dl>{vehicle.codCli === 1 ? <p className="mx-4 mb-3 rounded-lg bg-amber-50 px-3 py-2 text-xs font-medium text-amber-800">Propietario provisional. Se puede actualizar al facturar.</p> : null}</div> : <div className="grid min-h-36 place-items-center p-4 text-center"><div><FiTruck className="mx-auto size-7 text-primary/35" /><p className="mt-2 text-sm font-medium">Selecciona una placa</p><p className="mt-1 text-xs leading-5 text-muted-foreground">Aquí verás el cliente y el ciclo de mantenimiento.</p></div></div>}</aside>
        </div>

        <div className="flex flex-col overflow-visible rounded-2xl border border-border bg-card shadow-sm desktop-fit:min-h-0 desktop-fit:flex-1">
          <div className="flex shrink-0 flex-col gap-0.5 border-b border-border px-4 py-2.5"><h2 className="text-sm font-semibold">Productos y servicios</h2><p className="text-xs text-muted-foreground">El precio incluye ITBIS cuando el producto está gravado. Escribe el código y presiona Enter, o busca por descripción.</p></div>
          {/* Resumen a la derecha solo si el formulario mide 60rem o más; si no, debajo, para que la tabla
              (con su botón Quitar) no se corte en tablet horizontal. */}
          <div className="grid desktop-fit:min-h-0 desktop-fit:flex-1 @min-[60rem]:grid-cols-[minmax(0,1fr)_320px]">
            <div className="flex min-w-0 flex-col desktop-fit:min-h-0">
              {isEditable && !closing ? <QuickAddLine key={productSelectKey} productOptions={productOptions} searchProducts={searchProducts} resolveProduct={resolveProductByCode} onAdd={addProductLine} onError={setError} layout="container" sheetOnTouch /> : null}
              <div className="empty:hidden md:min-h-48 desktop-fit:empty:block desktop-fit:min-h-0 desktop-fit:flex-1 desktop-fit:overflow-y-auto">{lines.length > 0 ? <PreFacturaLineTable readOnly={!isEditable || closing} lines={lines} updateLine={updateLine} moveLine={moveLine} removeLine={(productId) => setLines((current) => current.filter((item) => item.productId !== productId))} /> : null}</div>
              <div className="flex shrink-0 flex-col gap-2 border-t border-border bg-muted/20 p-4">
                <label><FieldLabel>Comentario</FieldLabel><textarea disabled={!isEditable || closing} value={comment} maxLength={400} onChange={(event) => setComment(event.target.value)} rows={2} className="w-full resize-none" placeholder="Observaciones para el taller o la caja..." /></label>
                {lines.length === 0 ? <div className="flex flex-1 items-center gap-2 text-xs text-muted-foreground"><FiTool className="size-4 shrink-0 text-primary/40" />Busca el primer producto o servicio para comenzar.</div> : null}
              </div>
            </div>
            <aside className="flex flex-col desktop-fit:justify-end border-t border-border bg-muted/20 p-4 @min-[60rem]:border-l @min-[60rem]:border-t-0 @min-[60rem]:pb-8" aria-label="Resumen de la pre-factura">
              <div className="flex flex-col rounded-xl border border-border bg-card p-4 desktop-fit:h-full">
                <p className="text-[10px] font-bold uppercase tracking-[.14em] text-muted-foreground">Resumen de pre-factura</p>
                <div className="mt-auto pt-6">
                  <div className="space-y-1.5 text-sm"><TotalRow label="Subtotal" value={totals.subtotal} /><TotalRow label="Descuento" value={-totals.discount} /><TotalRow label="ITBIS incluido" value={totals.tax} /><div className="mt-2 flex items-end justify-between border-t border-border pt-2"><span className="font-semibold">Total</span><strong className="text-xl tracking-tight text-primary">{money.format(totals.total)}</strong></div></div>
                  <div className="mt-3 grid grid-cols-1 gap-2 border-t border-border pt-3"><button type="button" onClick={clear} disabled={saving || closing || loadingDraft} className="rounded-xl border border-border px-4 py-2 text-sm font-medium hover:bg-muted active:bg-muted pointer-coarse:min-h-11 disabled:opacity-50">Limpiar</button><Access capability={["create", "modify"]}><button type="submit" disabled={!isEditable || closing || loadingDraft || saving || lines.length === 0 || !vehicle} className="hidden items-center desktop-fit:inline-flex justify-center gap-2 whitespace-nowrap rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50"><FiSave />{saving ? "Guardando..." : "Guardar pre-factura"}</button></Access></div>
                </div>
              </div>
            </aside>
          </div>
        </div>
        {/* Móvil y tablet (y escritorio bajo): total y Guardar fijos al pie mientras se recorre la pre-factura; en
            escritorio alto con ratón (desktop-fit) la página no se desplaza y están en el resumen lateral.
            ActionBar (.action-bar en index.css) compensa el padding de <main> para quedar pegada al borde. */}
        <ActionBar className="desktop-fit:hidden!" label={`Total${lines.length > 0 ? ` · ${lines.length} ${lines.length === 1 ? "producto" : "productos"}` : ""}`} value={money.format(totals.total)} aria-label="Guardar pre-factura">
          <Access capability={["create", "modify"]}><button type="submit" disabled={!isEditable || closing || loadingDraft || saving || lines.length === 0 || !vehicle} className="action-bar-primary inline-flex min-h-12 shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-2xl bg-primary px-7 text-base font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50"><FiSave className="size-5" />{saving ? "Guardando..." : "Guardar"}</button></Access>
        </ActionBar>
      </form>
      {closeTarget !== null ? <AppDialog open size="sm" title={`Cerrar prefactura #${closeTarget}`} onClose={() => setCloseTarget(null)} closeDisabled={closing} footer={
        <><button autoFocus type="button" disabled={closing} onClick={() => setCloseTarget(null)} className="rounded-xl border border-border px-4 py-2">Cancelar</button><button type="button" disabled={closing} onClick={() => void confirmClose()} className="rounded-xl bg-primary px-4 py-2 text-primary-foreground">{closing ? "Cerrando..." : "Cerrar prefactura"}</button></>
      }><p>No podrás agregar ni editar datos, ni volver a seleccionarla en Prefactura. Podrás seleccionarla y facturarla desde Factura.</p></AppDialog> : null}
      {vehicleModalOpen ? <CreateVehicleModal suggestedPlate={suggestedPlate} onCancel={() => setVehicleModalOpen(false)} onCreated={(created, initialMileage, nextChangeDate) => {
        const createdOption = toVehicleOptionModelFirst(created);
        vehicleCache.current.set(created.codVeh, created);
        setVehicleOptions((current) => [createdOption, ...current.filter((option) => option.value !== createdOption.value)]);
        chooseVehicle(String(created.codVeh));
        setCurrentMileage(initialMileage);
        setNextChangeDateOverride(nextChangeDate);
        setVehicleSelectKey((current) => current + 1);
        setVehicleModalOpen(false);
      }} /> : null}
      {historyOpen ? (
        <PreFacturaHistoryModal
          shortcuts={vehicle ? { plate: vehicle.plaVeh.trim(), client: vehicle.nomCli.trim(), model: vehicle.desMod.trim(), year: vehicle.anoVeh > 0 ? vehicle.anoVeh : undefined } : {}}
          employeeNames={employeeNames}
          replacingLines={lines.length}
          canLoad={isEditable && !closing && !saving && !loadingDraft}
          onCancel={() => setHistoryOpen(false)}
          onLoad={loadFromHistory}
        />
      ) : null}
      {openListModal ? <OpenPreInvoiceModal onCancel={() => setOpenListModal(false)} onSelect={(selectedNumber) => { setOpenListModal(false); void loadDraft(selectedNumber); }} /> : null}
      {convertingPreInvoiceNumber !== null ? (
        <ConvertToInvoiceModal
          preInvoiceNumber={convertingPreInvoiceNumber}
          onCancel={() => setConvertingPreInvoiceNumber(null)}
          onConverted={handleConverted}
        />
      ) : null}
    </section>
  );
}

type CatalogKind = "make" | "model" | "color";

interface CatalogCreation {
  kind: CatalogKind;
  suggestion: string;
}

interface CatalogLoadingState {
  makes: boolean;
  models: boolean;
  colors: boolean;
  customers: boolean;
}

function CreateVehicleModal({ suggestedPlate, onCancel, onCreated }: { suggestedPlate: string; onCancel: () => void; onCreated: (vehicle: Vehiculo, initialMileage: number, nextChangeDate: string) => void }) {
  const compactViewport = useCompactViewport({ includeTouch: true });
  const [makes, setMakes] = useState<CatalogOption[]>([]);
  const [models, setModels] = useState<CatalogOption[]>([]);
  const [colors, setColors] = useState<CatalogOption[]>([]);
  const [customers, setCustomers] = useState<SearchableSelectOption[]>([]);
  const [form, setForm] = useState<VehiculoInput>({ plaVeh: compactViewport ? suggestedPlate : suggestedPlate.slice(0, 10), codMar: 0, codMod: 0, codCol: 0, anoVeh: new Date().getFullYear(), codCli: 0, nulo: 0, desVeh: "", kmsCam: DEFAULT_CHANGE_CODE, tieCam: DEFAULT_CHANGE_CODE, tipCam: null, alerta: null });
  const [nextChangeDateValue, setNextChangeDateValue] = useState("");
  const [nextDateEdited, setNextDateEdited] = useState(false);
  const [catalogCreation, setCatalogCreation] = useState<CatalogCreation | null>(null);
  const [customerCreation, setCustomerCreation] = useState<string | null>(null);
  const [customerSelectKey, setCustomerSelectKey] = useState(0);
  const [provisionalOwner, setProvisionalOwner] = useState(false);
  const [provisionalCustomerAvailable, setProvisionalCustomerAvailable] = useState(false);
  const [loading, setLoading] = useState<CatalogLoadingState>({ makes: true, models: true, colors: true, customers: true });
  const [initialMileage, setInitialMileage] = useState(0);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    const finishLoading = (key: keyof CatalogLoadingState) => {
      if (active) setLoading((current) => ({ ...current, [key]: false }));
    };

    void loadAllPages((page) => GetAllMarcasVehiculo("", page, 100))
      .then((makeItems) => {
        if (!active) return;
        setMakes(sortOptions(makeItems.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codMar), text: item.desMar.trim() }))));
      })
      .catch((reason: unknown) => {
        if (active) setError(message(reason, "No se pudieron cargar las marcas."));
      })
      .finally(() => finishLoading("makes"));

    void loadAllPages((page) => GetAllModelos("", page, 100))
      .then((modelItems) => {
        if (!active) return;
        setModels(sortOptions(modelItems.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codMod), text: item.desMod.trim(), parentId: item.codMar }))));
      })
      .catch((reason: unknown) => {
        if (active) setError(message(reason, "No se pudieron cargar los modelos."));
      })
      .finally(() => finishLoading("models"));

    void loadAllPages((page) => GetAllColores("", page, 100))
      .then((colorItems) => {
        if (!active) return;
        setColors(sortOptions(colorItems.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codCol), text: item.desCol.trim() }))));
      })
      .catch((reason: unknown) => {
        if (active) setError(message(reason, "No se pudieron cargar los colores."));
      })
      .finally(() => finishLoading("colors"));

    void obtenerCustomer("", 1, 25)
      .then((customerPage) => {
        if (!active) return;
        setCustomers(customerPage.items.map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() })));
      })
      .catch((reason: unknown) => {
        if (active) setError(message(reason, "No se pudieron cargar los propietarios."));
      })
      .finally(() => finishLoading("customers"));

    void findCustomerById(1).then((customer) => {
      if (active) setProvisionalCustomerAvailable(customer.nulo === 0);
    }).catch(() => {
      if (active) setProvisionalCustomerAvailable(false);
    });

    return () => { active = false; };
  }, []);

  const setField = <K extends keyof VehiculoInput>(key: K, value: VehiculoInput[K]) => setForm((current) => ({ ...current, [key]: value }));
  const selectedMake = useMemo(() => makes.find((item) => item.value === String(form.codMar)), [makes, form.codMar]);
  const selectedCustomer = useMemo(() => customers.find((item) => item.value === String(form.codCli)), [customers, form.codCli]);
  const filteredModels = useMemo(() => models.filter((item) => item.parentId === form.codMar), [models, form.codMar]);
  // El vehículo guarda los códigos legacy de «Cambios cada» / «Tiempo» (vehdbfvehiculos.kmscam / tiecam).
  const suggestedNextMileage = initialMileage > 0 ? initialMileage + intervalKm(form.kmsCam) : 0;
  const suggestedNextDate = useMemo(() => {
    return nextChangeDate(new Date(), form.tieCam) ?? "";
  }, [form.tieCam]);

  const searchCustomers = async (search: string) => {
    const response = await obtenerCustomer(search, 1, 25);
    const options = response.items.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() }));
    setCustomers(options);
    return options;
  };

  const createCatalogItem = async (kind: CatalogKind, description: string) => {
    if (kind === "make") {
      const created = await CreateMarcaVehiculo({ desMar: description });
      setMakes((current) => sortOptions([...current, { value: String(created.codMar), text: created.desMar.trim() }]));
      setField("codMar", created.codMar);
      setField("codMod", 0);
      return;
    }
    if (kind === "model") {
      if (!form.codMar) throw new Error("Selecciona una marca antes de crear el modelo.");
      const created = await CreateModelo({ codMar: form.codMar, desMod: description });
      setModels((current) => sortOptions([...current, { value: String(created.codMod), text: created.desMod.trim(), parentId: created.codMar }]));
      setField("codMod", created.codMod);
      return;
    }
    const created = await CreateColor({ desCol: description });
    setColors((current) => sortOptions([...current, { value: String(created.codCol), text: created.desCol.trim() }]));
    setField("codCol", created.codCol);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError(null);
    setSaving(true);
    try {
      const make = makes.find((item) => item.value === String(form.codMar))?.text ?? "";
      const model = models.find((item) => item.value === String(form.codMod))?.text ?? "";
      const color = colors.find((item) => item.value === String(form.codCol))?.text ?? "";
      const created = await createVehiculo({ ...form, plaVeh: form.plaVeh.trim().toUpperCase(), desVeh: form.desVeh.trim() || `${make} ${model} ${form.anoVeh} ${color}`.trim() });
      onCreated(await getVehiculo(created.codVeh), initialMileage, nextDateEdited ? nextChangeDateValue : suggestedNextDate);
    } catch (reason) {
      setError(message(reason, "No se pudo crear el vehículo."));
      setSaving(false);
    }
  };

  return (
    <>
      <div className={`fixed inset-0 z-50 grid ${compactViewport ? "place-items-stretch overflow-hidden bg-background" : "place-items-center overflow-y-auto bg-slate-950/50 p-4 backdrop-blur-[2px]"}`}>
        <form onSubmit={submit} className={`${compactViewport ? "flex h-dvh max-h-dvh max-w-none flex-col rounded-none border-0" : "my-auto max-h-[92vh] max-w-3xl rounded-2xl border border-border"} w-full overflow-hidden bg-card shadow-2xl`} role="dialog" aria-modal="true" aria-labelledby="create-vehicle-title">
          <div className={`flex shrink-0 items-start justify-between gap-4 border-b border-border ${compactViewport ? "px-4 pb-4 pt-[max(1rem,env(safe-area-inset-top))]" : "px-6 py-4"}`}>
            <div>
              <p className="text-xs font-semibold uppercase tracking-wider text-primary">Registro de vehículos</p>
              <h2 id="create-vehicle-title" className="mt-1 text-xl font-bold">Crear vehículo</h2>
              <p className="mt-1 text-sm text-muted-foreground">El vehículo quedará seleccionado al guardar.</p>
            </div>
            <button type="button" onClick={onCancel} disabled={saving} className="grid size-9 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
          </div>
          <div className={`grid min-h-0 flex-1 gap-4 overflow-y-auto px-4 py-5 sm:grid-cols-2 sm:px-6 ${compactViewport ? "" : "max-h-[68vh]"}`}>
            {compactViewport ? <PlateInput required disabled={saving} maxLength={10} value={form.plaVeh} onChange={(plate) => setField("plaVeh", plate)} /> : <Field label="Placa"><input autoFocus required maxLength={10} value={form.plaVeh} onChange={(event) => setField("plaVeh", event.target.value.toUpperCase())} placeholder="Ej. A123456" /></Field>}
            <Field label="Año"><input required type="number" inputMode="numeric" min={1900} max={2100} value={form.anoVeh} onChange={(event) => setField("anoVeh", Number(event.target.value))} /></Field>
            <Field label="Marca">
              <SearchableSelect label="Marca" value={form.codMar ? String(form.codMar) : ""} options={makes} placeholder={loading.makes ? "Cargando marcas..." : "Seleccionar marca"} disabled={loading.makes} sheet={{ title: "Seleccionar marca", searchPlaceholder: "Buscar marca", touch: true }} createActionLabel="Crear marca nueva" onCreateAction={(search) => setCatalogCreation({ kind: "make", suggestion: search })} onChange={(value) => { setField("codMar", Number(value)); setField("codMod", 0); }} />
            </Field>
            <Field label="Modelo">
              <SearchableSelect label="Modelo" value={form.codMod ? String(form.codMod) : ""} options={filteredModels} placeholder={form.codMar ? loading.models ? "Cargando modelos..." : "Seleccionar modelo" : "Selecciona primero la marca"} disabled={loading.models || !form.codMar} sheet={{ title: "Seleccionar modelo", searchPlaceholder: "Buscar modelo", touch: true }} createActionLabel={selectedMake ? `Crear modelo para ${selectedMake.text}` : undefined} onCreateAction={selectedMake ? (search) => setCatalogCreation({ kind: "model", suggestion: search }) : undefined} onChange={(value) => setField("codMod", Number(value))} />
            </Field>
            <Field label="Color">
              <SearchableSelect label="Color" value={form.codCol ? String(form.codCol) : ""} options={colors} placeholder={loading.colors ? "Cargando colores..." : "Seleccionar color"} disabled={loading.colors} sheet={{ title: "Seleccionar color", searchPlaceholder: "Buscar color", touch: true }} createActionLabel="Crear color nuevo" onCreateAction={(search) => setCatalogCreation({ kind: "color", suggestion: search })} onChange={(value) => setField("codCol", Number(value))} />
            </Field>
            <div className="min-w-0">
              <FieldLabel>Propietario</FieldLabel>
              <label htmlFor="vehicle-provisional-owner" className={`mb-2 grid w-full grid-cols-[1.25rem_minmax(0,1fr)] items-start gap-3 rounded-xl border px-3.5 py-3 text-left transition-colors ${provisionalOwner ? "border-amber-300 bg-amber-50/70" : "border-border bg-muted/20 hover:bg-muted/40"} ${!provisionalCustomerAvailable || saving ? "cursor-not-allowed opacity-60" : "cursor-pointer"}`}>
                <input id="vehicle-provisional-owner" type="checkbox" className="mt-0.5 size-4 shrink-0 accent-primary" disabled={!provisionalCustomerAvailable || saving} checked={provisionalOwner} onChange={(event) => { const checked = event.target.checked; setProvisionalOwner(checked); setField("codCli", checked ? 1 : 0); }} />
                <span className="min-w-0">
                  <span className="block text-sm font-semibold leading-5">Aún no tengo los datos del cliente</span>
                  <span className="mt-0.5 block text-xs leading-5 text-muted-foreground">Usar CLIENTE DE CONTADO como propietario temporal.</span>
                  {!provisionalCustomerAvailable ? <span className="mt-1 block text-xs text-destructive">El cliente provisional no está disponible.</span> : null}
                </span>
              </label>
              {provisionalOwner ? (
                <div className="grid min-h-12 grid-cols-[1rem_minmax(0,1fr)] items-center gap-x-2 rounded-xl border border-amber-200 bg-amber-50/60 px-3 py-2">
                  <FiCheck aria-hidden="true" className="row-span-2 size-4 shrink-0 text-amber-700" />
                  <span className="min-w-0 truncate text-sm font-medium text-amber-900">CLIENTE DE CONTADO <span className="font-normal text-amber-800">· temporal</span></span>
                  <span className="text-xs leading-4 text-amber-800">Se puede cambiar al facturar</span>
                </div>
              ) : <>
                <SearchableSelect key={customerSelectKey} label="Propietario" value={form.codCli ? String(form.codCli) : ""} options={customers} placeholder={loading.customers ? "Cargando propietarios..." : "Buscar cliente"} disabled={loading.customers} searchOptions={searchCustomers} sheet={{ title: "Seleccionar propietario", searchPlaceholder: "Buscar cliente", touch: true }} createActionLabel="Crear cliente nuevo" onCreateAction={(search) => setCustomerCreation(search)} onChange={(value) => setField("codCli", Number(value))} />
                {selectedCustomer ? <span className="mt-1.5 flex items-center gap-1.5 text-xs font-medium text-emerald-700"><FiCheck aria-hidden="true" />{selectedCustomer.text} · seleccionado</span> : null}
              </>}
            </div>
            <div className="rounded-2xl border border-primary/15 bg-primary/[.035] p-4 sm:col-span-2">
              <div className="mb-4 flex items-start gap-3">
                <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-primary/10 text-primary"><FiTool aria-hidden="true" /></span>
                <div><h3 className="text-sm font-semibold">Lectura y ciclo de mantenimiento</h3><p className="mt-0.5 text-xs text-muted-foreground">La lectura actual pasará a la pre-factura y se guardará al registrar el servicio.</p></div>
              </div>
              <div className="grid gap-4 sm:grid-cols-3">
                <Field label="KMS / MILLAS"><input required type="number" inputMode="numeric" min={0} max={999999999999999} step={1} value={initialMileage === 0 ? "" : initialMileage} onChange={(event) => setInitialMileage(Number(event.target.value))} /></Field>
                <Field label="Cambios cada"><select className="w-full" value={form.kmsCam} onChange={(event) => setField("kmsCam", Number(event.target.value))}>{CHANGE_INTERVAL_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field>
                <Field label="Tiempo"><select className="w-full" value={form.tieCam} onChange={(event) => { setField("tieCam", Number(event.target.value)); setNextDateEdited(false); }}>{CHANGE_TIME_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field>
              </div>
              <div className="mt-4 grid gap-3 sm:grid-cols-2">
                <div className="rounded-xl border border-border bg-card px-3.5 py-3"><span className="block text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">Próx. Cambio</span><strong className="mt-1 block text-base tabular-nums">{suggestedNextMileage > 0 ? number.format(suggestedNextMileage) : "No definido"}</strong></div>
                <Field label="Próxima fecha sugerida"><input required type="date" value={nextDateEdited ? nextChangeDateValue : suggestedNextDate} onChange={(event) => { setNextDateEdited(true); setNextChangeDateValue(event.target.value); }} /></Field>
              </div>
            </div>
            <Field label="Descripción" wide><input maxLength={140} value={form.desVeh} onChange={(event) => setField("desVeh", event.target.value)} placeholder="Se completa automáticamente si la dejas vacía" /></Field>
            {error ? <p className="rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive sm:col-span-2" role="alert">{error}</p> : null}
          </div>
          <div className={`flex shrink-0 justify-end gap-3 border-t border-border bg-muted/30 px-4 pt-3 sm:px-6 ${compactViewport ? "pb-[max(1rem,env(safe-area-inset-bottom))]" : "py-4"}`}>
            <button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border bg-card px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Cancelar</button>
            <Access capability="create"><button type="submit" disabled={saving || !form.plaVeh.trim() || !form.codMar || !form.codMod || !form.codCol || !form.codCli} className="rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-50">{saving ? "Guardando..." : "Crear y seleccionar"}</button></Access>
          </div>
        </form>
      </div>
      {catalogCreation ? (
        <CatalogCreationDialog
          kind={catalogCreation.kind}
          suggestion={catalogCreation.suggestion}
          makeName={selectedMake?.text}
          onCancel={() => setCatalogCreation(null)}
          onCreate={async (description) => {
            await createCatalogItem(catalogCreation.kind, description);
            setCatalogCreation(null);
          }}
        />
      ) : null}
      {customerCreation !== null ? (
        <CustomerCreationDialog
          suggestion={customerCreation}
          onCancel={() => setCustomerCreation(null)}
          onCreate={async (customer) => {
            const created = await InsertarCliente(customer);
            const option = { value: String(created.codcli), text: created.nomcli.trim() };
            setCustomers((current) => sortOptions([option, ...current.filter((item) => item.value !== option.value)]));
            setField("codCli", created.codcli);
            setCustomerSelectKey((current) => current + 1);
            setCustomerCreation(null);
          }}
        />
      ) : null}
    </>
  );
}

const PRE_INVOICE_LIST_PAGE_SIZE = 20;
/** Tamaño de página al recorrer el catálogo completo de productos (~3,700 en duke_comun). */
const PRODUCT_PAGE_SIZE = 500;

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
    // Solo abiertas: las cerradas, anuladas o facturadas no se pueden seleccionar en Prefactura.
    void getPreInvoices(activeSearch, page, PRE_INVOICE_LIST_PAGE_SIZE, controller.signal, { onlyOpen: true })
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

  // Búsqueda mientras se escribe (también en móvil, donde no hay botón "Buscar").
  useEffect(() => {
    const term = search.trim();
    if (term === activeSearch) return;
    const timer = window.setTimeout(() => { setActiveSearch(term); setPage(1); }, 300);
    return () => window.clearTimeout(timer);
  }, [search, activeSearch]);

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
  };

  const statusBadge = (item: PreInvoiceSummary) => item.status === "open"
    ? <span className="shrink-0 rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-semibold text-emerald-700">Abierta</span>
    : <span className="shrink-0 rounded-full bg-muted px-2 py-0.5 text-xs font-semibold text-muted-foreground">{PRE_INVOICE_STATUS_LABELS[item.status]}</span>;

  return (
    // Móvil: pantalla completa; tablet: hoja centrada (igual que los selectores de vehículo/cliente); escritorio (xl): tabla.
    // En móvil el diálogo se fija a los cuatro bordes (no se centra con w-full/h-dvh): así nunca se sale de la pantalla.
    <div className="fixed inset-0 z-50 overflow-hidden bg-slate-950/50 backdrop-blur-[2px] md:grid md:place-items-center md:p-4" onMouseDown={(event) => { if (event.target === event.currentTarget) onCancel(); }}>
      <div className="fixed inset-0 flex min-w-0 flex-col overflow-hidden bg-background md:static md:inset-auto md:h-[min(88dvh,46rem)] md:w-full md:max-w-xl md:rounded-2xl md:border md:border-border md:shadow-2xl xl:h-auto xl:max-h-[85vh] xl:max-w-3xl xl:bg-card" role="dialog" aria-modal="true" aria-labelledby="open-pre-invoice-title">
        <div className="flex shrink-0 items-start justify-between gap-4 px-4 pb-3 pt-[max(1rem,env(safe-area-inset-top))] xl:border-b xl:border-border xl:px-6 xl:py-4">
          <div className="min-w-0">
            <p className="hidden text-xs font-semibold uppercase tracking-wider text-primary xl:block">Pre-facturas</p>
            <h2 id="open-pre-invoice-title" className="text-xl font-bold tracking-tight xl:mt-1">Abrir pre-factura</h2>
            <p className="mt-0.5 text-sm text-muted-foreground xl:mt-1">Solo se muestran las abiertas. Las cerradas se facturan desde Factura.</p>
          </div>
          <button type="button" onClick={onCancel} className="grid size-10 shrink-0 place-items-center rounded-xl text-muted-foreground hover:bg-muted xl:size-9 xl:rounded-lg" aria-label="Cerrar"><FiX className="size-5 xl:size-4" /></button>
        </div>
        <form onSubmit={submitSearch} className="flex shrink-0 gap-2 px-4 pb-3 xl:border-b xl:border-border xl:px-6 xl:py-3">
          <label className="relative block min-w-0 flex-1">
            <span className="sr-only">Buscar pre-factura</span>
            <FiSearch aria-hidden="true" className="pointer-events-none absolute left-3.5 top-1/2 size-5 -translate-y-1/2 text-muted-foreground xl:size-4" />
            <input type="search" enterKeyHint="search" autoComplete="off" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número, placa o cliente" className="min-h-12 w-full bg-card pl-11 text-base xl:min-h-0 xl:py-2 xl:pl-10 xl:text-sm" />
          </label>
          <button type="submit" className="hidden rounded-xl border border-border bg-card px-4 py-2 text-sm font-semibold hover:bg-muted xl:block">Buscar</button>
        </form>
        <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain">
          {error ? <p className="mx-4 mb-3 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive xl:m-4" role="alert">{error}</p> : null}
          {!error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron pre-facturas abiertas.</p> : null}
          {loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">Buscando...</p> : null}
          {items.length > 0 ? (
            <>
              <ul className="flex flex-col gap-2.5 px-4 pb-4 xl:hidden">
                {items.map((item) => (
                  <li key={item.number}>
                    <button type="button" disabled={!item.isEditable} onClick={() => onSelect(item.number)} className="flex w-full items-start gap-3 rounded-2xl border border-border bg-card px-4 py-3.5 text-left transition-colors hover:bg-muted/40 disabled:cursor-not-allowed disabled:bg-muted/30 disabled:opacity-70">
                      <span className="min-w-0 flex-1">
                        <span className="block break-words text-base font-bold leading-snug text-foreground">{item.vehicleDescription || "Vehículo sin modelo"}</span>
                        <span className="mt-1 flex items-center gap-2"><span className="font-mono text-sm font-semibold text-muted-foreground">#{item.number}</span>{statusBadge(item)}</span>
                        <span className="mt-0.5 block truncate text-sm text-muted-foreground"><span className="font-mono font-semibold text-foreground">{item.plate}</span> · {new Date(item.date).toLocaleDateString("es-DO")}</span>
                        <span className="mt-0.5 block truncate text-sm text-muted-foreground">{item.clientName}</span>
                      </span>
                      <strong className="shrink-0 pt-0.5 tabular-nums">{money.format(item.total)}</strong>
                    </button>
                  </li>
                ))}
              </ul>
              <table className="hidden w-full text-left text-[13px] xl:table">
                <thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr><th className="px-4 py-2">Vehículo</th><th className="px-4 py-2">Número</th><th className="px-4 py-2">Placa</th><th className="px-4 py-2">Cliente</th><th className="px-4 py-2 text-right">Total</th><th className="px-4 py-2">Estado</th></tr></thead>
                <tbody className="divide-y divide-border">
                  {items.map((item) => (
                    <tr key={item.number} aria-disabled={!item.isEditable} onClick={() => { if (item.isEditable) onSelect(item.number); }} className={item.isEditable ? "cursor-pointer hover:bg-muted/30" : "bg-muted/20 text-muted-foreground"}>
                      <td className="px-4 py-2 font-semibold">{item.vehicleDescription || "—"}</td>
                      <td className="px-4 py-2 font-mono"><button type="button" disabled={!item.isEditable} className="block text-left disabled:cursor-not-allowed">#{item.number}</button><span className="block text-xs font-sans font-normal text-muted-foreground">{new Date(item.date).toLocaleDateString("es-DO")}</span></td>
                      <td className="px-4 py-2 font-mono">{item.plate}</td>
                      <td className="px-4 py-2">{item.clientName}</td>
                      <td className="px-4 py-2 text-right tabular-nums">{money.format(item.total)}</td>
                      <td className="px-4 py-2">{statusBadge(item)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          ) : null}
        </div>
        <div className="shrink-0 bg-card pb-[env(safe-area-inset-bottom)]">
          <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="pre-facturas" />
        </div>
      </div>
    </div>
  );
}

function ConvertToInvoiceModal({ preInvoiceNumber, onCancel, onConverted }: {
  preInvoiceNumber: number;
  onCancel: () => void;
  onConverted: (result: { preInvoiceNumber: number; invoiceNumber: string; ncf: string; total: number; creditAmount: number; paidAmount: number; ownerAssignmentPending?: boolean }) => void;
}) {
  const [preInvoice, setPreInvoice] = useState<PreInvoice | null>(null);
  const [creditCustomer, setCreditCustomer] = useState<Customer | null>(null);
  const [customerOptions, setCustomerOptions] = useState<SearchableSelectOption[]>([]);
  const [customerCreation, setCustomerCreation] = useState<string | null>(null);
  const [customerSelectKey, setCustomerSelectKey] = useState(0);
  const [employees, setEmployees] = useState<PreInvoiceEmployee[]>([]);
  const [ncfType, setNcfType] = useState("");
  const [invoiceKind, setInvoiceKind] = useState<0 | 1>(0);
  const [salespersonId, setSalespersonId] = useState("");
  const [dueDate, setDueDate] = useState("");
  const [cashAmount, setCashAmount] = useState(0);
  const [cardAmount, setCardAmount] = useState(0);
  const [checkAmount, setCheckAmount] = useState(0);
  const cashTouchedRef = useRef(false);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    void Promise.all([getPreInvoice(preInvoiceNumber), loadAllPages((page) => getPreInvoiceEmployees(page)), obtenerCustomer("", 1, 25)])
      .then(async ([loadedPreInvoice, loadedEmployees, customers]) => {
        const loadedCreditCustomer = await findCustomerById(loadedPreInvoice.clientId);
        if (!active) return;
        setPreInvoice(loadedPreInvoice);
        setCreditCustomer(loadedCreditCustomer);
        setCustomerOptions([
          { value: String(loadedCreditCustomer.codcli), text: loadedCreditCustomer.nomcli.trim() },
          ...customers.items.filter((item) => item.nulo === 0 && item.codcli !== loadedCreditCustomer.codcli).map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() })),
        ]);
        setEmployees(loadedEmployees);
        setCashAmount(loadedPreInvoice.total);
        cashTouchedRef.current = false;
        if (!loadedPreInvoice.canInvoice) {
          setError(`La pre-factura #${loadedPreInvoice.number} ya no admite conversión (ya fue facturada o anulada).`);
        }
      })
      .catch((reason: unknown) => {
        if (active) setError(message(reason, "No se pudo cargar la pre-factura."));
      })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [preInvoiceNumber]);

  const employeeOptions = useMemo(
    () => employees.map((employee) => ({ value: String(employee.code), text: employee.name })),
    [employees],
  );

  const searchCustomers = async (search: string) => {
    const response = await obtenerCustomer(search, 1, 25);
    const options = response.items.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() }));
    setCustomerOptions(options);
    return options;
  };

  const selectInvoiceCustomer = async (customerId: number) => {
    const selected = await findCustomerById(customerId);
    setCreditCustomer(selected);
    setCustomerOptions((current) => [
      { value: String(selected.codcli), text: selected.nomcli.trim() },
      ...current.filter((option) => option.value !== String(selected.codcli)),
    ]);
    setCustomerSelectKey((current) => current + 1);
  };

  const paymentsTotal = cashAmount + cardAmount + checkAmount;
  const preInvoiceTotal = preInvoice
    ? Math.max(0, Math.round(((TAX_EXEMPT_NCF_TYPES.has(ncfType) ? preInvoice.subtotal : preInvoice.total) + Number.EPSILON) * 100) / 100)
    : 0;
  const creditSplit = calculateCreditSplit(preInvoiceTotal, creditCustomer?.limcre ?? 0, creditCustomer?.balcli ?? 0);
  const amountToCollect = invoiceKind === 1 ? creditSplit.paymentDue : preInvoiceTotal;
  // El efectivo tecleado puede exceder el total (p. ej. pagan 1000 una factura de 915):
  // requiredCash es lo que hace falta cobrar en efectivo, changeDue el vuelto a devolver, y
  // appliedCash lo que realmente se factura. Solo efectivo admite sobrepago.
  const requiredCash = Math.max(0, Math.round((amountToCollect - cardAmount - checkAmount + Number.EPSILON) * 100) / 100);
  const changeDue = Math.max(0, Math.round((cashAmount - requiredCash + Number.EPSILON) * 100) / 100);
  const appliedCash = Math.round((cashAmount - changeDue + Number.EPSILON) * 100) / 100;
  const paymentsInsufficient = Boolean(preInvoice) && paymentsTotal - changeDue < amountToCollect - 0.01;

  useEffect(() => {
    if (!preInvoice || cashTouchedRef.current) return;
    setCashAmount(Math.max(0, Math.round((amountToCollect - cardAmount - checkAmount + Number.EPSILON) * 100) / 100));
  }, [amountToCollect, cardAmount, checkAmount, preInvoice]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!preInvoice) return;
    setError(null);
    if (!preInvoice.canInvoice) { setError("Esta pre-factura ya no admite conversión."); return; }
    if (!creditCustomer) { setError("Selecciona el cliente que recibir la factura."); return; }
    if (invoiceKind === 1 && creditCustomer.codcli === 1) { setError("Selecciona un cliente identificado para facturar a crédito."); return; }
    if (!ncfType) { setError("Selecciona el tipo de comprobante fiscal (e-NCF)."); return; }
    if (!salespersonId) { setError("Selecciona el vendedor."); return; }
    if (invoiceKind === 1 && !dueDate) { setError("Especifica la fecha de vencimiento de la factura a crédito."); return; }
    if (paymentsInsufficient || Math.round((paymentsTotal - changeDue + Number.EPSILON) * 100) / 100 !== amountToCollect) { setError(`Los pagos deben cubrir ${money.format(amountToCollect)} después del credito aplicado.`); return; }

    // Se manda appliedCash (no el efectivo tecleado): el vuelto es un concepto de UI, no se factura.
    const candidatePayments: InvoicePaymentInput[] = [
      { method: "Efectivo", amount: appliedCash },
      { method: "Tarjeta", amount: cardAmount },
      { method: "Cheque", amount: checkAmount },
    ];
    const payments = candidatePayments.filter((payment) => payment.amount > 0);

    setSaving(true);
    try {
      const result = await createInvoiceFromPreInvoice({
        preInvoiceNumber,
        customerId: creditCustomer.codcli,
        ncfType,
        invoiceKind,
        salespersonId: Number(salespersonId),
        dueDate: invoiceKind === 1 ? dueDate : null,
        payments,
      });
      onConverted({ preInvoiceNumber, invoiceNumber: result.number, ncf: result.ncf, total: result.total, creditAmount: result.creditAmount, paidAmount: result.paidAmount, ownerAssignmentPending: result.ownerAssignmentPending });
    } catch (reason) {
      setError(message(reason, "No se pudo generar la factura."));
      setSaving(false);
    }
  };

  return (
    // overflow-y-auto + my-auto: en tablet horizontal (credito + pagos) el formulario es más alto que la
    // pantalla; así se desplaza desde arriba en vez de cortarse y dejar fuera Vendedor y "Generar factura".
    // max-w-xl: con letra de 16 px en táctil, los montos de Efectivo/Tarjeta/Cheque caben completos.
    <>
    <div className="fixed inset-0 z-[70] grid place-items-center overflow-y-auto overscroll-contain bg-slate-950/55 p-4 backdrop-blur-[2px]">
      <form onSubmit={submit} className="my-auto w-full max-w-xl rounded-2xl border border-border bg-card p-6 shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="convert-invoice-title">
        <div className="flex items-start justify-between gap-4">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Pre-factura #{preInvoiceNumber}</p>
            <h3 id="convert-invoice-title" className="mt-1 text-xl font-bold">Convertir a factura</h3>
            <p className="mt-1 text-sm text-muted-foreground">Se generará un e-NCF y no podrá deshacerse.</p>
          </div>
          <button type="button" onClick={onCancel} disabled={saving} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>

        {loading ? <p className="mt-6 text-sm text-muted-foreground">Cargando...</p> : null}

        {!loading && preInvoice ? (
          <div className="mt-5 flex flex-col gap-4">
            <div className="rounded-xl border border-border bg-muted/20 px-3.5 py-3 text-sm">
              <div className="flex items-center justify-between"><span className="text-muted-foreground">Cliente</span><span className="font-medium">{preInvoice.clientName}</span></div>
              {preInvoice.vehicleDescription ? <div className="mt-1 flex items-center justify-between gap-3"><span className="text-muted-foreground">Vehículo</span><span className="text-right font-medium">{preInvoice.vehicleDescription}</span></div> : null}
              <div className="mt-1 flex items-center justify-between"><span className="text-muted-foreground">Placa</span><span className="font-mono font-medium">{preInvoice.plate}</span></div>
              <div className="mt-1 flex items-center justify-between border-t border-border pt-1.5"><span className="font-semibold">Total</span><strong className="text-lg text-primary">{money.format(preInvoiceTotal)}</strong></div>
            </div>

            <Field label="Cliente que recibe la factura">
              <SearchableSelect key={customerSelectKey} label="Cliente que recibe la factura" value={creditCustomer ? String(creditCustomer.codcli) : ""} options={customerOptions} placeholder="Buscar cliente" searchOptions={searchCustomers} sheet={{ title: "Seleccionar cliente", searchPlaceholder: "Buscar cliente", touch: true }} createActionLabel="Crear cliente nuevo" onCreateAction={(search) => setCustomerCreation(search)} onChange={(value) => { void selectInvoiceCustomer(Number(value)).catch((reason) => setError(message(reason, "No se pudo cargar el cliente."))); }} />
              {creditCustomer?.codcli === 1 ? <span className="mt-1 block text-xs font-medium text-amber-700">El cliente provisional solo admite facturación de contado.</span> : null}
            </Field>

            <Field label="Tipo de comprobante (e-NCF)">
              <SearchableSelect label="Tipo de comprobante" value={ncfType} options={NCF_TYPE_OPTIONS} placeholder="Seleccionar tipo de e-NCF" onChange={(value) => { setNcfType(value); if (value === "45") setInvoiceKind(1); }} />
            </Field>

            {ncfType !== "45" ? <div>
              <FieldLabel>Tipo de factura</FieldLabel>
              <div className="flex gap-2">
                <button type="button" onClick={() => setInvoiceKind(0)} className={`flex-1 rounded-xl border px-3 py-2 text-sm font-semibold ${invoiceKind === 0 ? "border-primary bg-primary/10 text-primary" : "border-border text-muted-foreground hover:bg-muted"}`}>Contado</button>
                <button type="button" onClick={() => setInvoiceKind(1)} className={`flex-1 rounded-xl border px-3 py-2 text-sm font-semibold ${invoiceKind === 1 ? "border-primary bg-primary/10 text-primary" : "border-border text-muted-foreground hover:bg-muted"}`}>Crédito</button>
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
                  onCashChange={setCashAmount}
                  onCardChange={setCardAmount}
                  onCheckChange={setCheckAmount}
                />
                <div className="mt-2 rounded-xl border border-border/80 bg-muted/20 px-3 py-2">
                  <p className={`flex justify-between gap-3 text-xs ${paymentsInsufficient ? "font-semibold text-destructive" : "text-muted-foreground"}`}><span>Total pagado</span><span className="tabular-nums">{money.format(paymentsTotal)} / {money.format(preInvoice.total)}</span></p>
                  {changeDue > 0 ? <p className="mt-1.5 flex justify-between gap-3 border-t border-border pt-1.5 text-xs font-semibold text-emerald-700"><span>Vuelto a devolver</span><span className="tabular-nums">{money.format(changeDue)}</span></p> : null}
                </div>
              </div>
            )}

            {invoiceKind === 1 ? <div className="rounded-xl border border-border bg-muted/20 px-3 py-2 text-xs">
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

            <Field label="Vendedor">
              <SearchableSelect label="Vendedor" value={salespersonId} options={employeeOptions} placeholder="Seleccionar vendedor" onChange={setSalespersonId} />
            </Field>

            {error ? <p className="rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}

            <div className="flex justify-end gap-3 border-t border-border pt-4">
              <button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Cancelar</button>
              <button type="submit" disabled={saving || !preInvoice.canInvoice} className="rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-50">{saving ? "Generando..." : "Generar factura"}</button>
            </div>
          </div>
        ) : null}
        {!loading && !preInvoice && error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
      </form>
    </div>
    {customerCreation !== null ? <CustomerCreationDialog suggestion={customerCreation} onCancel={() => setCustomerCreation(null)} onCreate={async (customer: CreateCustomer) => {
      const created = await InsertarCliente(customer);
      setCreditCustomer(created);
      setCustomerOptions((current) => [{ value: String(created.codcli), text: created.nomcli.trim() }, ...current.filter((option) => option.value !== String(created.codcli))]);
      setCustomerSelectKey((current) => current + 1);
      setCustomerCreation(null);
    }} /> : null}
    </>
  );
}

function CatalogCreationDialog({ kind, suggestion, makeName, onCancel, onCreate }: { kind: CatalogKind; suggestion: string; makeName?: string; onCancel: () => void; onCreate: (description: string) => Promise<void> }) {
  const compactViewport = useCompactViewport({ includeTouch: true });
  const [description, setDescription] = useState(suggestion.trim());
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const noun = kind === "make" ? "marca" : kind === "model" ? "modelo" : "color";
  const title = kind === "model" && makeName ? `Crear modelo para ${makeName}` : `Crear ${noun}`;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    const normalizedDescription = description.trim();
    if (!normalizedDescription) {
      setError(`Escribe el nombre ${noun === "modelo" ? "del" : "de la"} ${noun}.`);
      return;
    }
    setError(null);
    setSaving(true);
    try {
      await onCreate(normalizedDescription);
    } catch (reason) {
      setError(message(reason, `No se pudo crear ${noun === "modelo" ? "el" : "la"} ${noun}.`));
      setSaving(false);
    }
  };

  return (
    <div className={`fixed inset-0 z-[70] grid ${compactViewport ? "place-items-stretch overflow-hidden bg-background" : "place-items-center bg-slate-950/55 p-4 backdrop-blur-[2px]"}`}>
      <form onSubmit={submit} className={`${compactViewport ? "h-dvh max-h-dvh max-w-none rounded-none border-0 p-4 pt-[max(1.25rem,env(safe-area-inset-top))]" : "max-w-md rounded-2xl border border-border p-6"} flex w-full flex-col overflow-y-auto bg-card shadow-2xl`} role="dialog" aria-modal="true" aria-labelledby="catalog-creation-title">
        <div className="flex items-start justify-between gap-4">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Catálogo de vehículos</p>
            <h3 id="catalog-creation-title" className="mt-1 text-xl font-bold">{title}</h3>
            <p className="mt-1 text-sm text-muted-foreground">Se guardará y quedará seleccionado en el vehículo.</p>
          </div>
          <button type="button" onClick={onCancel} disabled={saving} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>
        <label className={`mt-6 block ${compactViewport ? "flex-1" : ""}`}>
          <FieldLabel>Nombre</FieldLabel>
          <input autoFocus={!compactViewport} required maxLength={100} value={description} onChange={(event) => setDescription(event.target.value)} placeholder={kind === "make" ? "Ej. Toyota" : kind === "model" ? "Ej. Corolla" : "Ej. Azul"} className="w-full" />
        </label>
        {error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        <div className={`mt-6 flex shrink-0 justify-end gap-3 ${compactViewport ? "pb-[max(1rem,env(safe-area-inset-bottom))]" : ""}`}>
          <button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Cancelar</button>
          <Access capability="create"><button type="submit" disabled={saving || !description.trim()} className="rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-50">{saving ? "Guardando..." : `Crear ${noun}`}</button></Access>
        </div>
      </form>
    </div>
  );
}
