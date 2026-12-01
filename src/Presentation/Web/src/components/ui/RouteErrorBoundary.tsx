import { Component, type ErrorInfo, type ReactNode } from "react";
import { FiAlertTriangle, FiRefreshCw, FiWifiOff } from "react-icons/fi";
import { isChunkLoadError, reloadOnceForNewVersion } from "@/lib/chunkErrors";

// =========================================================
// ERROR BOUNDARY DE PANTALLA (QA-UI-031)
// Va dentro de <main>: si una pantalla falla al cargarse o al dibujarse, el shell (menú y cabecera)
// sigue vivo y se ofrece Reintentar o Recargar. Se reinicia al cambiar de pantalla (key en MainLayout).
// =========================================================

interface Props {
  children: ReactNode;
}

interface State {
  error: Error | null;
  online: boolean;
}

export class RouteErrorBoundary extends Component<Props, State> {
  state: State = { error: null, online: typeof navigator === "undefined" ? true : navigator.onLine };

  static getDerivedStateFromError(error: unknown): Partial<State> {
    return { error: error instanceof Error ? error : new Error(String(error)) };
  }

  componentDidMount() {
    window.addEventListener("online", this.handleOnline);
    window.addEventListener("offline", this.handleOffline);
  }

  componentWillUnmount() {
    window.removeEventListener("online", this.handleOnline);
    window.removeEventListener("offline", this.handleOffline);
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    // Versión nueva desplegada con la pestaña abierta: recargar una vez lo resuelve.
    if (isChunkLoadError(error)) reloadOnceForNewVersion();
    console.error("Error en la pantalla", error, info.componentStack);
  }

  private handleOnline = () => this.setState({ online: true });
  private handleOffline = () => this.setState({ online: false });

  private retry = () => {
    // Un import() que ya falló queda en caché del lazy: para un chunk hay que recargar la página.
    if (this.state.error && isChunkLoadError(this.state.error)) window.location.reload();
    else this.setState({ error: null });
  };

  render() {
    const { error, online } = this.state;
    if (!error) return this.props.children;
    const chunk = isChunkLoadError(error);
    const Icon = chunk && !online ? FiWifiOff : FiAlertTriangle;
    return (
      <section role="alert" aria-labelledby="error-pantalla-titulo" className="mx-auto mt-6 grid max-w-md justify-items-center gap-3 rounded-2xl border border-border bg-card px-6 py-10 text-center shadow-sm">
        <span aria-hidden="true" className="grid size-12 place-items-center rounded-2xl bg-red-50 text-destructive">
          <Icon className="size-5" />
        </span>
        <h1 id="error-pantalla-titulo" className="text-xl font-semibold tracking-tight">No se pudo cargar la pantalla</h1>
        <p className="text-sm text-muted-foreground">
          {chunk
            ? online
              ? "Puede que haya una versión nueva de DukeERP o que la conexión haya fallado. Recarga para continuar."
              : "No hay conexión. Cuando vuelva, recarga la pantalla; lo que ya estaba en otras pantallas no se pierde."
            : "Ocurrió un error inesperado al mostrar esta pantalla. Puedes reintentar o volver al inicio."}
        </p>
        <div className="mt-2 flex flex-wrap justify-center gap-2">
          <button type="button" className="btn btn-primary" onClick={this.retry} disabled={chunk && !online}>
            <FiRefreshCw className="size-4" aria-hidden="true" />
            {chunk ? "Recargar" : "Reintentar"}
          </button>
          <a href="/dashboard" className="btn btn-secondary">Ir al inicio</a>
        </div>
      </section>
    );
  }
}
