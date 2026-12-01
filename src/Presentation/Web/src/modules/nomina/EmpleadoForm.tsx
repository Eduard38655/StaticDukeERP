import { useEffect, useState, type FormEvent } from "react";
import { sileo } from "sileo";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import type { EmpleadoDetalle } from "@/api/Empleados";
import { empleadoInicial, errorEmpleado } from "./empleadoFormLogic";
import { nominaApi, type Catalogo, type EmpleadoInput, type Horario } from "./nominaApi";
import { esCancelacion, mensajeError, tiposPago } from "./nominaLogic";
import { Aviso, Campo, Interruptor, Seccion, inputClass } from "./NominaUi";

export const EMPLEADO_FORM_ID = "empleado-form";

/** 500 Empleados: alta y modificación (POST/PUT /api/payroll/employees). Montar con `key` por empleado. */
export function EmpleadoForm({ codigo, empleado, soloLectura, onGuardando, onGuardado }: {
  codigo: number | null;
  empleado: EmpleadoDetalle | null;
  soloLectura: boolean;
  onGuardando: (guardando: boolean) => void;
  onGuardado: (codigo: number) => void;
}) {
  const [valores, setValores] = useState<EmpleadoInput>(() => empleadoInicial(empleado));
  const [departamentos, setDepartamentos] = useState<Catalogo[]>([]);
  const [tipos, setTipos] = useState<Catalogo[]>([]);
  const [horarios, setHorarios] = useState<Horario[]>([]);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const ignorar = (problema: unknown) => { if (!esCancelacion(problema)) setError(mensajeError(problema, "No se pudieron cargar los catálogos.")); };
    nominaApi.catalogo("departments", controller.signal).then(setDepartamentos).catch(ignorar);
    nominaApi.catalogo("payroll-types", controller.signal).then(setTipos).catch(ignorar);
    nominaApi.horarios(controller.signal).then(setHorarios).catch(ignorar);
    return () => controller.abort();
  }, []);

  const cambiar = <K extends keyof EmpleadoInput>(clave: K, valor: EmpleadoInput[K]) => setValores((actual) => ({ ...actual, [clave]: valor }));
  const texto = (clave: "nombre" | "direccion" | "telefono" | "celular" | "cedula" | "correo" | "cargo" | "referencia" | "cuentaBanco" | "motivoSalida", etiqueta: string, max: number, tipo = "text") => (
    <Campo etiqueta={etiqueta}><input className={inputClass} type={tipo} maxLength={max} disabled={soloLectura} value={valores[clave]} onChange={(event) => cambiar(clave, event.target.value)} /></Campo>
  );
  const bandera = (clave: "vendedor" | "mecanico" | "sinAfp" | "sinArs" | "sinIsr" | "excluirNomina" | "nulo", etiqueta: string) => (
    <Interruptor etiqueta={etiqueta} disabled={soloLectura} valor={valores[clave] === 1} onChange={(valor) => cambiar(clave, valor ? 1 : 0)} />
  );
  const opciones = (items: { codigo: number; descripcion: string; nulo: number }[], actual: number) =>
    items.filter((item) => item.nulo === 0 || item.codigo === actual).map((item) => ({ value: String(item.codigo), text: `${item.codigo} · ${item.descripcion}` }));

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (soloLectura || guardando) return;
    const problema = errorEmpleado(valores);
    if (problema) return setError(problema);
    setGuardando(true);
    onGuardando(true);
    setError(null);
    try {
      const respuesta = await nominaApi.guardarEmpleado(codigo, valores);
      sileo.success({ title: codigo ? "Empleado actualizado" : "Empleado creado", description: `Código ${respuesta.codigo}` });
      onGuardado(respuesta.codigo);
    } catch (problemaApi) {
      setError(mensajeError(problemaApi, "No se pudo guardar el empleado."));
    } finally {
      setGuardando(false);
      onGuardando(false);
    }
  };

  return (
    <form id={EMPLEADO_FORM_ID} className="space-y-4" onSubmit={guardar} noValidate>
      {error ? <Aviso tono="danger">{error}</Aviso> : null}
      <Seccion titulo="Datos personales">
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          <div className="sm:col-span-2">{texto("nombre", "Nombre completo", 100)}</div>
          {texto("cedula", "Cédula", 20)}
          <div className="sm:col-span-2">{texto("direccion", "Dirección", 100)}</div>
          {texto("telefono", "Teléfono", 50, "tel")}
          {texto("celular", "Celular", 20, "tel")}
          {texto("correo", "Correo", 200, "email")}
          <Campo etiqueta="Fecha de nacimiento"><input className={inputClass} type="date" disabled={soloLectura} value={valores.fechaNacimiento ?? ""} onChange={(event) => cambiar("fechaNacimiento", event.target.value || null)} /></Campo>
        </div>
      </Seccion>
      <Seccion titulo="Puesto y nómina" descripcion="El sueldo es mensual: la nómina quincenal paga la mitad. Cuota y balance de préstamos los mantiene el registro de préstamos.">
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {texto("cargo", "Cargo", 50)}
          <div className="space-y-1.5"><span className="text-sm font-medium">Departamento de nómina</span>
            <SearchableSelect label="Departamento de nómina" placeholder="Seleccionar" disabled={soloLectura} value={valores.codigoDepartamento ? String(valores.codigoDepartamento) : ""} options={opciones(departamentos, valores.codigoDepartamento)} onChange={(valor) => cambiar("codigoDepartamento", Number(valor) || 0)} />
          </div>
          <div className="space-y-1.5"><span className="text-sm font-medium">Horario</span>
            <SearchableSelect label="Horario" placeholder="Seleccionar" disabled={soloLectura} value={valores.codigoHorario ? String(valores.codigoHorario) : ""} options={opciones(horarios, valores.codigoHorario)} onChange={(valor) => cambiar("codigoHorario", Number(valor) || 0)} />
          </div>
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de nómina</span>
            <SearchableSelect label="Tipo de nómina" placeholder="Seleccionar" disabled={soloLectura} value={valores.tipoNomina ? String(valores.tipoNomina) : ""} options={opciones(tipos, valores.tipoNomina)} onChange={(valor) => cambiar("tipoNomina", Number(valor) || 0)} />
          </div>
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de pago</span>
            <SearchableSelect label="Tipo de pago" placeholder="Seleccionar" disabled={soloLectura} value={String(valores.tipoPago)} options={tiposPago.map((tipo) => ({ value: String(tipo.value), text: tipo.label }))} onChange={(valor) => cambiar("tipoPago", Number(valor) || 2)} />
          </div>
          <Campo etiqueta="Sueldo mensual"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={soloLectura} value={valores.sueldo} onChange={(event) => cambiar("sueldo", Number(event.target.value) || 0)} /></Campo>
          {texto("cuentaBanco", "Cuenta bancaria", 30)}
          {texto("referencia", "Referencia", 30)}
          <Campo etiqueta="Fecha de ingreso"><input className={inputClass} type="date" disabled={soloLectura} value={valores.fechaIngreso} onChange={(event) => cambiar("fechaIngreso", event.target.value)} /></Campo>
        </div>
        <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
          {bandera("sinAfp", "Exento de AFP")}
          {bandera("sinArs", "Exento de SFS")}
          {bandera("sinIsr", "Exento de ISR")}
          {bandera("excluirNomina", "Excluir de nómina")}
          {bandera("vendedor", "Vendedor")}
          {bandera("mecanico", "Mecánico")}
          {bandera("nulo", "Inactivo")}
        </div>
      </Seccion>
      <Seccion titulo="Salida">
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Fecha de salida"><input className={inputClass} type="date" disabled={soloLectura} value={valores.fechaSalida ?? ""} onChange={(event) => cambiar("fechaSalida", event.target.value || null)} /></Campo>
          {texto("motivoSalida", "Motivo de salida", 200)}
        </div>
      </Seccion>
    </form>
  );
}
