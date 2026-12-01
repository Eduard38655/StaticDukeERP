import { useEffect, useMemo, useState } from "react";
import { FiFileText, FiSave } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import {
  crearRegistro,
  modificarRegistro,
  obtenerRegistro,
  obtenerSuplidor,
  type AsientoContable,
  type DocumentoGuardado,
  type MontosFiscales,
  type RegistroFacturaInput,
  type SuplidorResumen,
} from "../cxpBancosApi";
import { dinero, errorAsiento, hoyIso, montosVacios, ncfValido, sugerirAsientoRegistro, totalesRegistro } from "../cxpBancosRules";
import { AsientoEditor, Aviso, Campo, SuplidorSelect, mensajeError, opciones, useCxpContexto } from "./Comunes";

type Formulario = Omit<RegistroFacturaInput, "asiento">;

const nuevo = (): Formulario => ({
  fecha: hoyIso(), vencimiento: hoyIso(), referencia: "", suplidor: 0, tipoGasto: 0, concepto: 1, ncf: "", tipoNcf: "",
  ncfInformal: false, ncfPagoExterior: false, sucursal: 1, moneda: 1, tasa: 1, retencionIsr: 0, retencionItbis: 0,
  tipoRetencion: 0, itbisAlCosto: false, itbisProporcionalidad: false, servicios: montosVacios(), bienes: montosVacios(),
  nota1: "", nota2: "", nota3: "", compras: [],
});

const campos606: { clave: keyof MontosFiscales; titulo: string }[] = [
  { clave: "gravado", titulo: "Gravado" }, { clave: "exento", titulo: "Exento" }, { clave: "isc", titulo: "ISC" },
  { clave: "otros", titulo: "Otros" }, { clave: "propina", titulo: "Propina" }, { clave: "itbis", titulo: "ITBIS" },
];

/** Proceso 68: registro de facturas de suplidor (pa_cxp_registros_facturas). */
export default function RegistroFacturaDialog({
  numero,
  onClose,
  onSaved,
}: {
  numero?: string;
  onClose: () => void;
  onSaved: (documento: DocumentoGuardado) => void;
}) {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [form, setForm] = useState<Formulario>(nuevo);
  const [nombreSuplidor, setNombreSuplidor] = useState("");
  const [suplidor, setSuplidor] = useState<SuplidorResumen | null>(null);
  const [asiento, setAsiento] = useState<AsientoContable | null>(null);
  const [cargando, setCargando] = useState(Boolean(numero));
  const [aplicado, setAplicado] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!numero) return;
    const controller = new AbortController();
    obtenerRegistro(numero, controller.signal)
      .then((registro) => {
        setForm({
          fecha: registro.fecha.slice(0, 10), vencimiento: (registro.vencimiento ?? registro.fecha).slice(0, 10), referencia: registro.referencia,
          suplidor: registro.suplidor, tipoGasto: registro.tipoGasto, concepto: registro.concepto, ncf: registro.ncf, tipoNcf: registro.ncfInformal ? "11" : "",
          ncfInformal: registro.ncfInformal, ncfPagoExterior: false, sucursal: registro.sucursal, moneda: registro.moneda, tasa: registro.tasa,
          retencionIsr: registro.retencionIsr, retencionItbis: registro.retencionItbis, tipoRetencion: registro.tipoRetencion,
          itbisAlCosto: registro.itbisAlCosto, itbisProporcionalidad: registro.itbisProporcionalidad, servicios: registro.servicios,
          bienes: registro.bienes, nota1: registro.nota1, nota2: registro.nota2, nota3: registro.nota3, compras: [],
        });
        setNombreSuplidor(registro.nombreSuplidor);
        setAplicado(registro.tieneAplicaciones);
        if (registro.nulo !== 0) setError("El registro está cancelado; no puede modificarse.");
      })
      .catch((causa: unknown) => !controller.signal.aborted && setError(mensajeError(causa, "No se pudo cargar el registro.")))
      .finally(() => !controller.signal.aborted && setCargando(false));
    return () => controller.abort();
  }, [numero]);

  useEffect(() => {
    if (form.suplidor <= 0) {
      setSuplidor(null);
      return;
    }
    const controller = new AbortController();
    obtenerSuplidor(form.suplidor, form.moneda, controller.signal)
      .then((resumen) => {
        setSuplidor(resumen);
        setNombreSuplidor(resumen.nombre);
        setForm((actual) => (actual.tipoGasto > 0 || resumen.gasto <= 0 ? actual : { ...actual, tipoGasto: resumen.gasto }));
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [form.suplidor, form.moneda]);

  const totales = useMemo(() => totalesRegistro(form.servicios, form.bienes), [form.servicios, form.bienes]);
  const cambiar = <K extends keyof Formulario>(clave: K, valor: Formulario[K]) => setForm((actual) => ({ ...actual, [clave]: valor }));
  const cambiarMonto = (grupo: "servicios" | "bienes", clave: keyof MontosFiscales, valor: number) =>
    setForm((actual) => ({ ...actual, [grupo]: { ...actual[grupo], [clave]: valor } }));

  const validar = (): string | null => {
    if (form.suplidor <= 0) return "Seleccione el suplidor.";
    if (form.tipoGasto <= 0) return "Seleccione el tipo de gasto.";
    if (!form.ncfInformal && !form.ncfPagoExterior && !ncfValido(form.ncf)) return "El NCF debe tener el formato B + 10 dígitos o E + 12 dígitos.";
    if ((form.ncfInformal || form.ncfPagoExterior) && !/^\d{2}$/.test(form.tipoNcf)) return "Indique el tipo de comprobante (2 dígitos).";
    if (totales.total <= 0) return "Indique los importes de la factura.";
    if (form.vencimiento < form.fecha) return "El vencimiento no puede ser anterior a la fecha.";
    return errorAsiento(asiento, totales.total);
  };

  const guardar = async () => {
    const problema = validar();
    if (problema) {
      setError(problema);
      return;
    }
    setEnviando(true);
    setError(null);
    try {
      const datos: RegistroFacturaInput = { ...form, ncf: form.ncf.trim().toUpperCase(), asiento };
      const documento = numero ? await modificarRegistro(numero, datos) : await crearRegistro(datos);
      onSaved(documento);
      onClose();
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo guardar el registro."));
    } finally {
      setEnviando(false);
    }
  };

  const moneda = contexto?.monedas.find((m) => m.codigo === form.moneda);

  return (
    <AppDialog
      open
      size="xl"
      icon={<FiFileText />}
      title={numero ? `Modificar registro ${numero}` : "Nuevo registro de factura"}
      description={`${nombreSuplidor || "Sin suplidor"} · ${moneda?.abreviatura ?? ""} ${dinero.format(totales.total)}`}
      onClose={onClose}
      closeDisabled={enviando}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={enviando}>Cancelar</button>
          <button type="button" className="btn btn-primary" onClick={() => void guardar()} disabled={enviando || cargando || !contexto}>
            <FiSave aria-hidden="true" /> {enviando ? "Guardando…" : "Guardar"}
          </button>
        </>
      }
    >
      {cargando || (!contexto && !errorContexto) ? (
        <p role="status" className="py-10 text-center text-sm text-muted-foreground">Cargando…</p>
      ) : errorContexto ? (
        <Aviso>{errorContexto}</Aviso>
      ) : (
        <div className="grid gap-4">
          {aplicado && (
            <Aviso tono="info">Esta factura tiene pagos o notas aplicadas: el procedimiento legacy conserva suplidor, montos y balance; solo actualiza datos generales.</Aviso>
          )}
          <section className="form-section">
            <header className="form-section-header"><h3 className="form-section-title">Datos generales</h3></header>
            <div className="form-grid">
              <div className="span-2">
                <SuplidorSelect value={form.suplidor} nombre={nombreSuplidor} disabled={aplicado}
                  onChange={(codigo, nombre) => { cambiar("suplidor", codigo); setNombreSuplidor(nombre); }} />
              </div>
              <Campo label="Fecha"><input type="date" value={form.fecha} onChange={(e) => cambiar("fecha", e.target.value)} /></Campo>
              <Campo label="Vencimiento"><input type="date" value={form.vencimiento} onChange={(e) => cambiar("vencimiento", e.target.value)} /></Campo>
              <Campo label="Referencia"><input maxLength={15} value={form.referencia} onChange={(e) => cambiar("referencia", e.target.value)} /></Campo>
              <div className="span-2">
                <SearchableSelect label="Tipo de gasto" value={form.tipoGasto ? String(form.tipoGasto) : ""} placeholder="Seleccione el tipo de gasto"
                  options={opciones(contexto!.gastos)} onChange={(v) => cambiar("tipoGasto", Number(v) || 0)} />
              </div>
              <div className="span-2">
                <SearchableSelect label="Concepto" value={form.concepto ? String(form.concepto) : ""} placeholder="Seleccione el concepto"
                  options={opciones(contexto!.conceptos)} onChange={(v) => cambiar("concepto", Number(v) || 0)} />
              </div>
              <div>
                <SearchableSelect label="Sucursal" value={String(form.sucursal)} placeholder="Sucursal" options={opciones(contexto!.sucursales)}
                  onChange={(v) => cambiar("sucursal", Number(v) || 0)} />
              </div>
              <div>
                <SearchableSelect label="Moneda" value={String(form.moneda)} placeholder="Moneda" disabled={aplicado}
                  options={contexto!.monedas.map((m) => ({ value: String(m.codigo), text: `${m.abreviatura} · ${m.descripcion}` }))}
                  onChange={(v) => {
                    const elegida = contexto!.monedas.find((m) => String(m.codigo) === String(v));
                    setForm((actual) => ({ ...actual, moneda: Number(v) || 1, tasa: elegida?.tasa || actual.tasa }));
                  }} />
              </div>
              <Campo label="Tasa"><input type="number" min="0" step="0.01" inputMode="decimal" value={form.tasa} onChange={(e) => cambiar("tasa", Number(e.target.value) || 0)} /></Campo>
            </div>
          </section>

          <section className="form-section">
            <header className="form-section-header"><h3 className="form-section-title">Comprobante fiscal</h3></header>
            <div className="form-grid">
              <Campo label="NCF">
                <input maxLength={19} value={form.ncf} disabled={form.ncfInformal || form.ncfPagoExterior} placeholder="B0100000000"
                  onChange={(e) => cambiar("ncf", e.target.value.toUpperCase())} />
              </Campo>
              <label className="flex min-h-11 items-center gap-2 text-sm">
                <input type="checkbox" checked={form.ncfInformal} disabled={Boolean(numero)}
                  onChange={(e) => setForm((a) => ({ ...a, ncfInformal: e.target.checked, ncfPagoExterior: false, tipoNcf: e.target.checked ? "11" : "" }))} />
                Proveedor informal (genera NCF)
              </label>
              <label className="flex min-h-11 items-center gap-2 text-sm">
                <input type="checkbox" checked={form.ncfPagoExterior} disabled={Boolean(numero)}
                  onChange={(e) => setForm((a) => ({ ...a, ncfPagoExterior: e.target.checked, ncfInformal: false, tipoNcf: e.target.checked ? "17" : "" }))} />
                Pago al exterior (genera NCF)
              </label>
              {(form.ncfInformal || form.ncfPagoExterior) && (
                <Campo label="Tipo de comprobante"><input maxLength={2} inputMode="numeric" value={form.tipoNcf} onChange={(e) => cambiar("tipoNcf", e.target.value.replace(/\D/g, ""))} /></Campo>
              )}
            </div>
          </section>

          <div className="grid gap-4 lg:grid-cols-2">
            {(["servicios", "bienes"] as const).map((grupo) => (
              <section key={grupo} className="form-section">
                <header className="form-section-header"><h3 className="form-section-title">{grupo === "servicios" ? "Servicios" : "Bienes"}</h3></header>
                <div className="form-grid">
                  {campos606.map((campo) => (
                    <Campo key={campo.clave} label={campo.titulo}>
                      <input type="number" min="0" step="0.01" inputMode="decimal" disabled={aplicado} value={form[grupo][campo.clave] || ""}
                        onChange={(e) => cambiarMonto(grupo, campo.clave, Number(e.target.value) || 0)} />
                    </Campo>
                  ))}
                </div>
              </section>
            ))}
          </div>

          <section className="form-section">
            <header className="form-section-header"><h3 className="form-section-title">Totales y retenciones</h3></header>
            <div className="form-grid">
              <Campo label="Total"><input readOnly value={dinero.format(totales.total)} /></Campo>
              <Campo label="ITBIS"><input readOnly value={dinero.format(totales.itbis)} /></Campo>
              <Campo label="Exento"><input readOnly value={dinero.format(totales.exento)} /></Campo>
              <Campo label="Retención ISR"><input type="number" min="0" step="0.01" disabled={aplicado} value={form.retencionIsr || ""} onChange={(e) => cambiar("retencionIsr", Number(e.target.value) || 0)} /></Campo>
              <Campo label="Retención ITBIS"><input type="number" min="0" step="0.01" disabled={aplicado} value={form.retencionItbis || ""} onChange={(e) => cambiar("retencionItbis", Number(e.target.value) || 0)} /></Campo>
              <div className="span-2">
                <SearchableSelect label="Tipo de retención ISR" value={form.tipoRetencion ? String(form.tipoRetencion) : ""} placeholder="Sin retención"
                  options={opciones(contexto!.tiposRetencion)} onChange={(v) => cambiar("tipoRetencion", Number(v) || 0)} />
              </div>
              <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={form.itbisAlCosto} onChange={(e) => cambiar("itbisAlCosto", e.target.checked)} />ITBIS llevado al costo</label>
              <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={form.itbisProporcionalidad} onChange={(e) => cambiar("itbisProporcionalidad", e.target.checked)} />ITBIS sujeto a proporcionalidad</label>
            </div>
          </section>

          <section className="form-section">
            <header className="form-section-header"><h3 className="form-section-title">Notas</h3></header>
            <div className="form-grid">
              {(["nota1", "nota2", "nota3"] as const).map((nota, i) => (
                <Campo key={nota} label={`Nota ${i + 1}`} className="span-full">
                  <input maxLength={75} value={form[nota]} onChange={(e) => cambiar(nota, e.target.value)} />
                </Campo>
              ))}
            </div>
          </section>

          <AsientoEditor value={asiento} onChange={setAsiento} importe={totales.total} tiposEntrada={contexto!.tiposEntrada}
            sugerencia={suplidor ? () => sugerirAsientoRegistro(totales.total, totales.itbis, suplidor.cuentaGasto, suplidor.cuentaContable) : undefined} />

          {error && <Aviso>{error}</Aviso>}
        </div>
      )}
    </AppDialog>
  );
}
