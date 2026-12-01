// QA-only harness: all responses are synthetic and stored in memory.
// No API/SQL client, no upstream proxy and no database connection is used here.
import http from "node:http";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const repository = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../..");
const webRoot = path.join(repository, "src/Presentation/Web");
const uiOrigin = "http://127.0.0.1:5199";
const mockOrigin = "http://127.0.0.1:5198";
process.env.VITE_API_BASE_URL = uiOrigin;
process.env.VITE_API_URL = uiOrigin;
process.env.API_PROXY_TARGET = mockOrigin;

const customer = {
  codcli: 9001, nomcli: "CLIENTE SINTETICO QA", dircli: "Direccion de prueba",
  telcli: "000-000-0000", codven: 9001, codciu: 1, codtip: 1, codrut: 1,
  dianac: 1, mesnac: 1, noitbi: 0, nocheq: 0, cueinc: 0, codcon: 1,
  rnccli: "", celcli: "", faxcli: "", tipncf: 1, nulo: 0, balcli: 0,
  fecing: "2026-10-16", emacli: "qa@example.invalid", limcre: 0,
  refcli: "", repcli: "", alecli: "", monpag: 0, fecpag: "2026-10-16",
  numpag: "", codesec: null,
};
const products = [
  { codPro: 9001, desPro: "PRODUCTO GRAVADO QA", itbPro: 1, preCon: 395 },
  { codPro: 9002, desPro: "PRODUCTO EXENTO QA", itbPro: 0, preCon: 100 },
].map((product) => ({
  exiPro: 100, cosPro: 50, refPro: "QA", barPro: "", codUni: 1,
  codMar: 1, codDep: 1, maxPro: 100, minPro: 0, tipPro: 1, codSup: 1,
  locPro: "QA", benCon: 0, benCre: 0, benEsp: 0, preCre: product.preCon,
  preEsp: product.preCon, desMax: 100, preCom: 0, monCom: 0, tipCom: 0,
  nulo: 0, prePro: product.preCon, desUni: "UNIDAD", abrUni: "UND",
  desMar: "QA", desDep: "PRUEBA", nomSup: "PROVEEDOR SINTETICO", ...product,
}));
const lookupCustomer = {
  code: customer.codcli, name: customer.nomcli, phone: customer.telcli,
  fax: "", mobile: "", address: customer.dircli, email: customer.emacli,
  city: "CIUDAD QA", salespersonId: 9001, salespersonName: "VENDEDOR QA",
  routeId: 1, routeName: "RUTA QA", taxId: "", conditionId: 1, taxExempt: false,
};
const catalogs = {
  conditions: [{ code: 1, description: "CONTADO QA" }, { code: 3, description: "CREDITO 30 DIAS QA" }],
  customerTypes: [{ code: 1, description: "CLIENTE QA" }],
  cities: [{ code: 1, description: "CIUDAD QA" }],
  departments: [{ code: 1, description: "PRUEBA QA" }],
};
const formats = [{ id: 1, name: "1 - Formato sintetico QA", report: "QA" }, { id: 2, name: "Pequeno QA", report: "QA" }];
const requests = [];
let scenario = {
  permissions: "all", permissionCodes: null, failSave: false, delayMs: 0,
  emptyProducts: false, authenticated: true, mustChangePassword: false,
  emptyProcesses: false, failProcessReads: false, processDetailStatus: 200,
  failProcessCancel: false, failReferenceSave: false,
  emptyAccounting: false, failAccountingReads: false, invalidAccountingResponse: false,
};
const processCancellations = new Map();
const processReferences = new Map();
const createdCustomers = new Map();
let documents = new Map();
let saveCount = 0;
const round = (value) => Math.round((value + Number.EPSILON) * 100) / 100;
function makeDocument(kind, input = {}, number) {
  const lines = (input.lines ?? [{ productId: 9001, quantity: 1, unitPrice: 395, discountPercent: 0 }]).map((line, index) => {
    const product = products.find((item) => item.codPro === line.productId) ?? products[0];
    const gross = round(line.quantity * line.unitPrice);
    const amount = product.itbPro ? round(gross / 1.18) : gross;
    const discount = round(amount * line.discountPercent / 100);
    // Mirrors the currently implemented variants only; not an independent business oracle.
    const tax = !product.itbPro ? 0 : kind === "quotes"
      ? round((amount - discount) * 0.18)
      : round(round(gross * (1 - line.discountPercent / 100)) - (amount - discount));
    return { ...line, order: index + 1, description: product.desPro, unitId: 1, unit: "UND", amount, discount, tax };
  });
  const subtotal = round(lines.reduce((sum, line) => sum + line.amount, 0));
  const discount = round(lines.reduce((sum, line) => sum + line.discount, 0));
  const tax = round(lines.reduce((sum, line) => sum + line.tax, 0));
  return {
    number: number ?? (kind === "sales-orders" ? "GQA000001" : "EQA000001"),
    date: input.date || "2026-10-16", dueDate: "2026-10-16",
    reference: input.reference ?? "QA", customerId: input.customerId ?? 9001,
    customerName: input.customerName ?? customer.nomcli, customerTaxId: "",
    customerAddress: customer.dircli, customerPhone: customer.telcli,
    conditionId: input.conditionId ?? 1, conditionName: "CONTADO QA", salespersonId: 9001,
    salespersonName: "VENDEDOR QA", routeId: 1, routeName: "RUTA QA",
    comment: input.comment ?? "DOCUMENTO SINTETICO - NO EXISTE EN SQL",
    subtotal, discount, tax, total: round(subtotal - discount + tax),
    status: kind === "sales-orders" ? "Activo" : "Activa", invoiceNumber: "", isEditable: true, lines,
  };
}
function resetDocuments() {
  documents = new Map();
  for (const kind of ["sales-orders", "quotes"]) {
    const document = makeDocument(kind);
    documents.set(`${kind}/${document.number}`, document);
    const processed = { ...document, number: kind === "sales-orders" ? "GQA000002" : "EQA000002", status: kind === "sales-orders" ? "Procesado" : "Facturada", invoiceNumber: "AQA000001", isEditable: false };
    documents.set(`${kind}/${processed.number}`, processed);
    const canceled = { ...document, number: kind === "sales-orders" ? "GQA000003" : "EQA000003", status: kind === "sales-orders" ? "Anulado" : "Anulada", isEditable: false };
    documents.set(`${kind}/${canceled.number}`, canceled);
  }
  saveCount = 0;
}
resetDocuments();
const processDefinitions = [
  { path: "/api/purchasing/orders", code: 12, prefix: "OCQA" },
  { path: "/api/purchasing/receipts", code: 13, prefix: "CPQA" },
  { path: "/api/purchasing/returns", code: 14, prefix: "DCQA" },
  { path: "/api/inventory/opening-balances", code: 15, prefix: "INQA" },
  { path: "/api/cash-reconciliations", code: 101, prefix: "CQQA" },
];
function processFixture(definition, index) {
  const opening = definition.code === 15;
  const cash = definition.code === 101;
  const number = cash ? String(900001 + index) : `${definition.prefix}${String(index + 1).padStart(4, "0")}`;
  const header = {
    number, date: `2026-10-${String(17 - index % 10).padStart(2, "0")}T${opening ? "00:00:00" : "09:15:00"}`,
    reference: `REFERENCIA QA ${index + 1}`, partyName: opening || cash ? null : "PROVEEDOR SINTETICO QA",
    total: opening ? null : cash ? 900.25 : 1234.56 + index,
    rawStatus: index % 3 === 0 ? 7 : index % 3 === 1 ? 0 : 1,
    branchId: 1, warehouseId: opening ? 2 : null, currencyId: opening || cash ? null : index % 2 + 1,
  };
  if (processCancellations.has(`${definition.path}/${number}`)) header.rawStatus = 1;
  if (processReferences.has(number) && opening) header.reference = processReferences.get(number);
  const fields = cash ? [
    { key: "userId", label: "Usuario", value: "9001" },
    { key: "shift", label: "Turno", value: "2" },
    { key: "recordedTime", label: "Hora guardada", value: "09:15:00" },
    { key: "count2000", label: "Billetes de 2000", value: "2" },
    { key: "count1000", label: "Billetes de 1000", value: "1" },
    { key: "count500", label: "Billetes de 500", value: "0" },
    { key: "count200", label: "Billetes de 200", value: "3" },
    { key: "count100", label: "Billetes de 100", value: "2" },
    { key: "count50", label: "Billetes de 50", value: "1" },
    { key: "count25", label: "Monedas de 25", value: "0" },
    { key: "count20", label: "Monedas de 20", value: "0" },
    { key: "count10", label: "Monedas de 10", value: "0" },
    { key: "count5", label: "Monedas de 5", value: "2" },
    { key: "count1", label: "Monedas de 1", value: "4" },
    { key: "declaredCash", label: "Efectivo declarado", value: "911.25" },
    { key: "systemCash", label: "Efectivo de sistema", value: "900.25" },
    { key: "declaredChecks", label: "Cheques declarados", value: null },
    { key: "openingCash", label: "Inicial de caja guardado", value: "100.00" },
    { key: "declaredCards", label: "Tarjetas declaradas", value: "200.00" },
    { key: "deposits", label: "Depósitos guardados", value: "50.00" },
    { key: "declaredOther", label: "Otros declarados", value: "0.00" },
    { key: "dollars", label: "Cantidad US guardada", value: "2.00" },
    { key: "dollarRate", label: "Tasa US guardada", value: "60.123456" },
    { key: "dollarTotal", label: "Total US guardado", value: "120.246912" },
    { key: "systemChecks", label: "Cheques del sistema", value: null },
    { key: "systemCards", label: "Tarjetas del sistema", value: "200.00" },
    { key: "systemTransfers", label: "Transferencias del sistema", value: "50.00" },
    { key: "systemCredits", label: "Créditos del sistema", value: "400.00" },
    { key: "systemOther", label: "Otros del sistema", value: "0.00" },
    { key: "sales", label: "Ventas guardadas", value: "1600.00" },
    // Deliberately does not equal a derived fixture calculation: UI must preserve it.
    { key: "difference", label: "Diferencia guardada", value: "-37.4500" },
  ] : opening ? [
    { key: "userId", label: "Código de responsable", value: "9001" },
    { key: "processedAt", label: "Fecha de procesamiento guardada", value: header.rawStatus === 0 ? "1900-01-01 00:00:00" : "2026-10-17 09:15:00" },
    { key: "recordedTime", label: "Hora guardada", value: "09:15:00" },
    { key: "accountingReference", label: "Referencia contable", value: null },
  ] : [
    { key: "subtotal", label: "Subtotal", value: "1090.123456" },
    { key: "discount", label: "Descuento", value: "10.25" },
    { key: "tax", label: "ITBIS", value: "194.42" },
    { key: "freight", label: "Flete", value: null },
    { key: "currency", label: "Moneda", value: String(header.currencyId) },
    { key: "exchangeRate", label: "Tasa", value: "60.123456" },
    { key: "comment", label: "Comentario", value: "DOCUMENTO SINTETICO QA" },
  ];
  const lines = [{
    position: 1, productId: cash ? null : 9001,
    description: cash ? "CLIENTE SINTETICO QA" : "PRODUCTO SINTETICO QA",
    unitName: cash ? "VENTA" : "UNIDAD", quantity: cash ? null : opening ? 12.3456 : 1.234567,
    unitPrice: cash ? null : opening ? 98.765432 : 1090.123456,
    discount: cash || opening ? null : 10.25, tax: cash || opening ? null : 194.42,
    amount: opening ? null : cash ? 900.25 : 1234.56,
    previousQuantity: opening ? 2.1234 : null, reference: cash ? "FACQA0001" : null,
    conversionFactor: opening ? 1.2345 : null, previousConversionFactor: opening ? 0.9876 : null,
    date: cash ? "2026-10-17T08:30:00" : null, rawStatus: cash ? 1 : null,
  }];
  return { header, fields, lines, readOnlyReason: "Consulta de documentos guardados. Las operaciones de registro quedan pendientes." };
}
function session() {
  return {
    employeeCode: 9001, username: "qa-synthetic", displayName: "QA SIN SQL",
    mustChangePassword: scenario.mustChangePassword, expiresAt: new Date(Date.now() + 3600000).toISOString(),
    permissions: (scenario.permissionCodes ?? [1, 7, 8, 9, 10, 11, 12, 13, 14, 15, 34, 35, 39, 101, 114, 115, 116, 18, 600, 601, 602, 631, 651, 654, 676]).map((code) => ({
      code, description: `PERMISO QA ${code}`, consult: scenario.permissions !== "none",
      create: scenario.permissions === "all" || scenario.permissions === "createOnly",
      modify: scenario.permissions === "all" || scenario.permissions === "modifyOnly",
      cancel: scenario.permissions === "all", print: scenario.permissions === "all",
    })),
  };
}
function cancellationReview(definition, fixture) {
  const base = {
    number: fixture.header.number, branchId: fixture.header.branchId, rawStatus: fixture.header.rawStatus,
    fingerprint: (fixture.header.rawStatus === 0 ? "a" : "b").repeat(64),
    canCancel: fixture.header.rawStatus === 0, reason: fixture.header.rawStatus === 0 ? null : "El estado del documento no permite anularlo.",
  };
  return definition.code === 12 ? { ...base, orderStatus: 0, linkedPurchase: "", processed: "", hasReceivedLines: false }
    : { ...base, affectedDocuments: [{ source: "Ventas · empresa principal", count: 1 }, { source: "Ingresos · empresa secundaria", count: 2 }] };
}
function paged(items, url) {
  const page = Number(url.searchParams.get("page") ?? 1);
  const pageSize = Number(url.searchParams.get("pageSize") ?? 25);
  return { items, page, pageSize, totalItems: items.length, totalPages: items.length ? 1 : 0 };
}
const json = (response, status, value) => {
  response.writeHead(status, { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store", "X-QA-Synthetic": "true" });
  response.end(JSON.stringify(value));
};
const mock = http.createServer(async (request, response) => {
  const url = new URL(request.url, mockOrigin);
  if (url.pathname === "/__qa/state") return json(response, 200, { scenario, saveCount, requests });
  if (url.pathname === "/__qa/configure" && request.method === "POST") {
    let body = ""; for await (const part of request) body += part;
    const incoming = JSON.parse(body || "{}");
    scenario = { ...scenario, ...incoming };
    if (incoming.reset) { resetDocuments(); createdCustomers.clear(); processCancellations.clear(); processReferences.clear(); requests.length = 0; }
    return json(response, 200, { scenario, saveCount });
  }
  requests.push({ method: request.method, path: url.pathname, search: url.search, synthetic: true });
  if (url.pathname === "/api/users/csrf") return json(response, 200, { token: "qa-synthetic-csrf" });
  if (url.pathname === "/api/users/login") { scenario.authenticated = true; return json(response, 200, session()); }
  if (url.pathname === "/api/users/logout") { scenario.authenticated = false; return json(response, 200, {}); }
  if (url.pathname === "/api/users/session") return json(response, scenario.authenticated ? 200 : 401, scenario.authenticated ? session() : { title: "SessionRequired", status: 401 });
  if (url.pathname.startsWith("/api/accounting/")) {
    const endpoint = url.pathname.slice("/api/accounting/".length);
    const detailRoute = endpoint.startsWith("journal-entries/");
    const codes = { "account-configurations": 18, accounts: 600, catalog: 600, "entry-types": 601, "entry-type-catalog": 601,
      periods: 602, "journal-entries": 676, "journal-history": 676, "fiscal-closes": 631,
      "reports/catalog": 651, "reports/journal": 654 };
    const code = detailRoute ? 676 : codes[endpoint];
    if (request.method !== "GET") return json(response, 405, { status: 405, detail: "QA contable exclusivamente de consulta." });
    if (!scenario.authenticated) return json(response, 401, { status: 401, title: "SessionRequired" });
    if (!session().permissions.some((permission) => permission.code === code && permission.consult
      && (!endpoint.startsWith("reports/") || permission.print)))
      return json(response, 403, { status: 403, title: "CapabilityDenied" });
    if (scenario.delayMs) await new Promise((resolve) => setTimeout(resolve, Math.min(scenario.delayMs, 10000)));
    if (scenario.failAccountingReads) return json(response, 503, { status: 503, title: "QA.AccountingReadFailure", detail: "Fallo contable sintético QA." });
    const accounts = [
      { code: "110101000001", description: "EFECTIVO SINTÉTICO QA", parentCode: "1101", type: scenario.invalidAccountingResponse ? "no-numérico" : 2, nature: 1, group: 1, level: 4, initialDebits: "10.25", initialCredits: 0, rawStatus: 0, createdAt: "2026-01-01T00:00:00" },
      { code: "410101000001", description: "INGRESOS SINTÉTICOS QA", parentCode: "4101", type: 2, nature: 2, group: 4, level: 4, initialDebits: 0, initialCredits: "10.25", rawStatus: 0, createdAt: "2026-01-01T00:00:00" },
    ];
    const header = (index) => ({
      number: "JQA" + String(index + 1).padStart(7, "0"), date: `2026-10-${String(index + 1).padStart(2, "0")}T12:00:00`,
      reference: index === 0 ? "REFERENCIASINTETICAQA".repeat(4) : "QA",
      type: "DG", concept: index === 0 ? "ASIENTOSINSQLEVIDENCIASINTETICA".repeat(4) : "Entrada sintética QA",
      debits: "1234567.89", credits: "1234567.89", rawCancellationStatus: index === 1 ? 1 : 0, rawPostingStatus: 0,
    });
    const document = (h) => ({
      header: h, concept2: "Concepto adicional sintético", concept3: null, ncf: "", userId: 9001,
      createdAt: "2026-10-01T13:00:00", cancelledAt: "1900-01-01T00:00:00", cancelledBy: 0, cancellationReason: "",
      typeDescription: "DIARIO GENERAL QA",
      lines: [{ id: 1, order: 1, accountCode: "110101000001", accountDescription: null, debit: "1234566.89", credit: 0 },
        { id: 2, order: 2, accountCode: "410101000001", accountDescription: "INGRESOS SINTÉTICOS QA", debit: 0, credit: "1234567.89" }],
      detailDebits: "1234566.89", detailCredits: "1234567.89",
      warnings: ["Los totales guardados no coinciden con la suma de las líneas. Se muestran ambos valores sin modificarlos.",
        "Algunas cuentas están ausentes o repetidas en el catálogo; se conservan sus líneas."],
    });
    const pageOf = (items) => {
      const page = Number(url.searchParams.get("page") ?? 1), pageSize = Number(url.searchParams.get("pageSize") ?? 25);
      return { items: items.slice((page - 1) * pageSize, page * pageSize), page, pageSize,
        totalItems: items.length, totalPages: Math.ceil(items.length / pageSize) };
    };
    if (endpoint === "catalog" || endpoint === "reports/catalog") return json(response, 200, scenario.emptyAccounting ? [] : accounts.filter((account) => !url.searchParams.get("search") || (account.code + account.description).includes(url.searchParams.get("search"))));
    if (endpoint === "account-configurations") return json(response, 200, scenario.emptyAccounting ? [] : [
      { code: 2, description: "MERCANCÍA SINTÉTICA QA", inventoryAccountCode: "001101", inventoryAccountDescription: "INVENTARIO SINTÉTICO QA", costAccountCode: "005101", costAccountDescription: "COSTO SINTÉTICO QA", rawStatus: 0, warnings: [] },
      { code: 3, description: "CONFIGURACIÓN SIN MAESTRO QA", inventoryAccountCode: "009999", inventoryAccountDescription: null, costAccountCode: "", costAccountDescription: null, rawStatus: 0, warnings: ["La cuenta de inventario no tiene una descripción inequívoca en el catálogo."] },
      ...(url.searchParams.get("includeInactive") === "true" ? [{ code: 4, description: "CONFIGURACIÓN INACTIVA QA", inventoryAccountCode: "", inventoryAccountDescription: null, costAccountCode: "005101", costAccountDescription: "COSTO SINTÉTICO QA", rawStatus: 1, warnings: [] }] : []),
    ]);
    if (endpoint === "accounts") return json(response, 200, scenario.emptyAccounting ? [] : accounts.map((account) => ({ codigo: account.code, descripcion: account.description, tipo: account.type, naturaleza: account.nature, grupo: account.group, nivel: account.level })));
    if (endpoint === "entry-type-catalog") return json(response, 200, scenario.emptyAccounting ? [] : [{ code: "DG", description: "DIARIO GENERAL QA", rawStatus: 0, lastSequence: 123, version: null, displayOrder: null }]);
    if (endpoint === "entry-types") return json(response, 200, scenario.emptyAccounting ? [] : [{ codigo: "DG", descripcion: "DIARIO GENERAL QA" }]);
    if (endpoint === "periods") return json(response, 200, scenario.emptyAccounting ? [] : [
      { anio: 2026, mes: 9, descripcion: "SEPTIEMBRE QA", fechaInicio: "2026-09-01T00:00:00", fechaFin: "2026-09-30T00:00:00", estado: 1 },
      { anio: 2026, mes: 10, descripcion: "OCTUBRE QA", fechaInicio: "2026-10-01T00:00:00", fechaFin: "2026-10-31T00:00:00", estado: 0 },
    ]);
    const headers = scenario.emptyAccounting ? [] : Array.from({ length: 26 }, (_, index) => header(index)).filter((h) =>
      (!url.searchParams.get("number") || h.number.includes(url.searchParams.get("number")))
      && (!url.searchParams.get("reference") || h.reference.includes(url.searchParams.get("reference")))
      && (!url.searchParams.get("type") || h.type === url.searchParams.get("type"))
      && (!url.searchParams.get("from") || h.date.slice(0, 10) >= url.searchParams.get("from"))
      && (!url.searchParams.get("to") || h.date.slice(0, 10) <= url.searchParams.get("to"))
      && (!url.searchParams.get("status") || url.searchParams.get("status") === "all"
        || h.rawCancellationStatus === (url.searchParams.get("status") === "active" ? 0 : 1)));
    if (endpoint === "journal-history") return json(response, 200, pageOf(headers));
    if (detailRoute) {
      if (scenario.accountingDetailStatus && scenario.accountingDetailStatus !== 200)
        return json(response, scenario.accountingDetailStatus, { status: scenario.accountingDetailStatus, title: "Accounting.AmbiguousIdentity", detail: "Conflicto sintético." });
      const h = headers.find((item) => item.number === decodeURIComponent(endpoint.split("/")[1]));
      return h ? json(response, 200, document(h)) : json(response, 404, { status: 404, title: "Accounting.NotFound" });
    }
    if (endpoint === "fiscal-closes") return json(response, 200, pageOf(scenario.emptyAccounting ? [] : [{
      id: 1, year: 2025, userId: 9001, entryNumber: "CIQA000001", startDate: "2025-01-01T00:00:00",
      endDate: "2025-12-31T00:00:00", totalDebits: "100.00", totalCredits: "137.45", finalBalance: "-37.45",
      closingAccount: "330101", createdAt: "2026-01-02T12:00:00", observations: "CIERRE SINTÉTICO GUARDADO QA",
      rawStatus: 0, cancelledAt: "1900-01-01T00:00:00", cancelledBy: 0, cancellationReason: "",
    }].filter((close) => !url.searchParams.get("year") || close.year === Number(url.searchParams.get("year")))));
    if (endpoint === "reports/journal") {
      if (scenario.accountingReportTooLarge) return json(response, 400, { status: 400, title: "Accounting.ReportTooLarge", detail: "El reporte admite hasta 50 asientos." });
      return json(response, 200, { generatedAt: new Date().toISOString(), from: url.searchParams.get("from"), to: url.searchParams.get("to"),
        documents: headers.slice(0, 2).map(document), totalDebits: "1234566.89", totalCredits: "1234567.89" });
    }
    if (endpoint === "journal-entries") return json(response, 200, headers.slice(0, 1).map((h) => ({
      entry: { numero: h.number, fecha: h.date, referencia: h.reference, concepto: h.concept, debitos: h.debits, creditos: h.credits, estado: h.rawCancellationStatus },
      lines: [{ cuenta: "110101000001", debito: "1234567.89", credito: 0, orden: 1 }, { cuenta: "410101000001", debito: 0, credito: "1234567.89", orden: 2 }],
    })));
    return json(response, 501, { status: 501, title: "QA.UnmockedAccountingRoute" });
  }
  const processDefinition = processDefinitions.find((definition) => url.pathname === definition.path || url.pathname.startsWith(`${definition.path}/`));
  if (processDefinition) {
    if (!scenario.authenticated) return json(response, 401, { title: "SessionRequired", status: 401 });
    if (!session().permissions.some((permission) => permission.code === processDefinition.code && permission.consult)) return json(response, 403, { title: "CapabilityDenied", status: 403 });
    if (scenario.delayMs) await new Promise((resolve) => setTimeout(resolve, Math.min(scenario.delayMs, 10000)));
    if (scenario.failProcessReads) return json(response, 503, { title: "QA.ReadFailure", status: 503, detail: "No se pudo cargar la consulta. Reintenta." });
    const actionMatch = url.pathname.match(/\/([^/]+)\/(review-state|cancel|reference-review|reference)$/);
    const number = decodeURIComponent(actionMatch ? actionMatch[1] : url.pathname.slice(processDefinition.path.length + 1));
    const fixtures = Array.from({ length: 23 }, (_, index) => processFixture(processDefinition, index));
    if (actionMatch && processDefinition.code === 15) {
      const fixture = fixtures.find((item) => item.header.number === number);
      if (!fixture) return json(response, 404, { status: 404, detail: "Documento inexistente." });
      const review = { number, reference: fixture.header.reference, fingerprint: (processReferences.has(number) ? "d" : "c").repeat(64), canEdit: fixture.header.rawStatus === 0, reason: fixture.header.rawStatus === 0 ? null : "El inventario ya no permite editar la referencia." };
      if (actionMatch[2] === "reference-review" && request.method === "GET") return json(response, 200, review);
      if (actionMatch[2] !== "reference" || request.method !== "PUT") return json(response, 405, { status: 405 });
      if (!session().permissions.some((permission) => permission.code === 15 && permission.modify && permission.consult))
        return json(response, 403, { status: 403, detail: "Sin permiso para modificar." });
      let body = ""; for await (const part of request) body += part;
      const command = JSON.parse(body || "{}");
      if (scenario.failReferenceSave || !review.canEdit || command.expectedFingerprint !== review.fingerprint)
        return json(response, 409, { status: 409, detail: "El inventario cambió. Revisa su estado actualizado." });
      if (typeof command.reference !== "string" || command.reference.length > 50)
        return json(response, 400, { status: 400, detail: "Referencia inválida." });
      processReferences.set(number, command.reference);
      return json(response, 200, { ...review, reference: command.reference, fingerprint: "d".repeat(64) });
    }
    if (actionMatch && [12, 101].includes(processDefinition.code)) {
      const fixture = fixtures.find((item) => item.header.number === number);
      if (!fixture) return json(response, 404, { status: 404, detail: "No se encontró el documento." });
      const review = cancellationReview(processDefinition, fixture);
      if (actionMatch[2] === "review-state" && request.method === "GET") return json(response, 200, review);
      if (actionMatch[2] !== "cancel" || request.method !== "POST") return json(response, 405, { status: 405 });
      if (!session().permissions.some((permission) => permission.code === processDefinition.code && permission.cancel && permission.consult))
        return json(response, 403, { status: 403, detail: "No tiene permiso para anular." });
      let body = ""; for await (const part of request) body += part;
      const command = JSON.parse(body || "{}");
      if (scenario.failProcessCancel || !review.canCancel || command.expectedFingerprint !== review.fingerprint || command.expectedBranchId !== review.branchId)
        return json(response, 409, { status: 409, detail: "El documento cambió. Revisa su estado actualizado." });
      if (!command.reason?.trim() || command.reason.trim().length > 100 || !/^\d{4}-\d{2}-\d{2}$/.test(command.date ?? ""))
        return json(response, 400, { status: 400, detail: "Revise fecha y motivo." });
      processCancellations.set(`${processDefinition.path}/${number}`, { date: command.date, reason: command.reason.trim() });
      fixture.header.rawStatus = 1;
      return json(response, 200, { number, date: command.date, reason: command.reason.trim(), rawStatus: 1, reviewState: cancellationReview(processDefinition, fixture) });
    }
    if (request.method !== "GET") return json(response, 405, { title: "QA.ReadOnly", status: 405, detail: "Esta consulta no admite esta operación." });
    if (number) {
      if (scenario.processDetailStatus !== 200) return json(response, scenario.processDetailStatus, {
        title: scenario.processDetailStatus === 409 ? "OperationalDocuments.AmbiguousNumber" : "OperationalDocuments.NotFound",
        status: scenario.processDetailStatus,
        detail: scenario.processDetailStatus === 409 ? "El número identifica varios documentos. No se puede mostrar un detalle inequívoco." : "No se encontró el documento.",
      });
      const fixture = fixtures.find((item) => item.header.number === number);
      return fixture ? json(response, 200, fixture) : json(response, 404, { title: "OperationalDocuments.NotFound", status: 404, detail: "No se encontró el documento." });
    }
    const search = (url.searchParams.get("search") ?? "").toLowerCase();
    const from = url.searchParams.get("from");
    const to = url.searchParams.get("to");
    const rawStatus = url.searchParams.get("rawStatus");
    const page = Number(url.searchParams.get("page") ?? 1);
    const pageSize = Number(url.searchParams.get("pageSize") ?? 20);
    const items = scenario.emptyProcesses ? [] : fixtures.map((item) => item.header).filter((item) =>
      (!search || `${item.number} ${item.reference} ${item.partyName}`.toLowerCase().includes(search)) &&
      (!from || item.date.slice(0, 10) >= from) && (!to || item.date.slice(0, 10) <= to) &&
      (rawStatus === null || rawStatus === "" || item.rawStatus === Number(rawStatus)));
    return json(response, 200, {
      items: items.slice((page - 1) * pageSize, page * pageSize), page, pageSize,
      totalItems: items.length, totalPages: Math.ceil(items.length / pageSize),
    });
  }
  if (url.pathname === "/api/customers/catalogs") return json(response, 200, catalogs);
  if (url.pathname === "/api/customers/obtener-customers") return json(response, 200, paged([customer, ...createdCustomers.values()], url));
  if (url.pathname.startsWith("/api/customers/get-customer/")) return json(response, 200, createdCustomers.get(Number(url.pathname.split("/").at(-1))) ?? customer);
  if (url.pathname === "/api/customers/insert-customer" && request.method === "POST") {
    let body = ""; for await (const part of request) body += part;
    const input = JSON.parse(body || "{}");
    const created = { ...customer, ...input, codcli: 9010 + createdCustomers.size };
    createdCustomers.set(created.codcli, created);
    return json(response, 200, created);
  }
  if (url.pathname === "/api/customers/lookup-rnc") return json(response, 200, { rncNormalizado: "", clienteExistente: null, clientesEncontrados: [], dgii: null });
  if (url.pathname === "/api/inventario/obtener-items") return json(response, 200, paged(scenario.emptyProducts ? [] : products, url));
  if (url.pathname.startsWith("/api/inventario/obtener-item/")) return json(response, 200, products.find((product) => String(product.codPro) === url.pathname.split("/").at(-1)) ?? products[0]);
  const match = url.pathname.match(/^\/api\/(sales-orders|quotes)(?:\/(.*))?$/);
  if (match) {
    const [, kind, rest = ""] = match;
    if (rest === "customers") return json(response, 200, paged([
      lookupCustomer,
      ...[...createdCustomers.values()].map((created) => ({
        ...lookupCustomer, code: created.codcli, name: created.nomcli,
        conditionId: created.codcon, address: created.dircli, phone: created.telcli,
        email: created.emacli, taxId: created.rnccli, taxExempt: created.noitbi === 1,
      })),
    ], url));
    if (rest === "next-number") return json(response, 200, { number: kind === "sales-orders" ? "GQA000010" : "EQA000010" });
    if (rest === "formats") return json(response, 200, formats);
    if (request.method === "GET" && !rest) return json(response, 200, paged([...documents].filter(([key]) => key.startsWith(`${kind}/`)).map(([, value]) => value), url));
    const number = rest.split("/")[0];
    const existing = documents.get(`${kind}/${number}`);
    if (request.method === "GET" && existing) return json(response, 200, existing);
    if (["POST", "PUT"].includes(request.method)) {
      let body = ""; for await (const part of request) body += part;
      const input = JSON.parse(body || "{}");
      if (scenario.delayMs) await new Promise((resolve) => setTimeout(resolve, Math.min(scenario.delayMs, 10000)));
      if (scenario.failSave) return json(response, 503, { title: "QA.SaveFailure", status: 503, detail: "Fallo sintetico QA. Datos conservados para reintentar." });
      if (existing && !existing.isEditable) return json(response, 409, { title: "QA.NotEditable", status: 409, detail: "Documento sintetico ya procesado o anulado." });
      if (rest.endsWith("/cancel") && existing) {
        const canceled = { ...existing, status: kind === "sales-orders" ? "Anulado" : "Anulada", isEditable: false };
        documents.set(`${kind}/${number}`, canceled);
        return json(response, 200, canceled);
      }
      const result = makeDocument(kind, input, number || (kind === "sales-orders" ? `GQA${String(++saveCount).padStart(6, "0")}` : `EQA${String(++saveCount).padStart(6, "0")}`));
      documents.set(`${kind}/${result.number}`, result);
      return json(response, 200, result);
    }
  }
  // Closed fallback: unexpected requests are visible failures, never sent upstream.
  return json(response, 501, { title: "QA.UnmockedRoute", status: 501, detail: `No synthetic fixture for ${request.method} ${url.pathname}` });
});
await new Promise((resolve, reject) => { mock.once("error", reject); mock.listen(5198, "127.0.0.1", resolve); });
const { createServer } = await import(pathToFileURL(path.join(webRoot, "node_modules/vite/dist/node/index.js")));
const server = await createServer({
  root: webRoot, configFile: path.join(webRoot, "vite.config.ts"), mode: "qa",
  server: {
    host: "127.0.0.1", port: 5199, strictPort: true,
    headers: { "Content-Security-Policy": `connect-src 'self' http://127.0.0.1:5199 ws://127.0.0.1:5199; form-action 'self'; object-src 'none'` },
    proxy: Object.fromEntries(["/api", "/employees", "/health", "/__qa"].map((prefix) => [prefix, { target: mockOrigin, changeOrigin: false }])),
  },
});
await server.listen();
console.log(`QA synthetic UI ${uiOrigin}; mock ${mockOrigin}; NO UPSTREAM, NO SQL.`);
async function close() { await server.close(); mock.close(); }
process.once("SIGINT", () => { void close(); });
process.once("SIGTERM", () => { void close(); });
