import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { FiChevronDown, FiChevronUp, FiSave } from "react-icons/fi";
import { useSearchParams } from "react-router-dom";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { guardarPermisosUsuario, listarUsuariosPermisos, obtenerPermisosUsuario } from "./api";
import type { BanderaPermiso, OtroPermiso, PermisoPrograma, PermisosDeUsuario, UsuarioPermisos } from "./contracts";
import { agruparProgramas, aplicarBandera, banderas, cambiosOtros, cambiosPermisos, marcarGrupo, mensajeError, nombresTipo } from "./logic";
import { Card, ErrorBox, Field, Loading, SuccessBox, primaryButton, secondaryButton } from "./ui";

const etiquetasBandera: Record<BanderaPermiso, string> = {
  consultar: "Consultar",
  crear: "Crear",
  modificar: "Modificar",
  cancelar: "Anular",
  imprimir: "Imprimir",
};

const opcionUsuario = (usuario: UsuarioPermisos) => ({
  value: String(usuario.codigo),
  text: `${usuario.nombre}${usuario.usuario ? ` (${usuario.usuario})` : ""}${usuario.activo ? "" : " · inactivo"}`,
});

export default function PermisosUsuariosPage() {
  const [usuarios, setUsuarios] = useState<UsuarioPermisos[]>([]);
  // ?usuario=<código> preselecciona al empleado (enlace desde "Usuarios del sistema").
  const [parametros] = useSearchParams();
  const [seleccion, setSeleccion] = useState(() => (/^\d+$/.test(parametros.get("usuario") ?? "") ? parametros.get("usuario")! : ""));
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    listarUsuariosPermisos(undefined, controller.signal)
      .then(setUsuarios)
      .catch((cause: unknown) => { if (!controller.signal.aborted) setError(mensajeError(cause, "No se pudieron cargar los usuarios.")); });
    return () => controller.abort();
  }, []);

  return (
    <section className="space-y-4 pb-4" aria-label="Permisos a usuarios">
      <PageHeader
        id="permisos-usuarios"
        context="Sistema · Programa 16"
        title="Permisos a usuarios"
        description="Concede consultar, crear, modificar, anular e imprimir por programa. Se guarda con pa_gen_permisos_usuarios y aplica en la siguiente solicitud del usuario."
      />
      <ErrorBox message={error} />
      <Card className="p-4">
        <Field label="Usuario">
          <SearchableSelect
            label="Usuario"
            value={seleccion}
            placeholder="Busca un usuario"
            options={usuarios.map(opcionUsuario)}
            searchOptions={async (search, signal) => (await listarUsuariosPermisos(search, signal)).map(opcionUsuario)}
            onChange={setSeleccion}
          />
        </Field>
      </Card>
      {seleccion ? <UserPermissionsEditor key={seleccion} employeeCode={Number(seleccion)} /> : null}
    </section>
  );
}

/** Editor reutilizable (también desde la ficha de empleado). */
export function UserPermissionsEditor({ employeeCode }: { employeeCode: number }) {
  const puedeModificar = useAccess(16, "modify");
  const [datos, setDatos] = useState<PermisosDeUsuario | null>(null);
  const [programas, setProgramas] = useState<PermisoPrograma[]>([]);
  const [otros, setOtros] = useState<OtroPermiso[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [abiertos, setAbiertos] = useState<Set<number>>(new Set());
  const savingRef = useRef(false);

  const aplicar = (valor: PermisosDeUsuario) => {
    setDatos(valor);
    setProgramas(valor.programas);
    setOtros(valor.otros);
  };

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      aplicar(await obtenerPermisosUsuario(employeeCode, signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudieron cargar los permisos."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [employeeCode]);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const grupos = useMemo(() => agruparProgramas(programas), [programas]);
  const cambios = useMemo(() => (datos ? cambiosPermisos(datos.programas, programas) : []), [datos, programas]);
  const cambiosAdicionales = useMemo(() => (datos ? cambiosOtros(datos.otros, otros) : []), [datos, otros]);
  const pendientes = cambios.length + cambiosAdicionales.length;

  const alternar = (codigo: number, bandera: BanderaPermiso, valor: boolean) =>
    setProgramas((actual) => actual.map((programa) => (programa.codigo === codigo ? aplicarBandera(programa, bandera, valor) : programa)));

  const guardar = async () => {
    if (savingRef.current || pendientes === 0) return;
    savingRef.current = true;
    setSaving(true);
    setError(null);
    setAviso(null);
    try {
      aplicar(await guardarPermisosUsuario(employeeCode, cambios, cambiosAdicionales));
      setAviso("Permisos guardados.");
    } catch (cause) {
      setError(mensajeError(cause, "No se pudieron guardar los permisos."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  if (loading) return <Loading text="Cargando permisos…" />;
  if (!datos) return <ErrorBox message={error ?? "Sin datos."} onRetry={() => void cargar()} />;

  return (
    <div className="space-y-4">
      <div className="sticky top-0 z-10 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-border bg-card/95 p-3 shadow-sm backdrop-blur">
        <p className="text-sm text-muted-foreground">
          <span className="font-semibold text-foreground">{datos.usuario.nombre}</span> · {pendientes ? `${pendientes} cambio(s) sin guardar` : "Sin cambios"}
        </p>
        {puedeModificar ? (
          <div className="flex gap-2">
            <button type="button" className={secondaryButton} disabled={saving || pendientes === 0} onClick={() => aplicar(datos)}>Descartar</button>
            <button type="button" className={primaryButton} disabled={saving || pendientes === 0} onClick={() => void guardar()}>
              <FiSave aria-hidden="true" /> {saving ? "Guardando…" : "Guardar"}
            </button>
          </div>
        ) : null}
      </div>
      <SuccessBox message={aviso} />
      <ErrorBox message={error} />

      {grupos.map((grupo) => {
        const abierto = abiertos.has(grupo.modulo);
        const concedidos = grupo.programas.filter((programa) => programa.consultar).length;
        return (
          <Card key={grupo.modulo}>
            <button
              type="button"
              className="flex min-h-12 w-full items-center justify-between gap-2 px-4 py-3 text-left"
              aria-expanded={abierto}
              onClick={() => setAbiertos((actual) => { const siguiente = new Set(actual); if (abierto) siguiente.delete(grupo.modulo); else siguiente.add(grupo.modulo); return siguiente; })}
            >
              <span className="font-semibold text-foreground">{grupo.nombre}</span>
              <span className="flex items-center gap-2 text-xs text-muted-foreground">
                {concedidos}/{grupo.programas.length} con acceso {abierto ? <FiChevronUp aria-hidden="true" /> : <FiChevronDown aria-hidden="true" />}
              </span>
            </button>
            {abierto ? (
              <div className="border-t border-border">
                {puedeModificar ? (
                  <div className="flex gap-2 px-4 py-2">
                    <button type="button" className="text-xs font-semibold text-primary" onClick={() => setProgramas((actual) => marcarGrupo(actual, new Set(grupo.programas.map((p) => p.codigo)), true))}>Conceder todo</button>
                    <button type="button" className="text-xs font-semibold text-muted-foreground" onClick={() => setProgramas((actual) => marcarGrupo(actual, new Set(grupo.programas.map((p) => p.codigo)), false))}>Quitar todo</button>
                  </div>
                ) : null}
                <ul className="divide-y divide-border">
                  {grupo.programas.map((programa) => (
                    <li key={programa.codigo} className="grid gap-2 px-4 py-3 lg:grid-cols-[1fr_auto] lg:items-center">
                      <p className="text-sm">
                        <span className="font-medium text-foreground">{programa.descripcion}</span>{" "}
                        <span className="text-xs text-muted-foreground">#{programa.codigo} · {nombresTipo[programa.tipo] ?? `Tipo ${programa.tipo}`}</span>
                      </p>
                      <div className="flex flex-wrap gap-1.5">
                        {banderas.map((bandera) => (
                          <label key={bandera} className={`flex min-h-10 cursor-pointer items-center gap-1.5 rounded-lg border px-2.5 text-xs ${programa[bandera] ? "border-primary bg-primary/5 text-primary" : "border-border text-muted-foreground"}`}>
                            <input type="checkbox" className="size-4" disabled={!puedeModificar || saving} checked={programa[bandera]} onChange={(event) => alternar(programa.codigo, bandera, event.target.checked)} />
                            {etiquetasBandera[bandera]}
                          </label>
                        ))}
                      </div>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
          </Card>
        );
      })}

      {otros.length ? (
        <Card className="p-4">
          <h3 className="mb-3 text-sm font-semibold text-foreground">Otros permisos</h3>
          <div className="grid gap-2 sm:grid-cols-2">
            {otros.map((item) => (
              <label key={item.numero} className="flex min-h-11 cursor-pointer items-center gap-2 rounded-xl border border-border px-3 text-sm">
                <input type="checkbox" className="size-4" disabled={!puedeModificar || saving} checked={item.valor === 1}
                  onChange={(event) => setOtros((actual) => actual.map((otro) => (otro.numero === item.numero ? { ...otro, valor: event.target.checked ? 1 : 0 } : otro)))} />
                {item.descripcion}
              </label>
            ))}
          </div>
        </Card>
      ) : null}
    </div>
  );
}
