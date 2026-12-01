import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { FiEye, FiEyeOff } from 'react-icons/fi'
import { useNavigate, useLocation } from 'react-router-dom'
import { useAppStore } from '@/store/useAppStore'
import type { Credenciales } from '../tipos'

export default function LoginPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const iniciar = useAppStore((state) => state.iniciarSesion)
  const cargando = useAppStore((state) => state.cargandoSesion)
  const error = useAppStore((state) => state.errorSesion)
  const motivoCierre = useAppStore((state) => state.motivoCierre)
  const { register, handleSubmit, setError, formState: { errors } } = useForm<Credenciales>({
    defaultValues: { username: 'example@gmail.com', password: '' },
  })
  const [verClave, setVerClave] = useState(false)

  const onSubmit = async (datos: Credenciales) => {
    try {
      const session = await iniciar(datos)
      const target = (location.state as { returnTo?: string } | null)?.returnTo
      navigate(session.mustChangePassword ? '/cambiar-clave' : target?.startsWith('/') && !target.startsWith('//') ? target : '/dashboard', { replace: true })
    } catch (fallo) {
      setError('password', { type: 'server', message: fallo instanceof Error ? fallo.message : 'No se pudo iniciar sesión.' })
    }
  }

  return (
    <main className="safe-top flex min-h-dvh items-center justify-center bg-[#edf0f6] p-4 sm:p-6 lg:p-10">
      <div className="grid min-h-[620px] w-full max-w-5xl overflow-hidden rounded-[28px] border border-white/70 bg-white shadow-[0_24px_70px_rgba(23,32,51,0.14)] lg:grid-cols-[1.02fr_0.98fr]">
        <aside className="relative hidden overflow-hidden bg-[#18243a] lg:block">
          <img className="absolute inset-0 size-full object-cover opacity-55" src="/LoginImage.jpg" alt="" />
          <div className="absolute inset-0 bg-[linear-gradient(145deg,rgba(24,36,58,0.78),rgba(24,36,58,0.24)_55%,rgba(91,92,226,0.55))]" />
          <div className="relative flex h-full flex-col justify-between p-10 text-white"><div className="flex items-center gap-3"><div className="grid size-11 place-items-center rounded-2xl bg-[#6567ed] text-xl font-bold shadow-lg shadow-[#6567ed]/30">D</div><div><p className="text-sm font-bold tracking-[0.1em]">DUKEERP</p><p className="text-xs text-slate-300">Gestión que avanza</p></div></div><div className="max-w-sm"><p className="mb-4 text-xs font-semibold uppercase tracking-[0.2em] text-[#b6b8ff]">Operación inteligente</p><h2 className="text-4xl font-semibold leading-[1.08] tracking-[-0.04em]">Todo tu negocio, avanzando contigo.</h2><p className="mt-5 text-sm leading-6 text-slate-300">Controla tus finanzas, equipo y clientes desde un solo lugar.</p></div><p className="text-xs text-slate-400">Enterprise resource planning · v1.0</p></div>
        </aside>
        <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col justify-center px-6 py-10 sm:px-12 lg:px-14">
          <div className="mb-9 lg:hidden"><div className="mb-6 grid size-11 place-items-center rounded-2xl bg-[#6567ed] text-xl font-bold text-white shadow-lg shadow-[#6567ed]/25">D</div><p className="text-sm font-bold tracking-[0.1em]">DUKEERP</p></div>
          <div><p className="mb-3 text-xs font-semibold uppercase tracking-[0.18em] text-[#5b5ce2]">Acceso de demostración</p><h1 className="text-3xl font-semibold tracking-[-0.04em] text-[#172033]">Bienvenido</h1><p className="mt-2 text-sm leading-6 text-[#6e778b]">Explora los módulos con información ficticia guardada en este navegador.</p></div>
          {motivoCierre === 'expirada' ? <p role="status" className="mt-6 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">Tu sesión terminó (expiró o se cerró en otro dispositivo). Inicia sesión de nuevo para continuar; lo que no se guardó antes de cerrarse no se conserva.</p> : null}
          <div className="mt-9 space-y-5">
            <div><label className="mb-2 block text-sm font-medium text-[#172033]" htmlFor="username">Correo electrónico</label><input className="h-12 w-full rounded-xl border border-[#dfe4ee] bg-[#fafbfe] px-4 text-sm text-[#172033] outline-none transition placeholder:text-[#a2aabb] focus:border-[#5b5ce2] focus:bg-white focus:ring-4 focus:ring-[#5b5ce2]/10" id="username" type="email" placeholder="example@gmail.com" autoComplete="username" autoCapitalize="none" autoCorrect="off" spellCheck={false} enterKeyHint="next" aria-invalid={Boolean(errors.username)} {...register('username', { required: 'El correo es obligatorio' })} />{errors.username ? <p className="mt-1.5 text-xs text-[#c23e52]" role="alert">{errors.username.message}</p> : null}</div>
            <div><label className="mb-2 block text-sm font-medium text-[#172033]" htmlFor="password">Contraseña</label><div className="relative"><input className="h-12 w-full rounded-xl border border-[#dfe4ee] bg-[#fafbfe] pl-4 pr-12 text-sm text-[#172033] outline-none transition placeholder:text-[#a2aabb] focus:border-[#5b5ce2] focus:bg-white focus:ring-4 focus:ring-[#5b5ce2]/10" id="password" type={verClave ? "text" : "password"} autoCapitalize="none" autoCorrect="off" spellCheck={false} enterKeyHint="go" placeholder="Ingresa tu contraseña" autoComplete="current-password" aria-invalid={Boolean(errors.password || error)} {...register('password', { required: 'La contraseña es obligatoria' })} /><button type="button" onClick={() => setVerClave((actual) => !actual)} className="absolute right-0.5 top-1/2 grid size-11 -translate-y-1/2 place-items-center rounded-xl text-[#6e778b] transition hover:text-[#5b5ce2] focus-visible:outline-2 focus-visible:outline-[#5b5ce2]" aria-label={verClave ? "Ocultar contraseña" : "Mostrar contraseña"} aria-pressed={verClave} aria-controls="password">{verClave ? <FiEyeOff aria-hidden="true" /> : <FiEye aria-hidden="true" />}</button></div>{errors.password || error ? <p className="mt-1.5 text-xs text-[#c23e52]" role="alert">{errors.password?.message ?? error?.message}</p> : null}</div>
          </div>
          {/* Sin autoservicio de cuentas ni de claves: las crea y restablece un administrador (Usuarios del sistema). */}
          <p className="mt-4 text-xs text-[#6e778b]">Demo: usa example@gmail.com como correo y como contraseña. No se validan cuentas reales.</p>
          <button className="mt-9 inline-flex h-12 w-full items-center justify-center rounded-xl bg-[#5b5ce2] text-sm font-semibold text-white shadow-lg shadow-[#5b5ce2]/20 transition hover:bg-[#4d4ecf] focus:outline-none focus:ring-4 focus:ring-[#5b5ce2]/20 disabled:cursor-not-allowed disabled:opacity-60" type="submit" disabled={cargando}>{cargando ? 'Validando acceso…' : 'Entrar al sistema'}</button>
          <p className="mt-6 text-center text-xs text-[#98a0b2]">Los datos son ficticios y se guardan localmente; este acceso no es seguridad para datos reales.</p>
        </form>
      </div>
    </main>
  )
}
