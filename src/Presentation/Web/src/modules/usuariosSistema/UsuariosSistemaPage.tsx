import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { FiClock, FiEye, FiEyeOff, FiKey, FiLock, FiLogOut, FiRefreshCw, FiShield, FiUnlock, FiUserPlus } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { Card, Empty, ErrorBox, Field, Loading, SuccessBox, inputClass, primaryButton, secondaryButton } from "@/modules/catalogos/ui";
import { mensajeError } from "@/modules/catalogos/logic";
import { useAccess } from "@/modules/security/useAccess";
import { useAppStore } from "@/store/useAppStore";
import { crearUsuarioSistema, ejecutarAccionCuenta, listarAuditoria, listarUsuariosSistema, restablecerClave, type AccionCuenta } from "./api";
import { estadosFiltro, type EstadoFiltro, type FiltroAuditoria, type PaginaEventos, type UsuarioSistema } from "./contracts";
import {
  accionesDisponibles,
  estadoCuenta,
  etiquetaEvento,
  etiquetasEstado,
  eventosConocidos,
  formatearFecha,
  generarClaveTemporal,
  normalizarUsuario,
  rangoValido,
  validarClaveTemporal,
  type Tono,
} from "./logic";

const tonos: Record<Tono, string> = {
  success: "bg-emerald-50 text-emerald-700",
  warning: "bg-amber-50 text-amber-800",
  danger: "bg-red-50 text-red-700",
  neutral: "bg-slate-100 text-slate-600",
};

type Dialogo =
  | { tipo: "clave"; usuario: UsuarioSistema; crear: boolean }
  | { tipo: "confirmar"; usuario: UsuarioSistema; accion: AccionCuenta };

const textosAccion: Record<AccionCuenta, { titulo: string; detalle: string; boton: string; exito: string }> = {
  lock: {
    titulo: "Bloquear usuario",
    detalle: "No podrá iniciar sesión y sus sesiones abiertas se cerrarán en la siguiente solicitud.",
    boton: "Bloquear",
    exito: "Usuario bloqueado.",
  },
  unlock: {
    titulo: "Desbloquear usuario",
    detalle: "Podrá volver a iniciar sesión con su clave actual. Los intentos fallidos se reinician.",
    boton: "Desbloquear",
    exito: "Usuario desbloqueado.",
  },
  "revoke-sessions": {
    titulo: "Cerrar sesiones",
    detalle: "Todas las sesiones abiertas de este usuario se cerrarán en la siguiente solicitud. Su clave no cambia.",
    boton: "Cerrar sesiones",
    exito: "Sesiones cerradas.",
  },
};

export default function UsuariosSistemaPage() {
  const [pestana, setPestana] = useState<"usuarios" | "auditoria">("usuarios");
  const [usuarios, setUsuarios] = useState<UsuarioSistema[]>([]);
  const [filtroAuditoria, setFiltroAuditoria] = useState<FiltroAuditoria>({ codigo: "", evento: "", desde: "", hasta: "", page: 1 });

  const verAuditoria = (codigo: number) => {
    setFiltroAuditoria({ codigo: String(codigo), evento: "", desde: "", hasta: "", page: 1 });
    setPestana("auditoria");
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Usuarios del sistema">
      <PageHeader
        id="usuarios-sistema"
        context="Sistema · Programa 16"
        title="Usuarios del sistema"
        description="Crea el usuario web de cada empleado, restablece claves temporales, bloquea cuentas, cierra sesiones y revisa la auditoría de acceso."
      />
      <div className="flex gap-2" role="tablist" aria-label="Secciones">
        {(["usuarios", "auditoria"] as const).map((clave) => (
          <button
            key={clave}
            type="button"
            role="tab"
            aria-selected={pestana === clave}
            className={`h-11 rounded-xl px-4 text-sm font-semibold ${pestana === clave ? "bg-primary text-primary-foreground" : "border border-border bg-card text-foreground"}`}
            onClick={() => setPestana(clave)}
          >
            {clave === "usuarios" ? "Usuarios" : "Auditoría"}
          </button>
        ))}
      </div>
      {pestana === "usuarios" ? (
        <ListaUsuarios usuarios={usuarios} setUsuarios={setUsuarios} onAuditoria={verAuditoria} />
      ) : (
        <Auditoria usuarios={usuarios} filtro={filtroAuditoria} setFiltro={setFiltroAuditoria} />
      )}
    </section>
  );
}

function ListaUsuarios({ usuarios, setUsuarios, onAuditoria }: {
  usuarios: UsuarioSistema[];
  setUsuarios: (valor: UsuarioSistema[] | ((actual: UsuarioSistema[]) => UsuarioSistema[])) => void;
  onAuditoria: (codigo: number) => void;
}) {
  const propio = useAppStore((state) => state.sesion?.employeeCode ?? 0);
  const puedeCrear = useAccess(16, "create");
  const puedeModificar = useAccess(16, "modify");
  const puedePermisos = useAccess(16, "consult");
  const [search, setSearch] = useState("");
  const [estado, setEstado] = useState<EstadoFiltro>("todos");
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [dialogo, setDialogo] = useState<Dialogo | null>(null);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setCargando(true);
    setError(null);
    try {
      setUsuarios(await listarUsuariosSistema(search, estado, signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudieron cargar los usuarios."));
    } finally {
      if (!signal?.aborted) setCargando(false);
    }
  }, [search, estado, setUsuarios]);

  useEffect(() => {
    const controller = new AbortController();
    const espera = window.setTimeout(() => void cargar(controller.signal), 250);
    return () => {
      window.clearTimeout(espera);
      controller.abort();
    };
  }, [cargar]);

  const aplicar = (actualizado: UsuarioSistema, mensaje: string) => {
    setUsuarios((actual) => actual.map((item) => (item.codigo === actualizado.codigo ? actualizado : item)));
    setAviso(mensaje);
    setDialogo(null);
  };

  return (
    <div className="space-y-4">
      <Card className="grid gap-3 p-4 md:grid-cols-[1fr_auto] md:items-end">
        <Field label="Buscar">
          <input className={inputClass} value={search} placeholder="Nombre, usuario o código" onChange={(event) => setSearch(event.target.value)} />
        </Field>
        <button type="button" className={secondaryButton} disabled={cargando} onClick={() => void cargar()}>
          <FiRefreshCw aria-hidden="true" /> Actualizar
        </button>
        <div className="flex flex-wrap gap-2 md:col-span-2" role="group" aria-label="Estado">
          {estadosFiltro.map((clave) => (
            <button
              key={clave}
              type="button"
              aria-pressed={estado === clave}
              className={`min-h-10 pointer-coarse:min-h-11 rounded-full border px-3 text-xs font-semibold active:bg-muted ${estado === clave ? "border-primary bg-primary/10 text-primary" : "border-border text-muted-foreground"}`}
              onClick={() => setEstado(clave)}
            >
              {etiquetasEstado[clave]}
            </button>
          ))}
        </div>
      </Card>
      <SuccessBox message={aviso} />
      <ErrorBox message={error} onRetry={() => void cargar()} />
      {cargando && usuarios.length === 0 ? <Loading text="Cargando usuarios…" /> : null}
      {!cargando && !error && usuarios.length === 0 ? <Card><Empty text="No hay empleados con ese filtro." /></Card> : null}
      <ul className="grid gap-3 lg:grid-cols-2" aria-busy={cargando}>
        {usuarios.map((usuario) => {
          const estadoActual = estadoCuenta(usuario);
          const acciones = accionesDisponibles(usuario, usuario.codigo === propio);
          return (
            <li key={usuario.codigo}>
              <Card className="flex h-full flex-col gap-3 p-4">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="font-semibold text-foreground">{usuario.nombre}</p>
                    <p className="text-xs text-muted-foreground">
                      Empleado #{usuario.codigo}
                      {usuario.usuario ? ` · Usuario ${usuario.usuario}` : usuario.usuarioLegacy ? ` · Heredado ${usuario.usuarioLegacy}` : ""}
                      {usuario.codigo === propio ? " · Tú" : ""}
                    </p>
                  </div>
                  <div className="flex flex-wrap gap-1.5">
                    {usuario.esAdministrador ? (
                      <span className="inline-flex items-center gap-1 rounded-full bg-primary/10 px-2.5 py-1 text-xs font-medium text-primary"><FiShield aria-hidden="true" /> Administra permisos</span>
                    ) : null}
                    <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${tonos[estadoActual.tono]}`}>{estadoActual.texto}</span>
                  </div>
                </div>
                {usuario.tieneCuenta ? (
                  <dl className="grid grid-cols-2 gap-2 text-xs">
                    <div><dt className="text-muted-foreground">Último acceso</dt><dd className="text-foreground">{formatearFecha(usuario.ultimoAccesoUtc)}</dd></div>
                    <div><dt className="text-muted-foreground">Clave asignada</dt><dd className="text-foreground">{formatearFecha(usuario.claveCambiadaUtc)}</dd></div>
                    {usuario.bloqueado ? <div><dt className="text-muted-foreground">Bloqueado</dt><dd className="text-foreground">{formatearFecha(usuario.bloqueadoUtc)}</dd></div> : null}
                  </dl>
                ) : null}
                <div className="mt-auto flex flex-wrap gap-2">
                  {acciones.crear && puedeCrear ? (
                    <button type="button" className={primaryButton} onClick={() => setDialogo({ tipo: "clave", usuario, crear: true })}><FiUserPlus aria-hidden="true" /> Crear usuario</button>
                  ) : null}
                  {acciones.restablecer && puedeModificar ? (
                    <button type="button" className={secondaryButton} onClick={() => setDialogo({ tipo: "clave", usuario, crear: false })}><FiKey aria-hidden="true" /> Restablecer clave</button>
                  ) : null}
                  {acciones.bloquear && puedeModificar ? (
                    <button type="button" className={secondaryButton} onClick={() => setDialogo({ tipo: "confirmar", usuario, accion: "lock" })}><FiLock aria-hidden="true" /> Bloquear</button>
                  ) : null}
                  {acciones.desbloquear && puedeModificar ? (
                    <button type="button" className={secondaryButton} onClick={() => setDialogo({ tipo: "confirmar", usuario, accion: "unlock" })}><FiUnlock aria-hidden="true" /> Desbloquear</button>
                  ) : null}
                  {acciones.revocar && puedeModificar ? (
                    <button type="button" className={secondaryButton} onClick={() => setDialogo({ tipo: "confirmar", usuario, accion: "revoke-sessions" })}><FiLogOut aria-hidden="true" /> Cerrar sesiones</button>
                  ) : null}
                  {usuario.tieneCuenta ? (
                    <button type="button" className={secondaryButton} onClick={() => onAuditoria(usuario.codigo)}><FiClock aria-hidden="true" /> Auditoría</button>
                  ) : null}
                  {puedePermisos ? (
                    <Link className={secondaryButton} to={`/sistema/permisos?usuario=${usuario.codigo}`}><FiShield aria-hidden="true" /> Permisos</Link>
                  ) : null}
                </div>
              </Card>
            </li>
          );
        })}
      </ul>
      {dialogo?.tipo === "clave" ? (
        <DialogoClave
          key={`${dialogo.usuario.codigo}-${dialogo.crear}`}
          usuario={dialogo.usuario}
          crear={dialogo.crear}
          onClose={() => setDialogo(null)}
          onSaved={(actualizado) => aplicar(actualizado, dialogo.crear
            ? `Usuario ${actualizado.usuario ?? ""} creado. Deberá cambiar la clave al iniciar sesión.`
            : "Clave restablecida. Deberá cambiarla al iniciar sesión; sus sesiones abiertas se cerraron.")}
        />
      ) : null}
      {dialogo?.tipo === "confirmar" ? (
        <DialogoConfirmar
          key={`${dialogo.usuario.codigo}-${dialogo.accion}`}
          usuario={dialogo.usuario}
          accion={dialogo.accion}
          onClose={() => setDialogo(null)}
          onDone={(actualizado) => aplicar(actualizado, textosAccion[dialogo.accion].exito)}
        />
      ) : null}
    </div>
  );
}

function DialogoClave({ usuario, crear, onClose, onSaved }: {
  usuario: UsuarioSistema;
  crear: boolean;
  onClose: () => void;
  onSaved: (usuario: UsuarioSistema) => void;
}) {
  const [nombre, setNombre] = useState(usuario.usuarioLegacy?.trim() ?? "");
  const [clave, setClave] = useState("");
  const [confirmacion, setConfirmacion] = useState("");
  const [visible, setVisible] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const enviando = useRef(false);
  const normalizado = crear ? normalizarUsuario(usuario.codigo, nombre, usuario.usuarioLegacy) : null;

  const generar = () => {
    const nueva = generarClaveTemporal();
    setClave(nueva);
    setConfirmacion(nueva);
    setVisible(true);
  };

  const guardar = async () => {
    if (enviando.current) return;
    const invalida = normalizado?.error ?? validarClaveTemporal(clave, confirmacion);
    if (invalida) {
      setError(invalida);
      return;
    }
    enviando.current = true;
    setGuardando(true);
    setError(null);
    try {
      onSaved(crear
        ? await crearUsuarioSistema(usuario.codigo, nombre, clave, confirmacion)
        : await restablecerClave(usuario.codigo, clave, confirmacion));
    } catch (cause) {
      setError(mensajeError(cause, crear ? "No se pudo crear el usuario." : "No se pudo restablecer la clave."));
    } finally {
      enviando.current = false;
      setGuardando(false);
    }
  };

  return (
    <AppDialog
      open
      size="sm"
      tone={crear ? "primary" : "warning"}
      icon={crear ? <FiUserPlus /> : <FiKey />}
      title={crear ? "Crear usuario del sistema" : "Restablecer clave"}
      description={`${usuario.nombre} · Empleado #${usuario.codigo}`}
      closeDisabled={guardando}
      onClose={onClose}
      footer={
        <>
          <button type="button" className={secondaryButton} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="button" className={primaryButton} disabled={guardando} onClick={() => void guardar()}>
            {guardando ? "Guardando…" : crear ? "Crear usuario" : "Restablecer"}
          </button>
        </>
      }
    >
      <form className="grid gap-3" onSubmit={(event) => { event.preventDefault(); void guardar(); }}>
        {crear ? (
          <Field
            label="Usuario"
            hint={usuario.usuarioLegacy ? "Se usa el usuario heredado del empleado." : `Si lo dejas vacío se usará CW${usuario.codigo}. Se guarda en mayúsculas.`}
          >
            <input className={inputClass} value={nombre} maxLength={15} autoComplete="off" readOnly={Boolean(usuario.usuarioLegacy)}
              placeholder={`CW${usuario.codigo}`} onChange={(event) => setNombre(event.target.value)} />
          </Field>
        ) : null}
        {normalizado?.usuario ? <p className="text-xs text-muted-foreground">Iniciará sesión como <strong className="text-foreground">{normalizado.usuario}</strong>.</p> : null}
        <Field label="Clave temporal" hint="Entre 4 y 128 caracteres. Se pedirá cambiarla en el primer inicio de sesión.">
          <div className="flex gap-2">
            <input className={inputClass} type={visible ? "text" : "password"} value={clave} autoComplete="new-password" maxLength={128}
              onChange={(event) => setClave(event.target.value)} />
            <button type="button" className={secondaryButton} aria-label={visible ? "Ocultar clave" : "Mostrar clave"} onClick={() => setVisible((actual) => !actual)}>
              {visible ? <FiEyeOff aria-hidden="true" /> : <FiEye aria-hidden="true" />}
            </button>
          </div>
        </Field>
        <Field label="Confirmar clave temporal">
          <input className={inputClass} type={visible ? "text" : "password"} value={confirmacion} autoComplete="new-password" maxLength={128}
            onChange={(event) => setConfirmacion(event.target.value)} />
        </Field>
        <button type="button" className={`${secondaryButton} justify-self-start`} onClick={generar}><FiRefreshCw aria-hidden="true" /> Generar clave</button>
        {!crear ? <p className="text-xs text-muted-foreground">Las sesiones abiertas de este usuario se cerrarán.</p> : null}
        <ErrorBox message={error} />
      </form>
    </AppDialog>
  );
}

function DialogoConfirmar({ usuario, accion, onClose, onDone }: {
  usuario: UsuarioSistema;
  accion: AccionCuenta;
  onClose: () => void;
  onDone: (usuario: UsuarioSistema) => void;
}) {
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const bloqueo = useRef(false);
  const textos = textosAccion[accion];

  const confirmar = async () => {
    if (bloqueo.current) return;
    bloqueo.current = true;
    setEnviando(true);
    setError(null);
    try {
      onDone(await ejecutarAccionCuenta(usuario.codigo, accion));
    } catch (cause) {
      setError(mensajeError(cause, "No se pudo completar la acción."));
    } finally {
      bloqueo.current = false;
      setEnviando(false);
    }
  };

  return (
    <AppDialog
      open
      size="sm"
      tone={accion === "lock" ? "danger" : "warning"}
      icon={accion === "unlock" ? <FiUnlock /> : accion === "lock" ? <FiLock /> : <FiLogOut />}
      title={textos.titulo}
      description={`${usuario.nombre} · ${usuario.usuario ?? `Empleado #${usuario.codigo}`}`}
      closeDisabled={enviando}
      onClose={onClose}
      footer={
        <>
          <button type="button" className={secondaryButton} disabled={enviando} onClick={onClose}>Cancelar</button>
          <button type="button" className={primaryButton} disabled={enviando} onClick={() => void confirmar()}>{enviando ? "Procesando…" : textos.boton}</button>
        </>
      }
    >
      <p className="text-sm text-muted-foreground">{textos.detalle}</p>
      <ErrorBox message={error} />
    </AppDialog>
  );
}

const tamanoPagina = 50;

function Auditoria({ usuarios, filtro, setFiltro }: {
  usuarios: UsuarioSistema[];
  filtro: FiltroAuditoria;
  setFiltro: (valor: FiltroAuditoria | ((actual: FiltroAuditoria) => FiltroAuditoria)) => void;
}) {
  const [pagina, setPagina] = useState<PaginaEventos | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const valido = rangoValido(filtro.desde, filtro.hasta);

  const opcionesUsuario = useMemo(() => [
    { value: "", text: "Todos los usuarios" },
    ...usuarios.filter((item) => item.tieneCuenta).map((item) => ({ value: String(item.codigo), text: `${item.nombre} (${item.usuario ?? item.codigo})` })),
  ], [usuarios]);
  const opcionesEvento = useMemo(() => [
    { value: "", text: "Todos los eventos" },
    ...eventosConocidos.map((evento) => ({ value: evento, text: etiquetaEvento(evento) })),
  ], []);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    if (!valido) return;
    setCargando(true);
    setError(null);
    try {
      setPagina(await listarAuditoria(filtro, tamanoPagina, signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudo cargar la auditoría."));
    } finally {
      if (!signal?.aborted) setCargando(false);
    }
  }, [filtro, valido]);

  useEffect(() => {
    const controller = new AbortController();
    // Breve espera: evita una consulta por cada cambio mientras se escriben las fechas.
    const espera = window.setTimeout(() => void cargar(controller.signal), 200);
    return () => {
      window.clearTimeout(espera);
      controller.abort();
    };
  }, [cargar]);

  const cambiar = (cambios: Partial<FiltroAuditoria>) => setFiltro((actual) => ({ ...actual, ...cambios, page: cambios.page ?? 1 }));

  return (
    <div className="space-y-4">
      <Card className="grid gap-3 p-4 sm:grid-cols-2 xl:grid-cols-4">
        <Field label="Usuario">
          <SearchableSelect label="Usuario" value={filtro.codigo} placeholder="Todos los usuarios" options={opcionesUsuario} onChange={(codigo) => cambiar({ codigo })} />
        </Field>
        <Field label="Evento">
          <SearchableSelect label="Evento" value={filtro.evento} placeholder="Todos los eventos" options={opcionesEvento} onChange={(evento) => cambiar({ evento })} />
        </Field>
        <Field label="Desde">
          <input className={inputClass} type="date" value={filtro.desde} onChange={(event) => cambiar({ desde: event.target.value })} />
        </Field>
        <Field label="Hasta">
          <input className={inputClass} type="date" value={filtro.hasta} onChange={(event) => cambiar({ hasta: event.target.value })} />
        </Field>
      </Card>
      {!valido ? <ErrorBox message="La fecha inicial no puede ser posterior a la final." /> : null}
      <ErrorBox message={error} onRetry={() => void cargar()} />
      {cargando && !pagina ? <Loading text="Cargando auditoría…" /> : null}
      {pagina && pagina.items.length === 0 ? <Card><Empty text="No hay eventos con ese filtro." /></Card> : null}
      {pagina && pagina.items.length > 0 ? (
        <Card>
          <ul className="divide-y divide-border" aria-busy={cargando}>
            {pagina.items.map((evento) => (
              <li key={evento.id} className="grid gap-1 px-4 py-3 text-sm md:grid-cols-[11rem_1fr_auto] md:items-center md:gap-3">
                <span className="text-xs text-muted-foreground">{formatearFecha(evento.fechaUtc)}</span>
                <span>
                  <span className="font-medium text-foreground">{etiquetaEvento(evento.evento)}</span>
                  <span className="text-muted-foreground">
                    {" · "}{evento.nombre ?? (evento.codigo ? `Empleado #${evento.codigo}` : "Usuario desconocido")}
                    {evento.actor && evento.actor !== evento.codigo ? ` · por ${evento.actorNombre ?? `#${evento.actor}`}` : ""}
                  </span>
                </span>
                <span className="text-xs text-muted-foreground">{evento.direccionIp ?? ""}</span>
              </li>
            ))}
          </ul>
          <div className="flex items-center justify-between gap-2 border-t border-border px-4 py-3 text-xs text-muted-foreground">
            <span>{pagina.totalItems} evento(s) · página {pagina.page} de {Math.max(pagina.totalPages, 1)}</span>
            <div className="flex gap-2">
              <button type="button" className={secondaryButton} disabled={cargando || pagina.page <= 1} onClick={() => cambiar({ page: pagina.page - 1 })}>Anterior</button>
              <button type="button" className={secondaryButton} disabled={cargando || pagina.page >= pagina.totalPages} onClick={() => cambiar({ page: pagina.page + 1 })}>Siguiente</button>
            </div>
          </div>
        </Card>
      ) : null}
    </div>
  );
}
