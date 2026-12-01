import { FiRefreshCw } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { PageHeader } from '@/components/ui/PageHeader'
import { ErrorApi } from '@/lib/http'
import {
  useContextoOperativo,
  useConfiguracionGeneral,
  usePermisos,
} from '../api/consultas'
import { PanelContexto } from '../components/PanelContexto'
import { PanelConfiguracion } from '../components/PanelConfiguracion'
import { TablaPermisos } from '../components/TablaPermisos'

function esDegradado(error: unknown): boolean {
  return error instanceof ErrorApi && error.status === 503
}

export function PlataformaPage() {
  const contexto = useContextoOperativo()
  const configuracion = useConfiguracionGeneral()
  const permisos = usePermisos()

  const cargando =
    contexto.isPending ||
    configuracion.isPending ||
    permisos.isPending

  const algunoDegradado = [contexto, configuracion, permisos].some(
    (consulta) => esDegradado(consulta.error),
  )

  const actualizarTodo = () => {
    void Promise.all([
      contexto.refetch(),
      configuracion.refetch(),
      permisos.refetch(),
    ])
  }

  return (
    <section className="space-y-5" aria-labelledby="plataforma-title">
      <PageHeader
        id="plataforma-title"
        context="Sistema"
        title="Plataforma operativa"
        description="Administra el contexto, la configuración, los permisos, la auditoría y la mensajería de DukeERP."
        action={
          <Button type="button" variant="outline" className="pointer-coarse:min-h-11" onClick={actualizarTodo} disabled={cargando}>
            <FiRefreshCw className={cargando ? 'animate-spin' : undefined} aria-hidden="true" />
            Actualizar
          </Button>
        }
      />

      {algunoDegradado ? (
        <div
          className="flex flex-col gap-4 border border-amber-500/30 bg-amber-500/10 p-5 sm:flex-row sm:items-center sm:justify-between"
          role="alert"
        >
          <div>
            <p className="font-medium text-amber-700">Servicio degradado</p>
            <p className="mt-1 text-sm text-muted-foreground">
              La base Duke_Comun (u otra base externa requerida) no está disponible. Algunas
              secciones no pueden mostrar datos.
            </p>
          </div>
          <Button type="button" variant="outline" className="pointer-coarse:min-h-11" onClick={actualizarTodo} disabled={cargando}>
            Reintentar
          </Button>
        </div>
      ) : null}

      <div className="grid gap-6 md:grid-cols-2">
        <PanelContexto
          contexto={contexto.data}
          cargando={contexto.isPending}
          error={contexto.isError}
          degradado={esDegradado(contexto.error)}
        />
        <PanelConfiguracion
          configuracion={configuracion.data}
          cargando={configuracion.isPending}
          error={configuracion.isError}
          degradado={esDegradado(configuracion.error)}
        />
      </div>

      <TablaPermisos
        permisos={permisos.data}
        cargando={permisos.isPending}
        error={permisos.isError}
        degradado={esDegradado(permisos.error)}
      />


    </section>
  )
}
