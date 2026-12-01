import { create } from 'zustand'
import { obtenerHealth, obtenerInfo } from './api'
import type { z } from 'zod'
import { healthSchema, infoSchema } from './api'
type Health = z.infer<typeof healthSchema>; type Info = z.infer<typeof infoSchema>
interface Estado<T> { data: T | undefined; isPending: boolean; error: Error | null }
interface TechnicalState { health: Estado<Health>; info: Estado<Info>; cargar: () => Promise<void> }
const inicial = <T>(): Estado<T> => ({ data: undefined, isPending: true, error: null })
export const useTechnicalStore = create<TechnicalState>((set) => ({ health: inicial(), info: inicial(), cargar: async () => { set({ health: { ...inicial(), isPending: true }, info: { ...inicial(), isPending: true } }); const [health, info] = await Promise.allSettled([obtenerHealth(), obtenerInfo()]); set({ health: health.status === 'fulfilled' ? { data: health.value, isPending: false, error: null } : { data: undefined, isPending: false, error: health.reason instanceof Error ? health.reason : new Error('No responde health.') }, info: info.status === 'fulfilled' ? { data: info.value, isPending: false, error: null } : { data: undefined, isPending: false, error: info.reason instanceof Error ? info.reason : new Error('No responde información.') } }) } }))
