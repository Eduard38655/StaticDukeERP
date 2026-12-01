import { useEffect, useState } from 'react'
import { clientSessionEpoch } from '@/lib/http'
import { useAppStore } from '@/store/useAppStore'

export function useAccountingRead<T>(key: string, load: (signal: AbortSignal) => Promise<T>) {
  useAppStore((state) => state.sesion)
  const sessionEpoch = clientSessionEpoch()
  const [result, setResult] = useState<{ key: string; epoch: number; load: typeof load; data: T | null; error: string } | null>(null)
  useEffect(() => {
    const controller = new AbortController()
    const epoch = sessionEpoch
    load(controller.signal).then((data) => {
      if (!controller.signal.aborted && epoch === clientSessionEpoch()) setResult({ key, epoch, load, data, error: '' })
    }).catch((failure: unknown) => {
      if (!controller.signal.aborted && epoch === clientSessionEpoch()) {
        setResult({ key, epoch, load, data: null, error: failure instanceof Error ? failure.message : 'No se pudo completar la consulta.' })
      }
    })
    return () => controller.abort()
  }, [key, load, sessionEpoch])
  const current = result?.key === key && result.load === load && result.epoch === clientSessionEpoch() ? result : null
  return { data: current?.data ?? null, error: current?.error ?? '', loading: !current }
}
