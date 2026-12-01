import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAppStore } from '@/store/useAppStore'
import { cambiarClave } from '@/api/usuarios'

export default function ChangePasswordPage() {
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const session = useAppStore((state) => state.sesion)
  const navigate = useNavigate()
  return <main className="safe-top mx-4 my-6 max-w-lg space-y-5 rounded-2xl border border-border bg-card p-6 shadow-sm sm:mx-auto sm:my-10">
    <h1 className="text-2xl font-semibold">Cambiar clave</h1>
    {session?.mustChangePassword && <p>Debes cambiar tu clave para acceder al sistema.</p>}
    <form className="space-y-4" onSubmit={async (event) => {
      event.preventDefault()
      const form = event.currentTarget
      const data = new FormData(form)
      setSaving(true); setError(null)
      try {
        const updated = await cambiarClave({ currentPassword: String(data.get('currentPassword')), newPassword: String(data.get('newPassword')), confirmation: String(data.get('confirmation')) })
        useAppStore.getState().establecerSesion(updated)
        form.reset()
        navigate('/dashboard', { replace: true })
      } catch (failure) { setError(failure instanceof Error ? failure.message : 'No se pudo cambiar la clave.') }
      finally { setSaving(false) }
    }}>
      <label className="block">Clave actual<input className="mt-1 block w-full rounded border border-border p-2" name="currentPassword" type="password" autoComplete="current-password" maxLength={128} required disabled={saving} /></label>
      <label className="block">Nueva clave<input className="mt-1 block w-full rounded border border-border p-2" name="newPassword" type="password" autoComplete="new-password" minLength={4} maxLength={128} required disabled={saving} /></label>
      <p className="text-sm text-muted-foreground">Entre 4 y 128 caracteres. Los espacios forman parte de la clave.</p>
      <label className="block">Confirmar nueva clave<input className="mt-1 block w-full rounded border border-border p-2" name="confirmation" type="password" autoComplete="new-password" minLength={4} maxLength={128} required disabled={saving} /></label>
      {error && <p role="alert" className="rounded-xl border border-red-100 bg-red-50 px-3 py-2 text-sm text-destructive">{error}</p>}
      <button className="btn btn-primary w-full sm:w-auto" type="submit" disabled={saving}>{saving ? 'Guardando…' : 'Guardar clave'}</button>
    </form>
    {/* 44 px en táctil como el resto de botones (.btn); antes era texto suelto de 24 px (QA-UI-011). */}
    <button type="button" className="btn btn-secondary w-full text-destructive sm:w-auto" onClick={() => void useAppStore.getState().cerrarSesion().catch((failure: Error) => setError(failure.message))}>Cerrar sesión</button>
  </main>
}
