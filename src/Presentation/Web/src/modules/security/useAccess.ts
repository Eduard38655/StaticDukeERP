import { useAppStore } from '@/store/useAppStore'
import { hasAccess, type Capability } from './access'

export function useAccess(code: number, capability: Capability = 'consult') {
  return useAppStore((state) => hasAccess(state.sesion, code, capability))
}
