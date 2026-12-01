import type { ReactNode } from 'react'
import { useLocation } from 'react-router-dom'
import { useAppStore } from '@/store/useAppStore'
import { hasAccess, actionCodes, type Capability } from './access'

export function Access({ children, code, capability = 'consult' }: { children: ReactNode; code?: number; capability?: Capability | Capability[] }) {
  const location = useLocation()
  const session = useAppStore((state) => state.sesion)
  const capabilities = Array.isArray(capability) ? capability : [capability]
  return capabilities.some((ability) => (code === undefined ? actionCodes(location.pathname, ability) : [code]).some((value) => hasAccess(session, value, ability))) ? children : null
}
