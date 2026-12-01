import { useEffect, useRef, useState, type ReactNode } from "react";
import { FiAlertTriangle, FiPlus, FiTrash2, FiXCircle } from "react-icons/fi";
import { getSuplidores } from "@/api/Suplidores";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { ErrorApi } from "@/lib/http";
import {
  buscarCuentasContables,
  obtenerContexto,
  type AsientoContable,
  type CxpContexto,
  type LineaContable,
} from "../cxpBancosApi";
import { dinero, errorAsiento, totalesAsiento } from "../cxpBancosRules";

let contextoCache: Promise<CxpContexto> | null = null;

/** Catálogos de los procesos (sucursales, monedas, gastos, cuentas bancarias…) con caché por sesión de página. */
export function useCxpContexto() {
  const [contexto, setContexto] = useState<CxpContexto | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    let vigente = true;
    contextoCache ??= obtenerContexto();
    contextoCache
      .then((valor) => vigente && setContexto(valor))
      .catch((causa: unknown) => {
        contextoCache = null;
        if (vigente) setError(mensajeError(causa, "No se pudieron cargar los catálogos."));
      });
    return () => {
      vigente = false;
    };
  }, []);
  return { contexto, error };
}

export function mensajeError(causa: unknown, alterno: string): string {
  if (causa instanceof ErrorApi) return causa.problem?.detail ?? causa.problem?.title ?? causa.message ?? alterno;
  return causa instanceof Error && causa.message ? causa.message : alterno;
}

export const opciones = (items: { codigo: string | number; descripcion: string }[]): SearchableSelectOption[] =>
  items.map((item) => ({ value: String(item.codigo), text: `${item.codigo} · ${item.descripcion}` }));

export function Campo({ label, children, className = "" }: { label: string; children: ReactNode; className?: string }) {
  return (
    <label className={`field ${className}`}>
      <span className="field-label">{label}</span>
      {children}
    </label>
  );
}

export function Aviso({ tono = "error", children }: { tono?: "error" | "ok" | "info"; children: ReactNode }) {
  const clases = {
    error: "border-destructive/30 bg-destructive/5 text-destructive",
    ok: "border-emerald-300 bg-emerald-50 text-emerald-800",
    info: "border-border bg-muted/40 text-muted-foreground",
  }[tono];
  return (
    <p role={tono === "error" ? "alert" : "status"} className={`rounded-xl border px-3 py-2 text-sm ${clases}`}>
      {children}
    </p>
  );
}

export function SuplidorSelect({
  value,
  nombre,
  onChange,
  disabled,
}: {
  value: number;
  nombre: string;
  onChange: (codigo: number, nombre: string) => void;
  disabled?: boolean;
}) {
  const nombres = useRef(new Map<string, string>());
  return (
    <SearchableSelect
      label="Suplidor"
      value={value > 0 ? String(value) : ""}
      options={value > 0 ? [{ value: String(value), text: `${value} · ${nombre || "Suplidor"}` }] : []}
      placeholder="Buscar suplidor por código o nombre…"
      disabled={disabled}
      searchOptions={async (search, signal) => {
        const result = await getSuplidores(search, true, 1, 20, signal);
        result.items.forEach((s) => nombres.current.set(String(s.codSup), s.nomSup.trim()));
        return result.items.map((s) => ({ value: String(s.codSup), text: `${s.codSup} · ${s.nomSup}` }));
      }}
      onChange={(valor) => {
        const texto = valor ? String(valor) : "";
        onChange(Number(texto) || 0, nombres.current.get(texto) ?? "");
      }}
      sheet={{ title: "Seleccionar suplidor", searchPlaceholder: "Código o nombre del suplidor" }}
    />
  );
}

/** Editor de la codificación contable (pa_con_registros). Opcional: sin asiento el legacy no genera entrada. */
export function AsientoEditor({
  value,
  onChange,
  importe,
  tiposEntrada,
  sugerencia,
}: {
  value: AsientoContable | null;
  onChange: (asiento: AsientoContable | null) => void;
  importe: number;
  tiposEntrada: { codigo: string; descripcion: string }[];
  sugerencia?: () => AsientoContable;
}) {
  const activo = value !== null;
  const lineas = value?.lineas ?? [];
  const totales = totalesAsiento(lineas);
  const error = errorAsiento(value, importe);
  const actualizar = (indice: number, cambio: Partial<LineaContable>) =>
    value && onChange({ ...value, lineas: lineas.map((linea, i) => (i === indice ? { ...linea, ...cambio } : linea)) });

  return (
    <section className="form-section" aria-label="Codificación contable">
      <header className="form-section-header justify-between">
        <div>
          <h3 className="form-section-title">Codificación contable</h3>
          <p className="form-section-hint">Opcional. Si se incluye debe cuadrar con el importe ({dinero.format(importe)}).</p>
        </div>
        <label className="flex min-h-11 items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={activo}
            onChange={(event) => onChange(event.target.checked ? (sugerencia?.() ?? { tipoEntrada: "", lineas: [{ cuenta: "", debito: 0, credito: 0 }, { cuenta: "", debito: 0, credito: 0 }] }) : null)}
          />
          Generar asiento
        </label>
      </header>
      {activo && value && (
        <div className="grid gap-3">
          <div className="max-w-sm">
            <SearchableSelect
              label="Tipo de entrada"
              value={value.tipoEntrada}
              placeholder="Seleccione el tipo de entrada"
              options={tiposEntrada.map((t) => ({ value: t.codigo, text: `${t.codigo} · ${t.descripcion}` }))}
              onChange={(tipo) => onChange({ ...value, tipoEntrada: String(tipo) })}
            />
          </div>
          <div className="overflow-x-auto">
            <table className="w-full min-w-[34rem] text-sm">
              <thead>
                <tr className="text-left text-xs text-muted-foreground">
                  <th className="p-2">Cuenta</th>
                  <th className="p-2 text-right">Débito</th>
                  <th className="p-2 text-right">Crédito</th>
                  <th className="p-2"><span className="sr-only">Acciones</span></th>
                </tr>
              </thead>
              <tbody>
                {lineas.map((linea, indice) => (
                  <tr key={indice} className="border-t border-border align-top">
                    <td className="p-2">
                      <SearchableSelect
                        label={`Cuenta línea ${indice + 1}`}
                        value={linea.cuenta}
                        placeholder="Buscar cuenta contable"
                        options={linea.cuenta ? [{ value: linea.cuenta, text: linea.cuenta }] : []}
                        searchOptions={async (search, signal) =>
                          (await buscarCuentasContables(search, signal)).map((c) => ({ value: c.codigo, text: `${c.codigo} · ${c.descripcion}` }))}
                        onChange={(cuenta) => actualizar(indice, { cuenta: String(cuenta) })}
                      />
                    </td>
                    <td className="p-2">
                      <input aria-label={`Débito línea ${indice + 1}`} type="number" min="0" step="0.01" inputMode="decimal" className="w-full text-right"
                        value={linea.debito || ""} onChange={(e) => actualizar(indice, { debito: Number(e.target.value) || 0 })} />
                    </td>
                    <td className="p-2">
                      <input aria-label={`Crédito línea ${indice + 1}`} type="number" min="0" step="0.01" inputMode="decimal" className="w-full text-right"
                        value={linea.credito || ""} onChange={(e) => actualizar(indice, { credito: Number(e.target.value) || 0 })} />
                    </td>
                    <td className="p-2">
                      <button type="button" className="btn-icon" aria-label={`Quitar línea ${indice + 1}`}
                        onClick={() => onChange({ ...value, lineas: lineas.filter((_, i) => i !== indice) })}>
                        <FiTrash2 aria-hidden="true" />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr className="border-t border-border font-semibold">
                  <td className="p-2">Totales</td>
                  <td className="p-2 text-right tabular-nums">{dinero.format(totales.debitos)}</td>
                  <td className="p-2 text-right tabular-nums">{dinero.format(totales.creditos)}</td>
                  <td />
                </tr>
              </tfoot>
            </table>
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="button" className="btn btn-secondary btn-sm" onClick={() => onChange({ ...value, lineas: [...lineas, { cuenta: "", debito: 0, credito: 0 }] })}>
              <FiPlus aria-hidden="true" /> Agregar línea
            </button>
            {sugerencia && (
              <button type="button" className="btn btn-secondary btn-sm" onClick={() => onChange(sugerencia())}>
                Sugerir asiento
              </button>
            )}
          </div>
          {error && <Aviso>{error}</Aviso>}
        </div>
      )}
    </section>
  );
}

/** Confirmación de cancelación con motivo obligatorio (nulo = 1 en el legacy). */
export function CancelarDialog({
  titulo,
  documento,
  advertencia,
  onConfirm,
  onClose,
}: {
  titulo: string;
  documento: string;
  advertencia?: string;
  onConfirm: (motivo: string) => Promise<void>;
  onClose: () => void;
}) {
  const [motivo, setMotivo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const confirmar = async () => {
    if (!motivo.trim()) {
      setError("Indique el motivo de la cancelación.");
      return;
    }
    setEnviando(true);
    setError(null);
    try {
      await onConfirm(motivo.trim());
      onClose();
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo cancelar el documento."));
    } finally {
      setEnviando(false);
    }
  };
  return (
    <AppDialog
      open
      size="sm"
      tone="danger"
      icon={<FiXCircle />}
      title={titulo}
      description={`Documento ${documento}`}
      onClose={onClose}
      closeDisabled={enviando}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={enviando}>Volver</button>
          <button type="button" className="btn btn-danger" onClick={() => void confirmar()} disabled={enviando}>
            {enviando ? "Cancelando…" : "Confirmar cancelación"}
          </button>
        </>
      }
    >
      <div className="grid gap-3">
        {advertencia && (
          <p className="flex gap-2 text-sm text-muted-foreground"><FiAlertTriangle className="mt-0.5 shrink-0" aria-hidden="true" />{advertencia}</p>
        )}
        <Campo label="Motivo">
          <textarea rows={3} maxLength={100} value={motivo} onChange={(e) => setMotivo(e.target.value)} placeholder="Motivo de la cancelación" />
        </Campo>
        {error && <Aviso>{error}</Aviso>}
      </div>
    </AppDialog>
  );
}
