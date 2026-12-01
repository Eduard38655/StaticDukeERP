import { useCallback, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus } from "react-icons/fi";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi, type Catalogo, type Horario } from "./nominaApi";
import { mensajeError } from "./nominaLogic";
import { Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { useCarga } from "./useCarga";

type Simple = "departments" | "loan-types" | "payroll-types";

const simples: { tipo: Simple; codigo: number; titulo: string; descripcion: string }[] = [
  { tipo: "departments", codigo: 501, titulo: "Departamentos de nómina", descripcion: "nomdbfdepartamentos (distinto de los departamentos de inventario)." },
  { tipo: "loan-types", codigo: 503, titulo: "Tipos de préstamos", descripcion: "NomdbfTiposPrestamos." },
  { tipo: "payroll-types", codigo: 504, titulo: "Tipos de nómina", descripcion: "nomdbftipos: agrupan empleados para crear la nómina." },
];

export default function CatalogosNomina() {
  const puedeHorarios = useAccess(502);
  return (
    <div className="grid gap-4 xl:grid-cols-2">
      {simples.map((catalogo) => <CatalogoSimple key={catalogo.tipo} {...catalogo} />)}
      {puedeHorarios ? <Horarios /> : null}
    </div>
  );
}

function CatalogoSimple({ tipo, codigo, titulo, descripcion }: (typeof simples)[number]) {
  const puedeVer = useAccess(codigo);
  const puedeCrear = useAccess(codigo, "create");
  const puedeModificar = useAccess(codigo, "modify");
  const cargar = useCallback((signal: AbortSignal) => nominaApi.catalogo(tipo, signal), [tipo]);
  const { datos, cargando, error, recargar } = useCarga(puedeVer ? cargar : null);
  const [edicion, setEdicion] = useState<{ codigo: number | null; descripcion: string; nulo: number } | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [errorForm, setErrorForm] = useState<string | null>(null);

  if (!puedeVer) return null;

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (!edicion || guardando) return;
    if (!edicion.descripcion.trim()) return setErrorForm("Escriba la descripción.");
    setGuardando(true);
    setErrorForm(null);
    try {
      await nominaApi.guardarCatalogo(tipo, edicion.codigo, { descripcion: edicion.descripcion.trim(), nulo: edicion.nulo });
      sileo.success({ title: "Guardado", description: `${titulo}: registro guardado.` });
      setEdicion(null);
      recargar();
    } catch (problema) {
      setErrorForm(mensajeError(problema, "No se pudo guardar."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <Seccion
      titulo={titulo}
      descripcion={descripcion}
      accion={puedeCrear ? <button type="button" className={botonPrimario} onClick={() => { setErrorForm(null); setEdicion({ codigo: null, descripcion: "", nulo: 0 }); }}><FiPlus aria-hidden="true" /> Nuevo</button> : null}
    >
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {datos?.length ? (
        <div className="overflow-x-auto">
          <table className={tableClass}>
            <thead><tr><th>Código</th><th>Descripción</th><th>Estado</th><th className="w-12"><span className="sr-only">Acciones</span></th></tr></thead>
            <tbody>
              {datos.map((item: Catalogo) => (
                <tr key={item.codigo}>
                  <td className="tabular-nums">{item.codigo}</td>
                  <td>{item.descripcion}</td>
                  <td>{item.nulo ? "Nulo" : "Activo"}</td>
                  <td>{puedeModificar ? <button type="button" aria-label={`Editar ${item.descripcion}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => { setErrorForm(null); setEdicion({ ...item }); }}><FiEdit2 aria-hidden="true" /></button> : null}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      <AppDialog
        open={edicion !== null}
        title={edicion?.codigo ? `Editar ${titulo.toLowerCase()}` : `Nuevo · ${titulo}`}
        onClose={() => !guardando && setEdicion(null)}
        closeDisabled={guardando}
        size="sm"
      >
        {edicion ? (
          <form className="space-y-4" onSubmit={guardar}>
            <Campo etiqueta="Descripción"><input className={inputClass} maxLength={50} value={edicion.descripcion} autoFocus onChange={(event) => setEdicion({ ...edicion, descripcion: event.target.value })} /></Campo>
            {edicion.codigo ? <Interruptor etiqueta="Anulado" valor={edicion.nulo === 1} onChange={(valor) => setEdicion({ ...edicion, nulo: valor ? 1 : 0 })} /> : null}
            {errorForm ? <p role="alert" className="text-sm text-destructive">{errorForm}</p> : null}
            <div className="flex justify-end gap-2">
              <button type="button" className={botonSecundario} disabled={guardando} onClick={() => setEdicion(null)}>Cancelar</button>
              <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
            </div>
          </form>
        ) : null}
      </AppDialog>
    </Seccion>
  );
}

const horarioVacio = { codigo: null as number | null, descripcion: "", entradaManana: "08:00", salidaManana: "12:00", entradaTarde: "02:00", salidaTarde: "06:00", nulo: 0 };

function Horarios() {
  const puedeCrear = useAccess(502, "create");
  const puedeModificar = useAccess(502, "modify");
  const cargar = useCallback((signal: AbortSignal) => nominaApi.horarios(signal), []);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const [edicion, setEdicion] = useState<typeof horarioVacio | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [errorForm, setErrorForm] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (!edicion || guardando) return;
    if (!edicion.descripcion.trim()) return setErrorForm("Escriba la descripción del horario.");
    setGuardando(true);
    setErrorForm(null);
    try {
      const { codigo, ...data } = edicion;
      await nominaApi.guardarHorario(codigo, { ...data, descripcion: data.descripcion.trim() });
      sileo.success({ title: "Horario guardado" });
      setEdicion(null);
      recargar();
    } catch (problema) {
      setErrorForm(mensajeError(problema, "No se pudo guardar el horario."));
    } finally {
      setGuardando(false);
    }
  };

  const campoHora = (clave: "entradaManana" | "salidaManana" | "entradaTarde" | "salidaTarde", etiqueta: string) =>
    edicion ? <Campo etiqueta={etiqueta}><input className={inputClass} maxLength={10} value={edicion[clave]} onChange={(event) => setEdicion({ ...edicion, [clave]: event.target.value })} /></Campo> : null;

  return (
    <Seccion
      titulo="Horarios"
      descripcion="nomdbfhorarios: entrada y salida de mañana y tarde."
      accion={puedeCrear ? <button type="button" className={botonPrimario} onClick={() => { setErrorForm(null); setEdicion({ ...horarioVacio }); }}><FiPlus aria-hidden="true" /> Nuevo</button> : null}
    >
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {datos?.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[560px]`}>
            <thead><tr><th>Código</th><th>Descripción</th><th>Mañana</th><th>Tarde</th><th>Estado</th><th className="w-12"><span className="sr-only">Acciones</span></th></tr></thead>
            <tbody>
              {datos.map((horario: Horario) => (
                <tr key={horario.codigo}>
                  <td className="tabular-nums">{horario.codigo}</td>
                  <td>{horario.descripcion}</td>
                  <td className="whitespace-nowrap">{horario.entradaManana} – {horario.salidaManana}</td>
                  <td className="whitespace-nowrap">{horario.entradaTarde} – {horario.salidaTarde}</td>
                  <td>{horario.nulo ? "Nulo" : "Activo"}</td>
                  <td>{puedeModificar ? <button type="button" aria-label={`Editar ${horario.descripcion}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => { setErrorForm(null); setEdicion({ ...horario }); }}><FiEdit2 aria-hidden="true" /></button> : null}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      <AppDialog open={edicion !== null} title={edicion?.codigo ? "Editar horario" : "Nuevo horario"} onClose={() => !guardando && setEdicion(null)} closeDisabled={guardando} size="md">
        {edicion ? (
          <form className="space-y-4" onSubmit={guardar}>
            <Campo etiqueta="Descripción"><input className={inputClass} maxLength={50} value={edicion.descripcion} autoFocus onChange={(event) => setEdicion({ ...edicion, descripcion: event.target.value })} /></Campo>
            <div className="grid gap-3 sm:grid-cols-2">
              {campoHora("entradaManana", "Entrada mañana")}
              {campoHora("salidaManana", "Salida mañana")}
              {campoHora("entradaTarde", "Entrada tarde")}
              {campoHora("salidaTarde", "Salida tarde")}
            </div>
            {edicion.codigo ? <Interruptor etiqueta="Anulado" valor={edicion.nulo === 1} onChange={(valor) => setEdicion({ ...edicion, nulo: valor ? 1 : 0 })} /> : null}
            {errorForm ? <p role="alert" className="text-sm text-destructive">{errorForm}</p> : null}
            <div className="flex justify-end gap-2">
              <button type="button" className={botonSecundario} disabled={guardando} onClick={() => setEdicion(null)}>Cancelar</button>
              <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
            </div>
          </form>
        ) : null}
      </AppDialog>
    </Seccion>
  );
}
